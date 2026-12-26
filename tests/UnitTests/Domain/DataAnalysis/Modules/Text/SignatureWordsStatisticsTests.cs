using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Text;

public class SignatureWordsStatisticsTests
{
    [Fact]
    public void AWordOnePersonUsesFarMoreOften_IsTheirs_AndWordsBothUseAlike_AreNot()
    {
        var statistics = TwoDistinctPeople().Analyze();

        statistics.Of("u1").Words.Select(word => word.Word).Should().Equal("basically");
        statistics.Of("u2").Words.Select(word => word.Word).Should().Equal("honestly");
        statistics.Of("u1").Words[0].Count.Should().Be(100);
    }

    [Fact]
    public void ShortRareCommonAndNameWords_AreLeftOut()
    {
        var statistics = TwoDistinctPeople()
            .Says("u1", "ok sure", times: 100)
            .Says("u1", "rarely", times: StatisticsConstants.SignatureWords.MinWordUses - 1)
            .Says("u1", "about the", times: 100)
            .Says("u1", "bob", times: 100)
            .Analyze();

        statistics.Of("u1").Words.Select(word => word.Word).Should().Equal("basically", "sure");
    }

    [Fact]
    public void ThePartsOfAParticipantsUsername_AreLeftOut()
    {
        List<User> users = [new() { Id = "u1", FirstName = "Alice" }, new() { Id = "u2", FirstName = "Bob", Username = "Aleks_Chernii" }];
        var statistics = TwoDistinctPeople(users)
            .Says("u1", "aleks chernii", times: 100)
            .Analyze();

        statistics.Of("u1").Words.Select(word => word.Word).Should().Equal("basically");
    }

    [Fact]
    public void ThePartsOfAMentionedUsername_AreLeftOut_AlsoWhereItIsWrittenWithoutTheAt()
    {
        var mention = TestMessages.Text("m", "u2", new DateTime(2023, 1, 1), "@mike, are you coming?");
        mention.Entities = [new TextEntity { Type = TextEntityType.Mention, Offset = 0, Length = 5 }];
        var statistics = TwoDistinctPeople()
            .Says("u2", "@darkcodi_dev see you")
            .Add(mention)
            .Says("u1", "darkcodi dev, mike!", times: 100)
            .Analyze();

        statistics.Of("u1").Words.Select(word => word.Word).Should().Equal("basically");
    }

    [Fact]
    public void AWordUsedOnlySomewhatMoreOften_StaysBelowTheScoreThreshold()
    {
        var statistics = TwoDistinctPeople()
            .Says("u1", "lately", times: 55)
            .Says("u2", "lately", times: 45)
            .Analyze();

        statistics.Of("u1").Words.Select(word => word.Word).Should().NotContain("lately");
        statistics.Of("u1").Words.Should().OnlyContain(word => word.Score > StatisticsConstants.SignatureWords.MinScore);
    }

    [Fact]
    public void OnlyTheTopWords_AreKept_HighestScoreFirst()
    {
        string[] words = ["alpha", "bravo", "charlie", "delta", "echoes", "foxtrot", "golfer", "hotel", "india", "juliet", "kilos", "lima"];
        var chat = new Chat(TestUsers.AliceAndBob()).Says("u2", "evening honestly", times: 1_000);
        for (int index = 0; index < words.Length; index++)
            chat.Says("u1", words[index], times: 40 + index * 10);

        var signature = chat.Analyze().Of("u1").Words;

        signature.Should().HaveCount(StatisticsConstants.SignatureWords.TopWordsCount);
        signature.Should().BeInDescendingOrder(word => word.Score);
        signature.Select(word => word.Word).Should().NotContain(["alpha", "bravo"]);
    }

    [Fact]
    public void ThePersonWhoAloneWrote_HasNoSignatureWords_ButKeepsTheirCatchphrases()
    {
        var statistics = new Chat(TestUsers.AliceAndBob())
            .Says("u1", "evening friends basically", times: 100)
            .Analyze();

        statistics.Of("u1").Words.Should().BeEmpty();
        statistics.Of("u1").Catchphrases.Should().ContainSingle(phrase => phrase.Phrase == "evening friends basically");
    }

    [Fact]
    public void InAGroupOfThree_EachIsComparedWithTheOtherTwo()
    {
        var statistics = new Chat(TestUsers.AliceBobCara(), DialogKind.Group)
            .Says("u1", "evening friends basically", times: 100)
            .Says("u2", "evening friends honestly", times: 100)
            .Says("u3", "evening friends literally", times: 100)
            .Analyze();

        statistics.Of("u1").Words.Select(word => word.Word).Should().Equal("basically");
        statistics.Of("u2").Words.Select(word => word.Word).Should().Equal("honestly");
        statistics.Of("u3").Words.Select(word => word.Word).Should().Equal("literally");
    }

    [Fact]
    public void ClosingPunctuationAndBracketSmileys_JoinOnePhrase_ShownInItsMostUsedSpelling()
    {
        var statistics = new Chat(TestUsers.AliceAndBob())
            .Says("u1", "ну да)", times: 3)
            .Says("u1", "ну да")
            .Says("u1", "Ну да!")
            .Says("u1", "ну  да ) )")
            .Says("u1", "ну да...")
            .Analyze();

        statistics.Of("u1").Catchphrases.Should().Equal(new Catchphrase("ну да)", 7));
    }

    [Fact]
    public void ThreeSpellingsOnceEach_AreOnePhraseOfThree()
    {
        var statistics = new Chat(TestUsers.AliceAndBob())
            .Says("u1", "ну да")
            .Says("u1", "ну да)")
            .Says("u1", "Ну да!")
            .Analyze();

        statistics.Of("u1").Catchphrases.Should().Equal(new Catchphrase("ну да", 3));
    }

    [Theory]
    [InlineData("скинь 1000 грн", "скинь 1000 грн")]
    [InlineData("Ну... не знаю", "ну... не знаю")]
    [InlineData("дуууууже дякую", "дууже дякую")]
    public void OnlyARepeatedLetter_IsCut(string text, string phrase)
    {
        var statistics = new Chat(TestUsers.AliceAndBob())
            .Says("u1", text, times: 3)
            .Analyze();

        statistics.Of("u1").Catchphrases.Should().Equal(new Catchphrase(phrase, 3));
    }

    [Fact]
    public void DifferentNumbers_AreNotOnePhrase()
    {
        var statistics = new Chat(TestUsers.AliceAndBob())
            .Says("u1", "борг 100 грн")
            .Says("u1", "борг 1000 грн")
            .Says("u1", "борг 10000 грн")
            .Analyze();

        statistics.Of("u1").Catchphrases.Should().BeEmpty();
    }

    [Fact]
    public void ABareLinkAnEmailAddressAMessageThroughABotAndAForward_AreNoPhrases()
    {
        var statistics = new Chat(TestUsers.AliceAndBob())
            .Says("u1", "https://example.com/some/page", times: 3)
            .Says("u1", " sleepy.owl.42@example.com ", times: 3)
            .Says("u1", "✅ Платіж на 50 грн виконано", times: 3, message => message.ViaBotId = "987654321")
            .Says("u1", "read this before the meeting", times: 3, message => message.IsForwarded = true)
            .Analyze();

        statistics.Of("u1").Catchphrases.Should().BeEmpty();
    }

    [Fact]
    public void OneWordLeftBeforeTheEnding_IsNoPhrase()
    {
        var statistics = new Chat(TestUsers.AliceAndBob())
            .Says("u1", "ага)))", times: 5)
            .Says("u1", "Ок !!", times: 5)
            .Analyze();

        statistics.Of("u1").Catchphrases.Should().BeEmpty();
    }

    [Theory]
    [InlineData("ну хз", true)]
    [InlineData("я тут", true)]
    [InlineData("ну\nда", true)]
    [InlineData("о_о", false)]
    [InlineData("o_O", false)]
    [InlineData("о_о !", false)]
    [InlineData("ну:)", false)]
    [InlineData("ну 😂", false)]
    [InlineData("дивись https://example.com/some/page", false)]
    public void APhrase_IsTwoWordsWithASpaceBetweenThem(string text, bool isPhrase)
    {
        var statistics = new Chat(TestUsers.AliceAndBob())
            .Says("u1", text, times: 5)
            .Analyze();

        statistics.Of("u1").Catchphrases.Should().HaveCount(isPhrase ? 1 : 0);
    }

    [Fact]
    public void FewerRepeatsThanTheMinimum_IsNoPhrase()
    {
        var statistics = new Chat(TestUsers.AliceAndBob())
            .Says("u1", "see you tomorrow", times: StatisticsConstants.SignatureWords.MinPhraseRepeats - 1)
            .Says("u1", "good night", times: StatisticsConstants.SignatureWords.MinPhraseRepeats)
            .Analyze();

        statistics.Of("u1").Catchphrases.Should().Equal(new Catchphrase("good night", StatisticsConstants.SignatureWords.MinPhraseRepeats));
    }

    private static Chat TwoDistinctPeople(List<User>? users = null) =>
        new Chat(users ?? TestUsers.AliceAndBob())
            .Says("u1", "evening friends basically", times: 100)
            .Says("u2", "evening friends honestly", times: 100);

    private sealed class Chat(List<User> users, DialogKind kind = DialogKind.Private)
    {
        private static readonly DateTime Start = new(2024, 1, 1, 9, 0, 0);

        private readonly List<Message> _messages = [];

        public Chat Says(string userId, string text, int times = 1, Action<Message>? mark = null)
        {
            for (int repeat = 0; repeat < times; repeat++)
            {
                var message = TestMessages.Text(
                    _messages.Count.ToString(CultureInfo.InvariantCulture), userId, Start.AddMinutes(_messages.Count), text);
                mark?.Invoke(message);
                _messages.Add(message);
            }
            return this;
        }

        public Chat Add(Message message)
        {
            _messages.Add(message);
            return this;
        }

        public SignatureWordsStatistics Analyze() =>
            new DialogAnalysisResult("c", "Chat", _messages, users, new StatisticsConfiguration(), kind).SignatureWords;
    }
}
