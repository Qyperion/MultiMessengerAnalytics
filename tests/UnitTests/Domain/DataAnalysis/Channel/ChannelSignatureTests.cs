using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Channel;

public class ChannelSignatureTests
{
    private const string Footer = "👉 Канал | 💬 Чат";

    private static readonly DateTime Start = new(2024, 1, 1, 9, 0, 0);

    private static List<Message> Channel(int postsCount, Func<int, string> textOf) =>
        Enumerable.Range(0, postsCount)
            .Select(index => Post($"p{index}", Start.AddHours(index), text: textOf(index)))
            .ToList();

    private static ChannelAnalysisResult Analyze(List<Message> posts) => new("chan1", "My Channel", posts, new StatisticsConfiguration());

    private static IEnumerable<string> Words(ChannelAnalysisResult result) =>
        result.ChannelStatistics.WordsStatistics.WordsCounts.Select(word => word.Word);

    private static IEnumerable<string> Emojis(ChannelAnalysisResult result) =>
        result.ChannelStatistics.WordsStatistics.EmojisCounts.Select(emoji => emoji.Emoji);

    [Fact]
    public void FooterOfMostPosts_IsLeftOutOfWordsAndEmoji()
    {
        // Arrange — 16 of 20 posts (80%) end with the footer; every fourth post carries a rocket.
        var posts = Channel(20, index =>
            $"release {index} notes" + (index % 4 == 0 ? " 🚀" : "") + (index < 16 ? $"\n{Footer}" : ""));

        // Act
        var result = Analyze(posts);

        // Assert
        result.Signature.Lines.Should().Equal(new SignatureLine(Footer, 16));
        result.Signature.TextPostsCount.Should().Be(20);

        Words(result).Should().Contain(["release", "notes"]).And.NotContain(["канал", "чат"]);
        Emojis(result).Should().Equal("🚀");

        var words = result.ChannelStatistics.WordsStatistics;
        words.TotalEmojiOccurrences.Should().Be(5);
        words.MessagesWithEmojiPercentage.Should().BeApproximately(25.0, 0.001);
        result.Highlights.TopEmoji!.Emoji.Should().Be("🚀");
        result.Highlights.TopWords[0].Word.Should().NotBe("канал");
    }

    [Fact]
    public void CommonWordsOfTheChannel_ArePickedByItsOwnText_HoweverLongTheFooter()
    {
        // Arrange — one word of each post's twenty is English and common: 5 % of the posts' text, under 1 % with the footer.
        var footer = string.Join(' ', Enumerable.Range(0, 100).Select(index => $"brandname{index}"));
        var posts = Channel(20, index => $"the {string.Join(' ', Enumerable.Range(0, 19).Select(word => $"term{index}x{word}"))}\n{footer}");

        // Act
        var result = Analyze(posts);

        // Assert
        result.Signature.Lines.Should().ContainSingle();
        result.CommonWords.Languages.Should().Equal("English");
    }

    [Fact]
    public void LineOfFewPosts_StaysCounted()
    {
        // Arrange — 2 of 20 posts (10%) carry the promo line.
        var posts = Channel(20, index => $"post {index} text" + (index < 2 ? "\nПромо канал" : ""));

        // Act
        var result = Analyze(posts);

        // Assert
        result.Signature.IsEmpty.Should().BeTrue();
        result.ChannelStatistics.WordsStatistics.WordsCounts.Should().ContainSingle(word => word.Word == "промо")
            .Which.Count.Should().Be(2);
    }

    [Fact]
    public void ChannelBelowMinimumPosts_KeepsEveryLine()
    {
        // Arrange — every one of 19 posts carries the footer, one post short of the rule.
        var posts = Channel(19, index => $"post {index} text\n{Footer}");

        // Act
        var result = Analyze(posts);

        // Assert
        result.Signature.IsEmpty.Should().BeTrue();
        result.ChannelStatistics.WordsStatistics.WordsCounts.Should().ContainSingle(word => word.Word == "канал")
            .Which.Count.Should().Be(19);
        Emojis(result).Should().Contain(["👉", "💬"]);
    }

    [Fact]
    public void HashtagsOfTheSignature_StillCount()
    {
        // Arrange
        var posts = Channel(20, index => $"post {index} text\n#dotnet {Footer}");

        // Act
        var result = Analyze(posts);

        // Assert
        result.Signature.Lines.Should().ContainSingle().Which.Text.Should().Be($"#dotnet {Footer}");
        Words(result).Should().NotContain(["канал", "чат"]);

        var hashtags = result.ChannelStatistics.WordsStatistics.HashtagCounts;
        hashtags.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Hashtag = "dotnet", Count = 20 });
        result.Highlights.TopHashtag!.Count.Should().Be(20);
    }

    [Fact]
    public void LinksOfTheSignature_AreLeftOut_WhileTheSameLinkInAPostStays()
    {
        // Arrange — a source that marks no links; the first post links the channel in its own text too.
        var posts = Channel(20, index =>
            (index == 0 ? "more on t.me/mychannel" : $"read https://habr.com/post/{index}") + "\nSubscribe:  t.me/mychannel | example.com");

        // Act
        var media = Analyze(posts).ChannelStatistics.MediaStatistics;

        // Assert
        media.Links.Select(row => (row.Host, row.LinksCount)).Should().Equal(("habr.com", 19), ("t.me", 1));
        media.Links[1].Links.Should().ContainSingle().Which.MessageDate.Should().Be(Start);
        media.LinksCount.Should().Be(20);
    }

    [Fact]
    public void LinkEntities_BelongToTheLineTheyStartOn()
    {
        // Arrange — the footer hides its link behind a word; every post links the same address from its own first line.
        const string firstLine = "read here";
        var posts = Channel(20, index => $"{firstLine} {index}\nbody {index}\n{Footer}");
        foreach (var post in posts)
        {
            post.Entities =
            [
                Hidden(post, "here", "https://t.me/mychannel"),
                Hidden(post, "Канал", "https://t.me/mychannel"),
                Hidden(post, "Чат", "https://t.me/mychat"),
            ];
        }

        // Act
        var media = Analyze(posts).ChannelStatistics.MediaStatistics;

        // Assert
        var row = media.Links.Should().ContainSingle().Which;
        row.Host.Should().Be("t.me");
        row.Links.Should().HaveCount(20).And.OnlyContain(link => link.Url == "https://t.me/mychannel");
    }

    [Fact]
    public void AFooterWhoseAddressChanged_LeavesOutBothAddresses()
    {
        // Arrange
        var posts = Channel(20, index => $"post {index}\n{Footer}");
        for (int index = 0; index < posts.Count; index++)
            posts[index].Entities = [Hidden(posts[index], "Чат", index < 4 ? "https://t.me/oldchat" : "https://t.me/newchat")];

        // Act
        var media = Analyze(posts).ChannelStatistics.MediaStatistics;

        // Assert
        media.LinksCount.Should().Be(0);
    }

    [Fact]
    public void ALineHidingAnotherLinkInEveryPost_KeepsThoseLinks_WhileItsWordsAreLeftOut()
    {
        // Arrange — the same line closes every post: its source differs, the channel's own link beside it does not.
        var posts = Channel(20, index => $"post {index}\nИсточник | Канал");
        for (int index = 0; index < posts.Count; index++)
        {
            posts[index].Entities =
            [
                Hidden(posts[index], "Источник", $"https://habr.com/post/{index}"),
                Hidden(posts[index], "Канал", "https://t.me/mychannel"),
            ];
        }

        // Act
        var result = Analyze(posts);

        // Assert
        result.Signature.Lines.Should().Equal(new SignatureLine("Источник | Канал", 20));
        Words(result).Should().NotContain(["источник", "канал"]);
        result.ChannelStatistics.MediaStatistics.Links.Select(row => (row.Host, row.LinksCount)).Should().Equal(("habr.com", 20));
    }

    [Theory]
    [InlineData(20, 2, 2)]
    [InlineData(20, 3, 0)]
    [InlineData(50, 4, 4)]
    [InlineData(50, 5, 0)]
    public void ALinkOfTheSignature_IsLeftOutFromATenthOfTheLinesPosts_ButNotFromFewerThanThree(
        int postsWithTheFooter, int postsWithTheLink, int linksLeft)
    {
        // Arrange — as many posts again go without the footer: the share is not of them.
        var posts = Channel(postsWithTheFooter * 2, index => index < postsWithTheFooter ? $"post {index}\n{Footer}" : $"post {index}");
        foreach (var post in posts.Take(postsWithTheLink))
            post.Entities = [Hidden(post, "Чат", "https://t.me/oldchat"), Hidden(post, "Канал", "https://t.me/oldchat")];

        // Act
        var media = Analyze(posts).ChannelStatistics.MediaStatistics;

        // Assert
        media.LinksCount.Should().Be(linksLeft * 2, "a post holding the link twice still counts once toward the share");
    }

    [Fact]
    public void LinksOfALineOfFewPosts_StillCount()
    {
        // Arrange
        var posts = Channel(20, index => $"post {index} text" + (index < 2 ? "\nSubscribe: t.me/mychannel" : ""));

        // Act
        var result = Analyze(posts);

        // Assert
        result.Signature.IsEmpty.Should().BeTrue();
        result.ChannelStatistics.MediaStatistics.LinksCount.Should().Be(2);
    }

    [Fact]
    public void LineInTheMiddleOfPosts_IsFound_WithItsWhitespaceCollapsed()
    {
        // Arrange — the call to subscribe sits between the intro and the body, spaced differently in odd posts and
        // repeated twice in the first one.
        var posts = Channel(20, index =>
        {
            var line = index % 2 == 0 ? "Subscribe to Pipeline" : "  Subscribe   to Pipeline ";
            var repeat = index == 0 ? $"\n{line}" : "";
            return $"intro {index}\n{line}{repeat}\nbody {index} text";
        });

        // Act
        var result = Analyze(posts);

        // Assert
        result.Signature.Lines.Should().Equal(new SignatureLine("Subscribe to Pipeline", 20));
        Words(result).Should().Contain(["intro", "body", "text"]).And.NotContain(["subscribe", "pipeline"]);
    }

    private static TextEntity Hidden(Message post, string anchor, string url) => new()
    {
        Type = TextEntityType.TextUrl,
        Offset = post.Text!.IndexOf(anchor, StringComparison.Ordinal),
        Length = anchor.Length,
        Url = url,
    };
}
