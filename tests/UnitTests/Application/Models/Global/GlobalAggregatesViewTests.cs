using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.TestData.Exports;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;
using System.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class GlobalAggregatesViewTests
{
    private static ChatSummary Chat(string dialogId, ChatSummarySide owner, ChatSummarySide others, ChatSummarySide all) =>
        Summaries.Chat(dialogId) with { Owner = owner, Others = others, All = all };

    private static GlobalAggregatesView View(params ChatSummary[] summaries) => new(Summaries.Result(summaries), DialogKind.Private);

    [Theory]
    [InlineData(DialogKind.Private, "Partners")]
    [InlineData(DialogKind.Group, "Other members")]
    public void Scopes_NameTheOtherSideAfterTheScope(DialogKind scope, string othersName)
    {
        // Act
        var view = new GlobalAggregatesView(new GlobalAnalysisResult([]), scope);

        // Assert
        view.Scopes.Select(column => column.Name).Should().Equal("Me", othersName, "All");
    }

    [Fact]
    public void Scopes_AreMePartnersAll_MappingToTheMergedSides()
    {
        // Arrange
        var chat = Chat("a",
            owner: new ChatSummarySide { MessagesCount = 60 },
            others: new ChatSummarySide { MessagesCount = 40 },
            all: new ChatSummarySide { MessagesCount = 100 });

        // Act
        var view = View(chat);

        // Assert
        view.Scopes.Select(scope => scope.Key).Should().Equal(
            GlobalAggregatesView.MeKey, GlobalAggregatesView.PartnersKey, GlobalAggregatesView.AllKey);
        view.Scopes.Select(scope => scope.Name).Should().Equal("Me", "Partners", "All");
        view.ScopeByKey(GlobalAggregatesView.MeKey).Scope.MessagesCount.Should().Be(60);
        view.ScopeByKey(GlobalAggregatesView.PartnersKey).Scope.MessagesCount.Should().Be(40);
        view.ScopeByKey(GlobalAggregatesView.AllKey).Scope.MessagesCount.Should().Be(100);
    }

    [Fact]
    public void MessageLengthDistribution_PutsEveryScopeIntoTheRangesOfTheWholeCorpus()
    {
        // Arrange — 100 text messages, two at each of the lengths 1..49: every range holds two lengths, except the last,
        // which absorbs the thin tail out to 3000 chars.
        var allHistogram = Enumerable.Range(1, 49).ToDictionary(length => length, _ => 2);
        allHistogram[50] = 1;
        allHistogram[3000] = 1;
        var all = new ChatSummarySide { MessagesCount = 100, TextMessagesCount = 100, MessageLengthHistogram = allHistogram };
        var owner = new ChatSummarySide
        {
            MessagesCount = 4,
            TextMessagesCount = 4,
            MessageLengthHistogram = new Dictionary<int, int> { [1] = 1, [2] = 2, [3000] = 1 },
        };
        var view = View(Chat("a", owner, new ChatSummarySide(), all));
        using var _ = CultureScope.Invariant();

        // Act
        var allPoints = view.MessageLengthDistribution(view.ScopeByKey(GlobalAggregatesView.AllKey).Scope);
        var ownerPoints = view.MessageLengthDistribution(view.ScopeByKey(GlobalAggregatesView.MeKey).Scope);

        // Assert
        allPoints.Should().HaveCount(25);
        allPoints.Select(point => point.Label).Should().StartWith(["1–2", "3–4", "5–6"]).And.EndWith("49–3,000");
        allPoints.Should().OnlyContain(point => point.Count == 4);
        allPoints.Sum(point => point.Percent).Should().BeApproximately(100, 1e-9);

        ownerPoints.Select(point => point.Label).Should().Equal(allPoints.Select(point => point.Label));
        ownerPoints[0].Count.Should().Be(3);
        ownerPoints[0].Percent.Should().BeApproximately(75, 1e-9);
        ownerPoints[^1].Count.Should().Be(1);
        ownerPoints.Sum(point => point.Count).Should().Be(4);
    }

    [Fact]
    public void WordLengthDistribution_HasAPointPerLength_UpToTheLongestWordOfTheWholeCorpus()
    {
        // Arrange — nobody used a 3-letter word, and the owner never went past two letters.
        var all = new ChatSummarySide { MessagesCount = 10, WordLengthHistogram = new Dictionary<int, int> { [1] = 4, [2] = 5, [4] = 1 } };
        var owner = new ChatSummarySide { MessagesCount = 5, WordLengthHistogram = new Dictionary<int, int> { [2] = 4 } };
        var view = View(Chat("a", owner, new ChatSummarySide(), all));

        // Act
        var allPoints = view.WordLengthDistribution(view.ScopeByKey(GlobalAggregatesView.AllKey).Scope);
        var ownerPoints = view.WordLengthDistribution(view.ScopeByKey(GlobalAggregatesView.MeKey).Scope);

        // Assert
        allPoints.Select(point => point.Label).Should().Equal("1", "2", "3", "4");
        allPoints.Select(point => point.Count).Should().Equal(4, 5, 0, 1);
        allPoints.Single(point => point.Label == "2").Percent.Should().BeApproximately(50, 1e-9);

        ownerPoints.Select(point => point.Label).Should().Equal("1", "2", "3", "4");
        ownerPoints.Select(point => point.Count).Should().Equal(0, 4, 0, 0);
    }

    [Fact]
    public void TopWords_AreMostFrequentFirst_ThenOrdinalOnTies()
    {
        // Arrange
        var all = new ChatSummarySide
        {
            MessagesCount = 20,
            WordCounts = new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["beta"] = 5,
                ["alpha"] = 5,
                ["gamma"] = 1,
            },
        };
        var view = View(Chat("a", new ChatSummarySide(), new ChatSummarySide(), all));

        // Act
        var top = GlobalAggregatesView.TopWords(view.ScopeByKey(GlobalAggregatesView.AllKey).Scope, CommonWords.EveryLanguage, take: 10);

        // Assert
        top.Select(word => word.Token).Should().Equal("alpha", "beta", "gamma");
        top.Select(word => word.Count).Should().Equal(5, 5, 1);
    }

    [Fact]
    public void TopWords_WithMinLength_SkipShorterWordsBeforeTaking()
    {
        // Arrange
        var all = new ChatSummarySide
        {
            MessagesCount = 20,
            WordCounts = new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["не"] = 90,
                ["-"] = 40,
                ["что"] = 30,
                ["привет"] = 7,
                ["да"] = 50,
            },
        };
        var view = View(Chat("a", new ChatSummarySide(), new ChatSummarySide(), all));

        // Act
        var top = GlobalAggregatesView.TopWords(view.ScopeByKey(GlobalAggregatesView.AllKey).Scope, CommonWords.EveryLanguage, take: 2, minLength: 3);

        // Assert
        top.Select(word => word.Token).Should().Equal("что", "привет");
    }

    [Fact]
    public void TopReactions_FoldEveryCustomEmojiIdIntoOnePlaceholderEntry()
    {
        // Arrange
        var all = new ChatSummarySide
        {
            MessagesCount = 20,
            ReactionCounts = new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["👍"] = 9,
                ["5386684580335983913"] = 4,
                ["❤"] = 6,
                ["5370824412868122831"] = 3,
            },
        };
        var view = View(Chat("a", new ChatSummarySide(), new ChatSummarySide(), all));

        // Act
        var top = GlobalAggregatesView.TopReactions(view.ScopeByKey(GlobalAggregatesView.AllKey).Scope, take: 10);

        // Assert
        top.Select(reaction => reaction.Token).Should().Equal("👍", ReactionLabel.CustomEmojiGlyph, "❤");
        top.Select(reaction => reaction.Count).Should().Equal(9, 7, 6);
    }

    [Fact]
    public async Task TopReactions_FoldTheCustomEmojiOfATelegramExport_WhateverItWritesInPlaceOfTheirIds()
    {
        // Arrange
        var chat = TelegramExportJson.Chat("personal_chat", TelegramExportJson.PartnerId, "Pat Partner",
            TelegramExportJson.Message(1, TelegramExportJson.OwnerId, "Olive Owner", """
                "text": "hi", "reactions": [
                  { "type": "emoji", "count": 1, "emoji": "👍" },
                  { "type": "custom_emoji", "count": 1, "document_id": "" },
                  { "type": "custom_emoji", "count": 1, "document_id": "chats/chat_001/stickers/AnimatedSticker (4).tgs" },
                  { "type": "custom_emoji", "count": 1, "document_id": "(unavailable)" } ]
                """),
            TelegramExportJson.Message(2, TelegramExportJson.PartnerId, "Pat Partner", TelegramExportJson.Text("hello")));
        var imported = await ImportedExport.OfAsync(
            new TelegramExportDataProvider(new RecordingConversationProviderCache()),
            new ExportedFile(TelegramDesktopExport.FileName, "application/json", Encoding.UTF8.GetBytes(TelegramExportJson.Full(chat))));
        var analysis = await imported.AnalyzeAsync(imported.Conversations.Single());
        var view = View(Summaries.Of(analysis, TelegramExportJson.OwnerId.ToString(CultureInfo.InvariantCulture)));

        // Act
        var top = GlobalAggregatesView.TopReactions(view.ScopeByKey(GlobalAggregatesView.AllKey).Scope, take: 10);

        // Assert
        top.Select(reaction => (reaction.Token, reaction.Count)).Should().Equal((ReactionLabel.CustomEmojiGlyph, 3), ("👍", 1));
    }

    [Fact]
    public void MediaFileBuckets_LeaveTheLinksOut_SoTheySumToTheTotalMediaFiles()
    {
        // Arrange
        var all = new ChatSummarySide
        {
            MessagesCount = 30,
            MediaCounts = MediaCounts.Of((MediaType.Photo, 4), (MediaType.File, 2)),
            LinksCount = 9,
        };
        var view = View(Chat("a", new ChatSummarySide(), new ChatSummarySide(), all));
        var scope = view.ScopeByKey(GlobalAggregatesView.AllKey).Scope;

        // Act
        var donut = GlobalAggregatesView.MediaFileBuckets(scope);

        // Assert
        GlobalAggregatesView.MediaBuckets(scope).Select(bucket => bucket.Type).Should().Contain(MediaType.WebLink);
        donut.Select(bucket => bucket.Type).Should().Equal(MediaType.Photo, MediaType.File);
        donut.Sum(bucket => bucket.Count).Should().Be(scope.TotalMediaCount);
    }

    [Fact]
    public void MediaBuckets_KeepOnlyNonEmpty_TheMostFrequentFirst()
    {
        // Arrange
        var all = new ChatSummarySide
        {
            MessagesCount = 30,
            MediaCounts = MediaCounts.Of((MediaType.Photo, 2), (MediaType.Sticker, 1), (MediaType.File, 4)),
        };
        var view = View(Chat("a", new ChatSummarySide(), new ChatSummarySide(), all));

        // Act
        var scope = view.ScopeByKey(GlobalAggregatesView.AllKey).Scope;
        var buckets = GlobalAggregatesView.MediaBuckets(scope);

        // Assert
        buckets.Select(bucket => bucket.Name).Should().Equal("Files", "Photos", "Stickers");
        buckets.Select(bucket => bucket.Count).Should().Equal(4, 2, 1);
        buckets.Should().OnlyContain(bucket => scope.CountOf(bucket.Type) == bucket.Count);
    }

    [Fact]
    public void EmptyScope_YieldsEmptySelectionsEverywhere()
    {
        // Arrange
        var owner = new ChatSummarySide
        {
            MessagesCount = 10,
            TextMessagesCount = 10,
            MessageLengthHistogram = new Dictionary<int, int> { [2] = 10 },
            WordCounts = new Dictionary<string, int>(StringComparer.Ordinal) { ["alpha"] = 3 },
            MediaCounts = MediaCounts.Of((MediaType.Photo, 2)),
        };
        var view = View(Chat("a", owner, new ChatSummarySide(), owner));

        // Act
        var partners = view.ScopeByKey(GlobalAggregatesView.PartnersKey).Scope;

        // Assert
        GlobalAggregatesView.HasMessages(partners).Should().BeFalse();
        view.MessageLengthDistribution(partners).Should().BeEmpty();
        view.WordLengthDistribution(partners).Should().BeEmpty();
        GlobalAggregatesView.TopWords(partners, CommonWords.EveryLanguage, take: 10).Should().BeEmpty();
        GlobalAggregatesView.TopEmoji(partners, take: 10).Should().BeEmpty();
        GlobalAggregatesView.MediaBuckets(partners).Should().BeEmpty();
    }

    [Fact]
    public void TopWords_LeaveCommonWordsOut_UnlessShown()
    {
        // Arrange
        var all = new ChatSummarySide
        {
            MessagesCount = 20,
            WordsCount = 137,
            WordCounts = new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["что"] = 90,
                ["завтра"] = 40,
                ["привіт"] = 7,
            },
        };
        var view = View(Chat("a", new ChatSummarySide(), new ChatSummarySide(), all));
        var scope = view.ScopeByKey(GlobalAggregatesView.AllKey).Scope;

        // Act
        var hidden = GlobalAggregatesView.TopWords(scope, CommonWords.EveryLanguage, take: 2, showCommonWords: false);
        var shown = GlobalAggregatesView.TopWords(scope, CommonWords.EveryLanguage, take: 2, showCommonWords: true);

        // Assert
        hidden.Select(word => word.Token).Should().Equal("завтра", "привіт");
        shown.Select(word => word.Token).Should().Equal("что", "завтра");
        scope.WordsCount.Should().Be(137);
    }
}
