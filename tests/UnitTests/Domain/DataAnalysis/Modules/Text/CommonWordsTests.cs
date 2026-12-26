using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Text;

public class CommonWordsTests
{
    private static readonly CommonWords English = CommonWords.ForWords([new("the", 1)], 1);
    private static readonly CommonWords Russian = CommonWords.ForWords([new("что", 1)], 1);

    [Theory]
    [InlineData("мене")]
    [InlineData("якщо")]
    [InlineData("меня")]
    [InlineData("что-то")]
    [InlineData("the")]
    [InlineData("don't")]
    [InlineData("und")]
    [InlineData("pero")]
    public void EveryLanguage_HoldsTheFunctionWordsOfEachList(string word)
    {
        CommonWords.EveryLanguage.Contains(word).Should().BeTrue();
    }

    [Theory]
    [InlineData("завтра")]
    [InlineData("привіт")]
    [InlineData("думаю")]
    [InlineData("один")]
    [InlineData("project")]
    [InlineData("#")]
    [InlineData("")]
    public void EveryLanguage_LeavesContentWordsNumeralsAndCommentsOut(string word)
    {
        CommonWords.EveryLanguage.Contains(word).Should().BeFalse();
    }

    [Fact]
    public void EveryLanguage_NamesEachListByItsLanguage()
    {
        CommonWords.EveryLanguage.Languages.Should().HaveCount(17)
            .And.Contain(["Ukrainian", "Russian", "English", "German", "Spanish"]);
    }

    [Theory]
    [InlineData("French", "c'est", "j'ai", "qu'il", "n'a", "t'as", "d'une", "qu'est-ce", "est", "était")]
    [InlineData("Italian", "c'è", "l'ho", "dov'è", "com'è", "anch'io", "c'era", "s'è")]
    [InlineData("English", "don't", "i'm", "it's", "that's")]
    public void EveryLanguage_HoldsTheContractionsOfAList(string language, params string[] words)
    {
        CommonWords.EveryLanguage.Languages.Should().Contain(language);
        words.Should().OnlyContain(word => CommonWords.EveryLanguage.Contains(word));
    }

    [Theory]
    [InlineData("l'amour")]
    [InlineData("d'accord")]
    [InlineData("aujourd'hui")]
    [InlineData("dell'arte")]
    [InlineData("un'ora")]
    [InlineData("today's")]
    [InlineData("o'clock")]
    [InlineData("п'ять")]
    [InlineData("з'їм")]
    [InlineData("б'є")]
    public void EveryLanguage_LeavesAWordWithAnApostropheOfItsOwnOut(string word)
    {
        CommonWords.EveryLanguage.Contains(word).Should().BeFalse();
    }

    [Fact]
    public void ForWords_CountsAContractionAmongTheWordsOfItsLanguage()
    {
        var commonWords = CommonWords.ForWords([new("c'est", 3), new("j'ai", 2), new("weekend", 95)], 100);

        commonWords.Languages.Should().Equal("French");
        commonWords.IsHidden("c'est").Should().BeTrue();
        commonWords.IsHidden("weekend").Should().BeFalse();
    }

    [Fact]
    public void Contains_KeepsBothSpellingsOfYo()
    {
        Russian.Contains("ещё").Should().BeTrue();
        Russian.Contains("еще").Should().BeTrue();
    }

    [Fact]
    public void ForWords_PicksTheLanguageWhoseFunctionWordsTheTextIsMadeOf()
    {
        var commonWords = CommonWords.ForWords([new("що", 30), new("я", 20), new("завтра", 50)], 100);

        commonWords.Languages.Should().Equal("Ukrainian");
        commonWords.Contains("що").Should().BeTrue();
        commonWords.Contains("что").Should().BeFalse();
    }

    [Fact]
    public void ForWords_DoesNotTakeWhatARelatedLanguageSharesForThatLanguage()
    {
        var commonWords = CommonWords.ForWords([new("the", 30), new("in", 10), new("weekend", 60)], 100);

        commonWords.Languages.Should().Equal("English");
        commonWords.Contains("die").Should().BeFalse();
    }

    [Fact]
    public void ForWords_AddsALanguageMixedIntoTheText()
    {
        var commonWords = CommonWords.ForWords([new("що", 30), new("что", 5), new("завтра", 65)], 100);

        commonWords.Languages.Should().Equal("Russian", "Ukrainian");
    }

    [Fact]
    public void ForWords_AddsTheLanguageOfABilingualChat_ThoughItsOwnWordsCoverLessThanAFirstListNeeds()
    {
        // A Russian group where one member writes Ukrainian: the words Russian does not share are 1.8 % of the text.
        var commonWords = CommonWords.ForWords([new("что", 300), new("и", 200), new("і", 10), new("це", 8), new("завтра", 482)], 1000);

        commonWords.Languages.Should().Equal("Russian", "Ukrainian");
    }

    [Fact]
    public void ForWords_LeavesOutALanguageOfAFewWordsMixedIn()
    {
        // English words make 1.5 % of a Russian chat, its function words 0.6 %.
        var commonWords = CommonWords.ForWords(
            [new("что", 300), new("и", 200), new("the", 4), new("of", 2), new("release", 9), new("завтра", 485)], 1000);

        commonWords.Languages.Should().Equal("Russian");
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(5, true)]
    public void ForWords_AddsAListOnlyFromFiveUsesOfItsOwnWords(int uses, bool added)
    {
        // Both clear the added list's share of a text this short.
        var commonWords = CommonWords.ForWords([new("the", 20), new("will", uses), new("weekend", 60)], 80 + uses);

        commonWords.Languages.Contains("German").Should().Be(added);
        commonWords.Contains("die").Should().Be(added);
    }

    [Fact]
    public void ForWords_LeavesOutAListThatCoversTooLittleOfTheText()
    {
        var commonWords = CommonWords.ForWords([new("the", 40), new("go", 1), new("weekend", 59)], 100);

        commonWords.Languages.Should().Equal("English");
        commonWords.Contains("go").Should().BeFalse();
    }

    [Fact]
    public void ForWords_TakesTheSharesOfEveryWordOfTheChat()
    {
        CommonWords.ForWords([new("the", 1)], 100).Languages.Should().BeEmpty();
    }

    [Fact]
    public void ForWords_HidesOnlyNumbers_WhenNoListCoversTheText()
    {
        var polish = CommonWords.ForWords([new("dzień", 50), new("dobry", 50)], 100);

        polish.Languages.Should().BeEmpty();
        polish.IsHidden("dzień").Should().BeFalse();
        polish.IsHidden("2024").Should().BeTrue();
    }

    [Fact]
    public void DialogCommonWords_AreOfTheLanguagesItIsWrittenIn()
    {
        User alice = new() { Id = "1", FirstName = "Alice" };
        User bob = new() { Id = "2", FirstName = "Bob" };
        var start = new DateTime(2024, 3, 1, 10, 0, 0);
        Message[] messages =
        [
            new()
            {
                MessageId = "1", FromId = alice.Id, Date = start,
                Text = "I think we should meet tomorrow morning before the train leaves, because there is not " +
                       "enough time in the evening to talk about everything we planned for the trip.",
            },
            new()
            {
                MessageId = "2", FromId = bob.Id, Date = start.AddMinutes(1),
                Text = "Я думаю, що нам варто зустрітися завтра вранці, поки потяг ще не поїхав, бо ввечері в нас " +
                       "не буде часу поговорити про все, що ми запланували на цю поїздку.",
            },
        ];

        var statistics = Analyses.PrivateChat("dialog", "Dialog", messages, [alice, bob]);

        statistics.CommonWords.Languages.Should().Equal("English", "Ukrainian");
    }

    [Fact]
    public void DialogCommonWords_OfAShortEnglishChat_AreEnglishAlone_ThoughOneOfItsWordsStandsOnTheGermanList()
    {
        User alice = new() { Id = "1", FirstName = "Alice" };
        User bob = new() { Id = "2", FirstName = "Bob" };
        var start = new DateTime(2024, 3, 1, 10, 0, 0);
        Message[] messages =
        [
            new()
            {
                MessageId = "1", FromId = alice.Id, Date = start,
                Text = "I think we should meet tomorrow morning before the train leaves, because there is not " +
                       "enough time in the evening to talk about everything we planned for the trip.",
            },
            new()
            {
                MessageId = "2", FromId = bob.Id, Date = start.AddMinutes(1),
                Text = "That will be great, and we could have coffee at the station while the tickets are " +
                       "printed, so that nobody has to run with the bags to the last platform.",
            },
        ];

        var statistics = Analyses.PrivateChat("dialog", "Dialog", messages, [alice, bob]);

        statistics.WholeDialogStatistics.CountStatistics.WordsCount.Should().BeLessThan(67, "one word is then over the added share");
        statistics.CommonWords.Languages.Should().Equal("English");
        statistics.CommonWords.Contains("man").Should().BeFalse();
    }

    [Theory]
    [InlineData("что")]
    [InlineData("5")]
    [InlineData("2024")]
    [InlineData("1-2")]
    [InlineData("½")]
    public void IsHidden_CommonWordsAndNumbers(string word)
    {
        CommonWords.EveryLanguage.IsHidden(word).Should().BeTrue();
    }

    [Theory]
    [InlineData("завтра")]
    [InlineData("2й")]
    [InlineData("mp3")]
    public void IsHidden_LeavesWordsWithALetterShown(string word)
    {
        CommonWords.EveryLanguage.IsHidden(word).Should().BeFalse();
    }

    [Fact]
    public void Contains_LeavesNumbersToIsHidden()
    {
        CommonWords.EveryLanguage.Contains("5").Should().BeFalse();
    }

    [Fact]
    public void TakeKeepingCommonWords_KeepsNumbersAboveTheCut_SoTheTopIsTheSameEitherWay()
    {
        WordElement[] ranked = [new("5", 9), new("завтра", 8), new("10", 7), new("думаю", 6), new("день", 5)];

        var kept = ranked.TakeKeepingCommonWords(2);

        kept.Select(word => word.Word).Should().Equal("5", "завтра", "10", "думаю");
        kept.WhereShown(showCommonWords: true, Russian).Take(2).Select(word => word.Word).Should().Equal("5", "завтра");
        kept.WhereShown(showCommonWords: false, Russian).Take(2).Select(word => word.Word).Should().Equal("завтра", "думаю");
    }

    [Fact]
    public void TakeKeepingCommonWords_CutsAfterTheCountthUncommonWord()
    {
        WordElement[] ranked = [new("что", 9), new("завтра", 8), new("так", 7), new("думаю", 6), new("день", 5)];

        var kept = ranked.TakeKeepingCommonWords(2);

        kept.Select(word => word.Word).Should().Equal("что", "завтра", "так", "думаю");
    }

    [Fact]
    public void TakeKeepingCommonWords_GivesTheSameTopEitherWay()
    {
        WordElement[] ranked = [new("что", 9), new("завтра", 8), new("так", 7), new("думаю", 6), new("день", 5)];

        var kept = ranked.TakeKeepingCommonWords(2);

        kept.WhereShown(showCommonWords: true, Russian).Take(2).Select(word => word.Word).Should().Equal("что", "завтра");
        kept.WhereShown(showCommonWords: false, Russian).Take(2).Select(word => word.Word).Should().Equal("завтра", "думаю");
    }

    [Fact]
    public void TakeKeepingCommonWords_CutsByEveryLanguage_SoAWordCommonElsewhereStillLeadsItsChat()
    {
        WordElement[] ranked = [new("die", 9), new("the", 8), new("weekend", 7), new("plans", 6)];

        var kept = ranked.TakeKeepingCommonWords(1);

        kept.Select(word => word.Word).Should().Equal("die", "the", "weekend");
        kept.WhereShown(showCommonWords: false, English).First().Word.Should().Be("die");
    }

    [Fact]
    public void TakeKeepingCommonWords_KeepsEveryWordWhenTooFewAreUncommon()
    {
        WordElement[] ranked = [new("что", 9), new("так", 7)];

        ranked.TakeKeepingCommonWords(1).Should().HaveCount(2);
    }

    [Fact]
    public void WhereShown_ReturnsEveryWordWhenCommonWordsAreShown()
    {
        WordElement[] ranked = [new("что", 9), new("завтра", 8)];

        ranked.WhereShown(showCommonWords: true, Russian).Should().Equal(ranked);
        ranked.WhereShown(showCommonWords: false, Russian).Select(word => word.Word).Should().Equal("завтра");
    }
}
