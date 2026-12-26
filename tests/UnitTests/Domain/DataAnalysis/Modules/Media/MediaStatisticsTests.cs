using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Media;

public class MediaStatisticsTests
{
    [Theory]
    [InlineData("", new string[0])]
    [InlineData("example", new string[0])]
    [InlineData("example.com", new[] { "example.com" })]
    [InlineData("example.com.", new[] { "example.com" })]
    [InlineData("(example.com)", new[] { "example.com" })]
    [InlineData("Go to example.com.", new[] { "example.com" })]
    [InlineData("Would you kindly visit example.com?", new[] { "example.com" })]
    [InlineData("subdomain.example.com", new[] { "subdomain.example.com" })]
    [InlineData("(check it out,subdomain.example.com)", new[] { "subdomain.example.com" })]
    [InlineData("And subdomain.example.com has sales now!", new[] { "subdomain.example.com" })]
    [InlineData("http://subdomain.example.com", new[] { "subdomain.example.com" })]
    [InlineData("(http://subdomain.example.com)", new[] { "subdomain.example.com" })]
    [InlineData("https://subdomain.example.com", new[] { "subdomain.example.com" })]
    [InlineData("https://www.mirf.ru/science/esli-by-zemlya-vraschalas-inachem", new[] { "mirf.ru" })]
    [InlineData("ftp://subdomain.example.com", new[] { "subdomain.example.com" })]
    [InlineData("mailto://subdomain.example.com", new[] { "subdomain.example.com" })]
    [InlineData("http://subdomain.example.com?token=abcd", new[] { "subdomain.example.com" })]
    [InlineData("https://subdomain.example.com?token=abcd", new[] { "subdomain.example.com" })]
    [InlineData("Go to https://subdomain.example.com?token=abcd.", new[] { "subdomain.example.com" })]
    [InlineData("Go to https://notes42-kb.gitbook.io/kb/runtime-core/threading/threading-an-overview.", new[] { "notes42-kb.gitbook.io" })]
    [InlineData("subdomain.example.com|subdomain2.example.com", new[] { "subdomain.example.com", "subdomain2.example.com" })]
    [InlineData("protocol://user:password@subdomain.example.com:1234/path1/path2", new[] { "subdomain.example.com" })]
    [InlineData("ASP.NET packages on nuget.org", new[] { "nuget.org" })]
    public void MediaStatistics_PredefinedText_ShouldProperlyFindAllLinks(string messageText, IReadOnlyCollection<string> hosts)
    {
        // Arrange
        var message = MessagesBuilder.CreateMessageFromText(messageText);

        // Act
        var statistics = new MediaStatistics(new MessagesCache([message]));

        // Assert
        var foundHosts = statistics.Links.Select(x => x.Host).ToList();
        foundHosts.Should().BeEquivalentTo(hosts);
        statistics.LinksCount.Should().Be(hosts.Count);
    }

    [Fact]
    public void Links_OfOneSite_ShareARow_WhateverTheCaseOrWww()
    {
        // Arrange
        var messages = new[]
        {
            MessagesBuilder.CreateMessageFromText("nuget.org"),
            MessagesBuilder.CreateMessageFromText("NuGet.org"),
            MessagesBuilder.CreateMessageFromText("https://www.nuget.org/packages/xunit"),
            MessagesBuilder.CreateMessageFromText("preview.nuget.org"),
        };

        // Act
        var statistics = new MediaStatistics(new MessagesCache(messages));

        // Assert
        statistics.Links.Select(row => (row.Host, row.LinksCount)).Should().Equal(("nuget.org", 3), ("preview.nuget.org", 1));
        statistics.Links[0].Links.Select(link => link.Url).Should()
            .Equal("nuget.org", "NuGet.org", "https://www.nuget.org/packages/xunit");
        statistics.LinksCount.Should().Be(4);
    }

    [Fact]
    public void Links_OfASitesMirrors_ShareItsRow_AndKeepTheirAddresses()
    {
        // Arrange
        var messages = new[]
        {
            MessagesBuilder.CreateMessageFromText("https://youtu.be/abc"),
            MessagesBuilder.CreateMessageFromText("https://habr.com/post/1"),
            MessagesBuilder.CreateMessageFromText("https://www.youtube.com/watch?v=abc"),
            MessagesBuilder.CreateMessageFromText("https://m.youtube.com/watch?v=xyz"),
            MessagesBuilder.CreateMessageFromText("https://m.habr.com/post/2"),
        };

        // Act
        var statistics = new MediaStatistics(new MessagesCache(messages));

        // Assert
        statistics.Links.Select(row => (row.Host, row.LinksCount)).Should().Equal(("youtube.com", 3), ("habr.com", 2));
        statistics.Links[0].Links.Select(link => link.Url).Should()
            .Equal("https://youtu.be/abc", "https://www.youtube.com/watch?v=abc", "https://m.youtube.com/watch?v=xyz");
    }

    [Fact]
    public void LinkParser_ParseLinks_ShouldRemoveOnlyValidatedLinksKeepingOtherDottedText()
    {
        // Arrange — only a real-TLD match is a link; "invalid.notarealtld" is ordinary dotted text and stays
        // in TextWithoutLinks so word/sentence stats keep it (see CountStatistics "still.three.words" == 3 words).
        var text = "Visit example.com and invalid.notarealtld now";

        // Act
        var result = LinkParser.ParseLinks(text);

        // Assert
        result.Links.Select(link => link.Host).Should().BeEquivalentTo(["example.com"]);
        result.TextWithoutLinks.Should().Be("Visit  and invalid.notarealtld now");
    }

    [Fact]
    public void MediaStatistics_AMessageWithoutMedia_IsIgnored()
    {
        // Arrange
        var messages = new[]
        {
            new Message { MessageId = "1", Date = DateTime.UtcNow, Text = "no media here" },
            new Message { MessageId = "2", Date = DateTime.UtcNow, Text = "photo", Media = new() { Type = MediaType.Photo, Size = 1024 } },
        };

        // Act
        var statistics = new MediaStatistics(new MessagesCache(messages));

        // Assert
        statistics.CountOf(MediaType.Photo).Should().Be(1);
        statistics.TotalMediaCount.Should().Be(1);
        ((long)statistics.TotalMediaSize).Should().Be(1024);
        statistics.CountOf(MediaType.Other).Should().Be(0);
    }

    [Fact]
    public void MediaStatistics_NewMediaTypes_GetDedicatedBucketsInsteadOfOther()
    {
        // Arrange
        var messages = new[]
        {
            MediaMessage("1", MediaType.Gif),
            MediaMessage("2", MediaType.Poll),
            MediaMessage("3", MediaType.Dice),
            MediaMessage("4", MediaType.Contact),
            MediaMessage("5", MediaType.Other),
        };

        // Act
        var statistics = new MediaStatistics(new MessagesCache(messages));

        // Assert
        statistics.CountOf(MediaType.Gif).Should().Be(1);
        statistics.CountOf(MediaType.Poll).Should().Be(1);
        statistics.CountOf(MediaType.Dice).Should().Be(1);
        statistics.CountOf(MediaType.Contact).Should().Be(1);
        statistics.CountOf(MediaType.Other).Should().Be(1);
        statistics.TotalMediaCount.Should().Be(5);
    }

    [Fact]
    public void MediaStatistics_FileExtensions_NormalizedAndSortedByCountThenName()
    {
        // Arrange — mixed case, multi-dot names, extension-less and empty names.
        var messages = new[]
        {
            MediaMessage("1", MediaType.File, fileName: "Report.PDF"),
            MediaMessage("2", MediaType.File, fileName: "archive.tar.gz"),
            MediaMessage("3", MediaType.File, fileName: "notes.pdf"),
            MediaMessage("4", MediaType.File, fileName: "README"),
            MediaMessage("5", MediaType.File, fileName: ""),
            MediaMessage("6", MediaType.File, fileName: "song.mp3"),
        };

        // Act
        var statistics = new MediaStatistics(new MessagesCache(messages));

        // Assert — extension-less and nameless files are skipped; ties (gz/mp3 both 1) break by name.
        statistics.FileExtensions.Should().Equal(
            new FileExtensionCount("pdf", 2),
            new FileExtensionCount("gz", 1),
            new FileExtensionCount("mp3", 1));
    }

    [Fact]
    public void FileExtensions_AreOfFilesAlone_SoTheyAddUpToTheFiles()
    {
        // Arrange
        var messages = new[]
        {
            MediaMessage("1", MediaType.File, fileName: "report.pdf"),
            MediaMessage("2", MediaType.Sticker, fileName: "sticker.webp"),
            MediaMessage("3", MediaType.VoiceMsg, fileName: "voice.ogg"),
            MediaMessage("4", MediaType.Video, fileName: "clip.mp4"),
            MediaMessage("5", MediaType.Gif, fileName: "funny.mp4"),
            MediaMessage("6", MediaType.Audio, fileName: "song.mp3"),
            MediaMessage("7", MediaType.File, fileName: "sheet.xlsx"),
        };

        // Act
        var statistics = new MediaStatistics(new MessagesCache(messages));

        // Assert
        statistics.FileExtensions.Should().Equal(new FileExtensionCount("pdf", 1), new FileExtensionCount("xlsx", 1));
        statistics.FileExtensions.Sum(extension => extension.Count).Should().Be(statistics.CountOf(MediaType.File));
    }

    [Fact]
    public void MediaStatistics_Albums_CountedAsDistinctGroupsWithLargestByCountThenEarliestDate()
    {
        // Arrange — album "b" has 2 items like album "a", but starts earlier, so it wins the tie.
        var messages = new[]
        {
            MediaMessage("1", MediaType.Photo, groupedId: "a", date: new DateTime(2024, 2, 1), fromId: "user-1"),
            MediaMessage("2", MediaType.Photo, groupedId: "a", date: new DateTime(2024, 2, 1, 0, 0, 5), fromId: "user-1"),
            MediaMessage("3", MediaType.Photo, groupedId: "b", date: new DateTime(2024, 1, 1), fromId: "user-2"),
            MediaMessage("4", MediaType.Video, groupedId: "b", date: new DateTime(2024, 1, 1, 0, 0, 5), fromId: "user-2"),
            MediaMessage("5", MediaType.Photo, date: new DateTime(2024, 3, 1)),
        };

        // Act
        var statistics = new MediaStatistics(new MessagesCache(messages));

        // Assert — the loose photo is no album; per-message counts are untouched by album aggregation.
        statistics.AlbumsCount.Should().Be(2);
        statistics.LargestAlbum.Should().Be(new AlbumAggregate(2, new DateTime(2024, 1, 1), "user-2"));
        statistics.CountOf(MediaType.Photo).Should().Be(4);
        statistics.CountOf(MediaType.Video).Should().Be(1);
    }

    [Fact]
    public void MediaStatistics_NoAlbums_LeavesAlbumAggregatesEmpty()
    {
        // Arrange
        var messages = new[] { MediaMessage("1", MediaType.Photo) };

        // Act
        var statistics = new MediaStatistics(new MessagesCache(messages));

        // Assert
        statistics.AlbumsCount.Should().Be(0);
        statistics.LargestAlbum.Should().BeNull();
    }

    [Fact]
    public void MediaStatistics_DiceRolls_AggregatedPerEmojiSkippingUnknownValues()
    {
        // Arrange — a zero-value dice counts as Dice media but joins no roll aggregate.
        var messages = new[]
        {
            DiceMessage("1", "🎲", 6),
            DiceMessage("2", "🎲", 1),
            DiceMessage("3", "🎯", 4),
            DiceMessage("4", "🎯", 0),
        };

        // Act
        var statistics = new MediaStatistics(new MessagesCache(messages));

        // Assert
        statistics.CountOf(MediaType.Dice).Should().Be(4);
        statistics.DiceStats.Should().Equal(
            new DiceEmojiStat("🎲", 2, 1, 6),
            new DiceEmojiStat("🎯", 1, 4, 4));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void MediaStatistics_DiceRollsWithoutEmoji_JoinTheClassicDie(string missingEmoji)
    {
        // Arrange
        var messages = new[]
        {
            DiceMessage("1", missingEmoji, 6),
            DiceMessage("2", missingEmoji, 4),
            DiceMessage("3", "🎲", 2),
            DiceMessage("4", "⚽", 5),
        };

        // Act
        var statistics = new MediaStatistics(new MessagesCache(messages));

        // Assert
        statistics.DiceStats.Should().Equal(
            new DiceEmojiStat("🎲", 3, 2, 6),
            new DiceEmojiStat("⚽", 1, 5, 5));
    }

    [Fact]
    public void MediaStatistics_AudioDuration_SumsOnlyKnownDurations()
    {
        // Arrange
        var messages = new[]
        {
            MediaMessage("1", MediaType.Audio, durationSeconds: 120),
            MediaMessage("2", MediaType.Audio, durationSeconds: 0),
            MediaMessage("3", MediaType.VoiceMsg, durationSeconds: 30),
        };

        // Act
        var statistics = new MediaStatistics(new MessagesCache(messages));

        // Assert — voice durations belong to VoiceMessageAnalysis, not the audio-file total.
        statistics.CountOf(MediaType.Audio).Should().Be(2);
        statistics.AudioTotalDuration.Should().Be(TimeSpan.FromSeconds(120));
    }

    private static Message MediaMessage(
        string id,
        MediaType type,
        string fileName = "",
        string groupedId = "",
        DateTime? date = null,
        string fromId = "user-1",
        double durationSeconds = 0)
    {
        return new Message
        {
            MessageId = id,
            FromId = fromId,
            Date = date ?? new DateTime(2024, 1, 1, 10, 0, 0),
            Text = "media",
            GroupedId = groupedId,
            Media = new() { Type = type, Size = 10, FileName = fileName, DurationSeconds = durationSeconds },
        };
    }

    private static Message DiceMessage(string id, string emoji, int value)
    {
        var message = MediaMessage(id, MediaType.Dice);
        message.Media.DiceEmoji = emoji;
        message.Media.DiceValue = value;
        return message;
    }

    [Theory]
    [InlineData(MediaType.Other)]
    [InlineData(MediaType.Geo)]
    public void MediaStatistics_DeterministicMediaTypes_IncrementMatchingCounter(MediaType mediaType)
    {
        // Arrange
        var messages = new[]
        {
            new Message { MessageId = "1", Date = DateTime.UtcNow, Text = "x", Media = new() { Type = mediaType, Size = 42 } },
        };

        // Act
        var statistics = new MediaStatistics(new MessagesCache(messages));

        // Assert — TotalMediaCount now includes every media type (stickers, "Other", and geo) so the
        // overall count matches what users actually sent.
        switch (mediaType)
        {
            case MediaType.Other:
                statistics.CountOf(MediaType.Other).Should().Be(1);
                statistics.TotalMediaCount.Should().Be(1);
                break;
            case MediaType.Geo:
                statistics.CountOf(MediaType.Geo).Should().Be(1);
                statistics.TotalMediaCount.Should().Be(1);
                break;
        }

        ((long)statistics.TotalMediaSize).Should().Be(42);
    }
}
