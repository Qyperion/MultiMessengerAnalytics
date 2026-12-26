using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.MessagesSearching.Models;
using MultiMessengerAnalytics.Domain.MessagesSearching.Seekers;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Text.RegularExpressions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.MessagesSearching.Seekers;

public class TextMessagesSeekerTests
{
    private const char ZeroWidthJoiner = (char)0x200D;
    private const char SoftHyphen = (char)0x00AD;

    private static Message CreateTextMessage(string id, string text)
    {
        return new Message
        {
            MessageId = id,
            FromId = "1",
            Date = DateTime.UtcNow,
            Text = text,
        };
    }

    [Fact]
    public void FilterMessages_MatchAtPositionZero_HighlightsAndKeepsTail()
    {
        // Arrange
        var messages = new[] { CreateTextMessage("a", "abc tail") };
        var seeker = new TextMessagesSeeker(new TextMessagesSearchOptions
        {
            Text = "abc",
        });

        // Act
        var result = seeker.FilterMessages(messages);

        // Assert
        var segments = result.Should().ContainSingle().Subject.TextSegments;
        segments.Should().HaveCount(2);
        segments[0].Should().BeEquivalentTo(new TextSegment { Text = "abc", IsHighlighted = true });
        segments[1].Should().BeEquivalentTo(new TextSegment { Text = " tail", IsHighlighted = false });
    }

    [Fact]
    public void FilterMessages_MatchInMiddle_KeepsLeadingAndTrailingSegments()
    {
        // Arrange
        var messages = new[] { CreateTextMessage("a", "head needle tail") };
        var seeker = new TextMessagesSeeker(new TextMessagesSearchOptions
        {
            Text = "needle",
        });

        // Act
        var result = seeker.FilterMessages(messages);

        // Assert
        var segments = result.Should().ContainSingle().Subject.TextSegments;
        segments.Should().HaveCount(3);
        segments[0].Text.Should().Be("head ");
        segments[0].IsHighlighted.Should().BeFalse();
        segments[1].Text.Should().Be("needle");
        segments[1].IsHighlighted.Should().BeTrue();
        segments[2].Text.Should().Be(" tail");
        segments[2].IsHighlighted.Should().BeFalse();
    }

    [Fact]
    public void FilterMessages_MatchShorterThanTheQueryAtTheEnd_HighlightsTheMatch()
    {
        // Arrange
        string technologist = "👨" + "💻";
        var messages = new[] { CreateTextMessage("a", "go " + technologist) };
        var seeker = new TextMessagesSeeker(new TextMessagesSearchOptions
        {
            Text = "👨" + ZeroWidthJoiner + "💻",
        });

        // Act
        var result = seeker.FilterMessages(messages);

        // Assert
        var segments = result.Should().ContainSingle().Subject.TextSegments;
        segments.Should().HaveCount(2);
        segments[0].Should().BeEquivalentTo(new TextSegment { Text = "go ", IsHighlighted = false });
        segments[1].Should().BeEquivalentTo(new TextSegment { Text = technologist, IsHighlighted = true });
    }

    [Fact]
    public void FilterMessages_MatchShorterThanTheQueryInTheMiddle_HighlightsOnlyTheMatch()
    {
        // Arrange
        var messages = new[] { CreateTextMessage("a", "кіно і кіно") };
        var seeker = new TextMessagesSeeker(new TextMessagesSearchOptions
        {
            Text = "кі" + SoftHyphen + "но",
            WholeWords = true,
        });

        // Act
        var result = seeker.FilterMessages(messages);

        // Assert
        result.Should().ContainSingle().Subject.TextSegments.Select(segment => (segment.Text, segment.IsHighlighted))
            .Should().Equal(("кіно", true), (" і ", false), ("кіно", true));
    }

    [Fact]
    public void FilterMessages_QueryOfCharactersWithoutWeight_FindsNothing()
    {
        // Arrange
        var messages = new[] { CreateTextMessage("a", "кіно") };
        var seeker = new TextMessagesSeeker(new TextMessagesSearchOptions
        {
            Text = SoftHyphen.ToString(),
        });

        // Act
        var result = seeker.FilterMessages(messages);

        // Assert
        result.Should().BeEmpty();
    }

    [Fact]
    public void FilterMessages_ZeroLengthRegexMatch_DoesNotHangOrHighlight()
    {
        // Arrange
        var messages = new[] { CreateTextMessage("a", "abc") };
        var seeker = new TextMessagesSeeker(new TextMessagesSearchOptions
        {
            Text = "^",
            UseRegularExpressions = true,
        });

        // Act
        var result = seeker.FilterMessages(messages);

        // Assert
        result.Should().BeEmpty();
    }

    [Fact]
    public void FilterMessages_RegexAnchoredAtTheStart_HighlightsOnlyTheFirstMatch()
    {
        // Arrange
        var messages = new[] { CreateTextMessage("a", "хахаха") };
        var seeker = new TextMessagesSeeker(new TextMessagesSearchOptions
        {
            Text = "^ха",
            UseRegularExpressions = true,
        });

        // Act
        var result = seeker.FilterMessages(messages);

        // Assert
        result.Should().ContainSingle().Subject.TextSegments.Select(segment => (segment.Text, segment.IsHighlighted))
            .Should().Equal(("ха", true), ("хаха", false));
    }

    [Fact]
    public void FilterMessages_RegexThatCanMatchNothing_FindsAMatchLaterInTheText()
    {
        // Arrange
        var messages = new[] { CreateTextMessage("a", "abc 123") };
        var seeker = new TextMessagesSeeker(new TextMessagesSearchOptions
        {
            Text = @"\d*",
            UseRegularExpressions = true,
        });

        // Act
        var result = seeker.FilterMessages(messages);

        // Assert
        result.Should().ContainSingle().Subject.TextSegments.Select(segment => (segment.Text, segment.IsHighlighted))
            .Should().Equal(("abc ", false), ("123", true));
    }

    [Fact]
    public void FilterMessages_RegexLookbehind_SeesTheTextBeforeTheMatch()
    {
        // Arrange
        var messages = new[] { CreateTextMessage("a", "ab") };
        var seeker = new TextMessagesSeeker(new TextMessagesSearchOptions
        {
            Text = "a(?=b)|(?<=a)b",
            UseRegularExpressions = true,
        });

        // Act
        var result = seeker.FilterMessages(messages);

        // Assert
        result.Should().ContainSingle().Subject.TextSegments.Select(segment => (segment.Text, segment.IsHighlighted))
            .Should().Equal(("a", true), ("b", true));
    }

    [Theory]
    [InlineData("п'ять")]
    [InlineData("п’ять")]
    [InlineData("пʼять")]
    public void FilterMessages_AnyApostrophe_FindsTheOthers_AndHighlightsTheWordAsItWasWritten(string searchText)
    {
        // Arrange
        string[] spellings = ["п'ять", "п’ять", "пʼять"];
        var messages = spellings.Select(spelling => CreateTextMessage(spelling, $"о’кей, {spelling} хвилин")).ToList();
        var seeker = new TextMessagesSeeker(new TextMessagesSearchOptions
        {
            Text = searchText,
            WholeWords = true,
        });

        // Act
        var result = seeker.FilterMessages(messages);

        // Assert
        result.Select(hit => string.Join('|', hit.TextSegments.Select(segment => segment.Text)))
            .Should().Equal(spellings.Select(spelling => $"о’кей, |{spelling}| хвилин"));
        result.Should().OnlyContain(hit => hit.TextSegments[1].IsHighlighted);
    }

    [Fact]
    public void FilterMessages_ApostropheInARegularExpression_IsItself()
    {
        // Arrange
        var messages = new[] { CreateTextMessage("typed", "п'ять"), CreateTextMessage("curly", "п’ять") };
        var seeker = new TextMessagesSeeker(new TextMessagesSearchOptions
        {
            Text = "п'ять",
            UseRegularExpressions = true,
        });

        // Act
        var result = seeker.FilterMessages(messages);

        // Assert
        result.Should().ContainSingle().Which.Message.MessageId.Should().Be("typed");
    }

    [Fact]
    public void FilterMessages_WholeWords_SkipsTheTextInsideLongerWords()
    {
        // Arrange
        var messages = new[]
        {
            CreateTextMessage("inside", "дивились мультикіно вдома"),
            CreateTextMessage("prefix", "ходив у кінотеатр"),
            CreateTextMessage("before-dot", "сходимо в кіно."),
            CreateTextMessage("in-brackets", "сходимо (кіно)"),
            CreateTextMessage("capital", "Кіно о сьомій"),
        };
        var seeker = new TextMessagesSeeker(new TextMessagesSearchOptions
        {
            Text = "кіно",
            IgnoreCase = true,
            WholeWords = true,
        });

        // Act
        var result = seeker.FilterMessages(messages);

        // Assert
        result.Select(hit => hit.Message.MessageId).Should().Equal("before-dot", "in-brackets", "capital");
    }

    [Fact]
    public void FilterMessages_WithoutWholeWords_FindsTheTextInsideWords()
    {
        // Arrange
        var messages = new[]
        {
            CreateTextMessage("inside", "дивились мультикіно вдома"),
            CreateTextMessage("prefix", "ходив у кінотеатр"),
            CreateTextMessage("alone", "сходимо в кіно."),
        };
        var seeker = new TextMessagesSeeker(new TextMessagesSearchOptions
        {
            Text = "кіно",
            IgnoreCase = true,
        });

        // Act
        var result = seeker.FilterMessages(messages);

        // Assert
        result.Select(hit => hit.Message.MessageId).Should().Equal("inside", "prefix", "alone");
    }

    [Fact]
    public void FilterMessages_WholeWords_HighlightsOnlyTheStandaloneWord()
    {
        // Arrange
        var messages = new[] { CreateTextMessage("a", "мультикіно і кіно_ і кіно") };
        var seeker = new TextMessagesSeeker(new TextMessagesSearchOptions
        {
            Text = "кіно",
            WholeWords = true,
        });

        // Act
        var result = seeker.FilterMessages(messages);

        // Assert
        var segments = result.Should().ContainSingle().Subject.TextSegments;
        segments.Should().HaveCount(2);
        segments[0].Should().BeEquivalentTo(new TextSegment { Text = "мультикіно і кіно_ і ", IsHighlighted = false });
        segments[1].Should().BeEquivalentTo(new TextSegment { Text = "кіно", IsHighlighted = true });
    }

    [Fact]
    public void FilterMessages_WholeWordsWithRegex_KeepsEveryAlternativeWhole()
    {
        // Arrange
        var messages = new[]
        {
            CreateTextMessage("inside", "кінотеатр і фільми"),
            CreateTextMessage("second", "кінотеатр і фільм"),
        };
        var seeker = new TextMessagesSeeker(new TextMessagesSearchOptions
        {
            Text = "кіно|фільм",
            UseRegularExpressions = true,
            WholeWords = true,
        });

        // Act
        var result = seeker.FilterMessages(messages);

        // Assert
        var hit = result.Should().ContainSingle().Subject;
        hit.Message.MessageId.Should().Be("second");
        hit.TextSegments.Where(segment => segment.IsHighlighted).Select(segment => segment.Text).Should().Equal("фільм");
    }

    [Theory]
    [InlineData("[")]
    [InlineData("a)(b")]
    public void FilterMessages_WholeWordsWithRegex_RejectsAPatternThatDoesNotParseOnItsOwn(string pattern)
    {
        // Arrange
        var messages = new[] { CreateTextMessage("words", "a b and more words") };
        var seeker = new TextMessagesSeeker(new TextMessagesSearchOptions
        {
            Text = pattern,
            UseRegularExpressions = true,
            WholeWords = true,
        });

        // Act
        var act = () => seeker.FilterMessages(messages);

        // Assert
        act.Should().Throw<RegexParseException>();
    }

    [Fact]
    public void FilterMessages_RegexThatBacktracksForever_GivesUpWithATimeout()
    {
        // Arrange
        var messages = new[] { CreateTextMessage("a", new string('a', 40) + "!") };
        var seeker = new TextMessagesSeeker(new TextMessagesSearchOptions
        {
            Text = "(a+)+$",
            UseRegularExpressions = true,
        });

        // Act
        var act = () => seeker.FilterMessages(messages);

        // Assert
        act.Should().Throw<RegexMatchTimeoutException>();
    }

    [Fact]
    public void FilterMessages_DateRange_TakesInBothEndDaysWhole()
    {
        // Arrange
        Message At(string id, DateTime date) => new() { MessageId = id, FromId = "1", Date = date, Text = "hello" };
        var messages = new[]
        {
            At("before", new DateTime(2018, 2, 28, 23, 59, 0)),
            At("first-midnight", new DateTime(2018, 3, 1)),
            At("last-evening", new DateTime(2018, 7, 31, 22, 15, 0)),
            At("after", new DateTime(2018, 8, 1)),
        };
        var seeker = new TextMessagesSeeker(new TextMessagesSearchOptions
        {
            FirstDay = new DateOnly(2018, 3, 1),
            LastDay = new DateOnly(2018, 7, 31),
        });

        // Act
        var result = seeker.FilterMessages(messages);

        // Assert
        result.Select(hit => hit.Message.MessageId).Should().Equal("first-midnight", "last-evening");
    }

    [Fact]
    public void FilterMessages_LengthRange_TakesInBothBounds()
    {
        // Arrange
        var messages = new[]
        {
            CreateTextMessage("two", "ab"),
            CreateTextMessage("three", "abc"),
            CreateTextMessage("five", "abcde"),
            CreateTextMessage("six", "abcdef"),
        };
        var seeker = new TextMessagesSeeker(new TextMessagesSearchOptions { MinMessageLength = 3, MaxMessageLength = 5 });

        // Act
        var result = seeker.FilterMessages(messages);

        // Assert
        result.Select(hit => hit.Message.MessageId).Should().Equal("three", "five");
    }

    [Fact]
    public void FilterMessages_Authors_KeepsOnlyTheChosenOnes_AndNoChoiceKeepsEveryone()
    {
        // Arrange
        Message From(string id, string fromId) => new() { MessageId = id, FromId = fromId, Date = DateTime.UtcNow, Text = "hello" };
        var messages = new[] { From("a", "1"), From("b", "2"), From("c", "3") };
        var chosen = new TextMessagesSeeker(new TextMessagesSearchOptions { FromUsersIds = ["1", "3"] });
        var nobodyChosen = new TextMessagesSeeker(new TextMessagesSearchOptions { FromUsersIds = [] });

        // Act
        var fromChosen = chosen.FilterMessages(messages);
        var fromEveryone = nobodyChosen.FilterMessages(messages);

        // Assert
        fromChosen.Select(hit => hit.Message.MessageId).Should().Equal("a", "c");
        fromEveryone.Select(hit => hit.Message.MessageId).Should().Equal("a", "b", "c");
    }

    [Theory]
    [InlineData(new[] { "Ann" }, new[] { "by name", "again by name" })]
    [InlineData(new[] { "101" }, new[] { "by profile", "by profile, signed" })]
    [InlineData(new[] { "Ann", "101" }, new[] { "by name", "by profile", "by profile, signed", "again by name" })]
    public void FilterMessages_AuthorsOfAChannel_TakesThePostsTheAuthorsTabCountsAsTheirs(string[] authors, string[] expected)
    {
        // Arrange — profile 101 signs one of its posts "Ann", as another admin does without a profile; one post is nobody's.
        var date = new DateTime(2024, 1, 1);
        List<Message> posts =
        [
            ChannelPosts.Post("1", date, "by name", postAuthor: "Ann"),
            ChannelPosts.Post("2", date.AddDays(1), "by profile", fromId: "101"),
            ChannelPosts.Post("3", date.AddDays(2), "by profile, signed", fromId: "101", postAuthor: "Ann"),
            ChannelPosts.Post("4", date.AddDays(3), "unsigned"),
            ChannelPosts.Post("5", date.AddDays(4), "again by name", postAuthor: "Ann"),
            ChannelPosts.Post("6", date.AddDays(5), "by another", postAuthor: "Bob"),
        ];
        var chosen = AnalysisModules.AuthorSignatures(posts).Authors.Where(author => authors.Contains(author.Key)).ToList();
        var seeker = new TextMessagesSeeker(new TextMessagesSearchOptions { FromUsersIds = chosen.Select(author => author.Attribution.Id) });

        // Act
        var found = seeker.FilterMessages(posts);

        // Assert
        found.Select(hit => hit.Message.Text).Should().Equal(expected);
        found.Should().HaveCount(chosen.Sum(author => author.PostsCount));
    }

    [Fact]
    public void FilterMessages_AnAuthorSignedLikeAnothersId_IsNotThatOther()
    {
        // Arrange
        var date = new DateTime(2024, 1, 1);
        List<Message> posts = [ChannelPosts.Post("1", date, "signed", postAuthor: "101"), ChannelPosts.Post("2", date, "by profile", fromId: "101")];
        var seeker = new TextMessagesSeeker(new TextMessagesSearchOptions { FromUsersIds = [PostAttribution.Of(posts[0]).Id] });

        // Act & Assert
        seeker.FilterMessages(posts).Should().ContainSingle().Which.Message.Text.Should().Be("signed");
    }
}
