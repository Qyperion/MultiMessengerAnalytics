using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public sealed class GlobalMeVsPartnersViewTests : IDisposable
{
    private readonly CultureScope _culture = CultureScope.Invariant();

    public void Dispose() => _culture.Dispose();

    private const int Floor = 10;

    private static int _nextId;

    private static ChatSummary Chat(ChatSummarySide owner, ChatSummarySide others) =>
        Summaries.Chat($"chat-{Interlocked.Increment(ref _nextId)}", owner.MessagesCount + others.MessagesCount) with
        {
            Owner = owner,
            Others = others,
        };

    private static ChatSummary Group(int participants, ChatSummarySide owner, ChatSummarySide others) =>
        Chat(owner, others) with { DialogKind = DialogKind.Group, ParticipantsCount = participants };

    private static ChatSummarySide Side(int messages = 100, int text = 0, long chars = 0) =>
        new() { MessagesCount = messages, TextMessagesCount = text, CharsCount = chars };

    private static int[] Hours(int hour, int count)
    {
        var hours = new int[24];
        hours[hour] = count;
        return hours;
    }

    private static GlobalMeVsPartnersView View(params ChatSummary[] chats) => View(DialogKind.Private, new StatisticsConfiguration(), chats);

    private static GlobalMeVsPartnersView GroupView(params ChatSummary[] groups) =>
        View(DialogKind.Group, new StatisticsConfiguration(), groups);

    private static GlobalMeVsPartnersView View(DialogKind scope, StatisticsConfiguration configuration, params ChatSummary[] chats) =>
        new(new GlobalAnalysisResult(chats, new GlobalStatisticsOptions { MinMessagesPerChat = Floor }), scope, configuration);

    private static MeVsPartnersRow Row(GlobalMeVsPartnersView view, string key) => view.Rows.Single(row => row.Key == key);

    [Fact]
    public void Rows_FollowTheCardOrder_AndAGroupHasNoCalls()
    {
        // Arrange
        string[] privateKeys =
        [
            "messages", "avgLength", "wordsPerMessage", "long", "micro", "media", "voice", "videoNotes", "calls",
            "forwarded", "response", "restarts", "edited", "questions", "emoji", "reactions", "peakHour", "languages",
        ];

        // Act
        var personal = View(Chat(Side(), Side()));
        var groups = GroupView(Group(5, Side(), Side()));

        // Assert
        personal.Rows.Select(row => row.Key).Should().Equal(privateKeys);
        groups.Rows.Select(row => row.Key).Should().Equal(privateKeys.Where(key => key != "calls"));
        (personal.OthersTitle, personal.AcrossTitle).Should().Be(("Partners", "Across my chats"));
        (groups.OthersTitle, groups.AcrossTitle).Should().Be(("Other members", "Across my groups"));
        personal.AcrossHint.Should().StartWith("The typical chat weighs every chat the same;").And.Contain("the Me and Partners columns");
        groups.AcrossHint.Should().StartWith("The typical group weighs every group the same;").And.Contain("the Me and Other members columns");
    }

    [Fact]
    public void Caption_NamesTheRankingFloor_AndDropsItWithoutOne()
    {
        // Arrange
        var chat = Chat(Side(), Side());

        // Act
        var floored = View(chat);
        var unfloored = new GlobalMeVsPartnersView(
            new GlobalAnalysisResult([chat], new GlobalStatisticsOptions { MinMessagesPerChat = 0 }), DialogKind.Private,
            new StatisticsConfiguration());

        // Assert
        floored.Title.Should().Be("Me vs my partners");
        floored.Caption.Should().EndWith(
            "Across my chats — the chats that differ in the same direction, and the typical (median) chat; chats under 10 messages or where a side wrote nothing are left out.");
        unfloored.Caption.Should().EndWith("and the typical (median) chat; chats where a side wrote nothing are left out.");
        floored.RatioHint.Should().StartWith("Me ÷ Partners");
    }

    [Fact]
    public void Titles_NameTheThresholdsTheSummariesWereBuiltWith()
    {
        // Arrange
        var configuration = new StatisticsConfiguration
        {
            LongMessageMinLength = 150,
            MicroMessageMaxLength = 3,
            InitiativeGapThreshold = TimeSpan.FromHours(4),
        };

        // Act
        var view = View(DialogKind.Private, configuration, Chat(Side(), Side()));

        // Assert
        Row(view, "long").Title.Should().Be("Long messages (≥150 chars)");
        Row(view, "micro").Title.Should().Be("Micro messages (<3 chars)");
        Row(view, "voice").Title.Should().Be("Voice messages per 1,000 messages");
        Row(view, "restarts").Title.Should().Be("Initiatives after 4 h silence (typical chat)");
        Row(view, "response").Title.Should().Be("Median response (typical chat)");
    }

    [Fact]
    public void Rates_PoolEveryChatBeforeDividing()
    {
        // Arrange
        var wordy = Chat(Side(text: 10, chars: 1_000), Side(text: 10, chars: 500));
        var terse = Chat(Side(text: 90, chars: 900), Side(text: 10, chars: 500));

        // Act
        var row = Row(View(wordy, terse), "avgLength");

        // Assert
        row.Me.Should().Be("19.00 chars");
        row.Others.Should().Be("50.00 chars");
        row.Ratio.Should().Be("0.38×");
    }

    [Fact]
    public void Rates_PerHundredAndPerThousandMessages_ScaleTheShare()
    {
        // Arrange
        var chat = Chat(
            Side(messages: 200) with { MediaCounts = MediaCounts.Of((MediaType.Photo, 29), (MediaType.VoiceMsg, 1)), ForwardedMessagesCount = 50 },
            Side(messages: 400) with { MediaCounts = MediaCounts.Of((MediaType.Photo, 12), (MediaType.VoiceMsg, 8)), ForwardedMessagesCount = 4 });

        // Act
        var view = View(chat);

        // Assert
        (Row(view, "media").Me, Row(view, "media").Others).Should().Be(("15.00", "5.00"));
        (Row(view, "voice").Me, Row(view, "voice").Others).Should().Be(("5.00", "20.00"));
        (Row(view, "forwarded").Me, Row(view, "forwarded").Others).Should().Be(("25.00%", "1.00%"));
    }

    [Fact]
    public void Ratio_IsADash_WhenEitherSideIsZeroOrMissing()
    {
        // Arrange
        var chat = Chat(Side(text: 10, chars: 100), Side(text: 0) with { MediaCounts = MediaCounts.Of((MediaType.VoiceMsg, 5)) });

        // Act
        var view = View(chat);

        // Assert
        Row(view, "avgLength").Others.Should().Be("—");
        Row(view, "avgLength").Ratio.Should().Be("—");
        Row(view, "avgLength").Across.Should().Be("—");
        Row(view, "voice").Me.Should().Be("0");
        Row(view, "voice").Ratio.Should().Be("—");
    }

    [Fact]
    public void RatioValue_IsTheNumberTheRatioPrints_AndMissingWhereItIsADash()
    {
        // Arrange
        var chat = Chat(Side(text: 10, chars: 300), Side(text: 10, chars: 100) with { MediaCounts = MediaCounts.Of((MediaType.VoiceMsg, 5)) });

        // Act
        var view = View(chat);

        // Assert
        Row(view, "avgLength").Ratio.Should().Be("3.00×");
        Row(view, "avgLength").RatioValue.Should().Be(3);
        Row(view, "voice").RatioValue.Should().BeNull();
        Row(view, "peakHour").RatioValue.Should().BeNull();
        view.Rows.Should().OnlyContain(row => (row.RatioValue == null) == (row.Ratio == "—"));
    }

    [Fact]
    public void Profile_DrawsOnlyTheRowsWithARatio_InTableOrder_WithTheTablesOwnTexts()
    {
        // Arrange
        var chat = Chat(Side(messages: 50, text: 10, chars: 300), Side(messages: 100, text: 10, chars: 100));

        // Act
        var view = View(chat);
        var profile = view.Profile;

        // Assert
        (profile.FirstName, profile.SecondName).Should().Be(("Me", "Partners"));
        profile.Rows.Select(row => row.Label).Should().Equal(
            view.Rows.Where(row => row.Ratio != "—").Select(row => row.Title));
        var length = profile.Rows.Single(row => row.Label == "Average message length");
        length.RatioText.Should().Be(Row(view, "avgLength").Ratio);
        length.FirstValue.Should().Be(Row(view, "avgLength").Me);
        length.TowardFirst.Should().BeTrue();
        profile.Rows.Single(row => row.Label == "Messages").TowardFirst.Should().BeFalse();
    }

    [Fact]
    public void Profile_NamesTheOtherSideAfterTheScope_AndWeighsMessagesAgainstTheAverageMember()
    {
        // Arrange: 60 of mine against 120 from three other members — 40 each.
        var group = Group(4, Side(messages: 60), Side(messages: 120));

        // Act
        var profile = GroupView(group).Profile;

        // Assert
        profile.SecondName.Should().Be("Other members");
        profile.Rows.Single(row => row.Label == "Messages").Ratio.Should().Be(1.5);
    }

    [Fact]
    public void Profile_SaysThatALongerResponseIsSlower()
    {
        // Arrange
        var chat = Chat(Side(), Side()) with
        {
            OwnerTurnGapMedian = TimeSpan.FromMinutes(4),
            OthersTurnGapMedian = TimeSpan.FromMinutes(1),
        };

        // Act
        var response = View(chat).Profile.Rows.Single(row => row.Label == "Median response");

        // Assert
        response.Note.Should().Be($"typical chat, {AsymmetryMetrics.SlowerNote}");
        response.Ratio.Should().Be(4);
    }

    [Fact]
    public void Across_LeavesChatsBelowTheRankingFloorOut_WhileThePooledSidesKeepThem()
    {
        // Arrange
        var first = Chat(Side(text: 10, chars: 200), Side(text: 10, chars: 100));
        var second = Chat(Side(text: 10, chars: 200), Side(text: 10, chars: 100));
        var floored = Chat(Side(messages: 4, text: 4, chars: 4_000), Side(messages: 4, text: 4, chars: 4));

        // Act
        var row = Row(View(first, second, floored), "avgLength");

        // Assert
        row.Me.Should().Be("183.33 chars");
        row.Across.Should().Be("Longer in 2 of 2 chats · typical 20.00 chars vs 10.00 chars");
    }

    [Fact]
    public void Across_CountsOnlyChatsPastTheOtherSideInThePooledDirection_TiesForNeither()
    {
        // Arrange
        var longer = Chat(Side(text: 10, chars: 1_000), Side(text: 10, chars: 100));
        var shorter = Chat(Side(text: 10, chars: 100), Side(text: 10, chars: 200));
        var tie = Chat(Side(text: 10, chars: 300), Side(text: 10, chars: 300));

        // Act
        var pooledLonger = Row(View(longer, shorter, tie), "avgLength");
        var pooledShorter = Row(View(shorter, tie), "avgLength");

        // Assert
        pooledLonger.Across.Should().StartWith("Longer in 1 of 3 chats");
        pooledShorter.Across.Should().StartWith("Shorter in 1 of 2 chats");
    }

    [Fact]
    public void Typical_IsTheMedianChat_ForAnOddAndAnEvenCount()
    {
        // Arrange
        ChatSummary WithMyLength(int chars) => Chat(Side(text: 1, chars: chars), Side(text: 1, chars: 5));

        // Act
        var odd = Row(View(WithMyLength(10), WithMyLength(60), WithMyLength(20)), "avgLength");
        var even = Row(View(WithMyLength(10), WithMyLength(60), WithMyLength(20), WithMyLength(40)), "avgLength");

        // Assert
        odd.Across.Should().Be("Longer in 3 of 3 chats · typical 20.00 chars vs 5.00 chars");
        even.Across.Should().Be("Longer in 4 of 4 chats · typical 30.00 chars vs 5.00 chars");
    }

    [Fact]
    public void Typical_IsLeftOut_WhenBothMediansAreZero()
    {
        // Arrange
        var voiced = Chat(Side() with { MediaCounts = MediaCounts.Of((MediaType.VoiceMsg, 1)) }, Side());

        // Act
        var row = Row(View(voiced, Chat(Side(), Side()), Chat(Side(), Side())), "voice");

        // Assert
        row.Across.Should().Be("More in 1 of 3 chats");
    }

    [Fact]
    public void Messages_ShowCountAndShare_AndMyShareInTheTypicalChat()
    {
        // Arrange
        var chats = new[] { Chat(Side(30), Side(70)), Chat(Side(60), Side(40)), Chat(Side(20), Side(80)) };

        // Act
        var row = Row(View(chats), "messages");

        // Assert
        row.Me.Should().Be("110 · 36.67%");
        row.Others.Should().Be("190 · 63.33%");
        row.Ratio.Should().Be("0.58×");
        row.Across.Should().Be("Fewer in 2 of 3 chats · typical share 30.00%");
    }

    [Fact]
    public void Calls_CompareTheCallsEachSideStarted_InChatsWithCalls()
    {
        // Arrange
        var mostlyTheirs = Chat(Side() with { AudioCallsCount = 1 }, Side() with { AudioCallsCount = 2, VideoCallsCount = 1 });
        var mostlyMine = Chat(Side() with { VideoCallsCount = 2 }, Side() with { AudioCallsCount = 1 });

        // Act
        var row = Row(View(mostlyTheirs, mostlyMine, Chat(Side(), Side())), "calls");

        // Assert
        row.Me.Should().Be("3 · 42.86%");
        row.Others.Should().Be("4 · 57.14%");
        row.Ratio.Should().Be("0.75×");
        row.Across.Should().Be("Fewer in 1 of 2 chats with calls");
    }

    [Fact]
    public void Response_IsTheTypicalChatsMedian_OverChatsWithBothMedians()
    {
        // Arrange
        ChatSummary WithGaps(int? mine, int theirs) => Chat(Side(), Side()) with
        {
            OwnerTurnGapMedian = mine is { } seconds ? TimeSpan.FromSeconds(seconds) : null,
            OthersTurnGapMedian = TimeSpan.FromSeconds(theirs),
        };

        // Act
        var row = Row(View(WithGaps(120, 60), WithGaps(60, 120), WithGaps(300, 60), WithGaps(null, 1)), "response");

        // Assert
        row.Me.Should().Be("2m");
        row.Others.Should().Be("1m");
        row.Ratio.Should().Be("2.00×");
        row.Across.Should().Be("Slower in 2 of 3 chats");
    }

    [Theory]
    [InlineData(0, 40, SourceData.All, "<1s", "40s")]
    [InlineData(30, 90, SourceData.All & ~SourceData.Seconds, "<1m", "1m")]
    public void Response_UnderItsUnit_IsNoZero_AndDividesNothing(int mine, int theirs, SourceData known, string me, string others)
    {
        // Arrange
        var chat = Chat(Side(), Side()) with
        {
            OwnerTurnGapMedian = TimeSpan.FromSeconds(mine),
            OthersTurnGapMedian = TimeSpan.FromSeconds(theirs),
        };

        // Act
        var view = new GlobalMeVsPartnersView(
            new GlobalAnalysisResult([chat], new GlobalStatisticsOptions { MinMessagesPerChat = Floor }, known), DialogKind.Private,
            new StatisticsConfiguration());

        // Assert
        var row = Row(view, "response");
        (row.Me, row.Others, row.Ratio, row.Across).Should().Be((me, others, "—", "Faster in 1 of 1 chats"));
        view.Profile.Rows.Should().NotContain(bar => bar.Label == "Median response");
    }

    [Fact]
    public void Restarts_GiveThePartnerTheRestOfTheTypicalChat()
    {
        // Arrange
        ChatSummary WithInitiative(double? mine) => Chat(Side(), Side()) with { OwnerInitiativeSharePercentage = mine };

        // Act
        var row = Row(View(WithInitiative(60), WithInitiative(40), WithInitiative(70), WithInitiative(null)), "restarts");

        // Assert
        row.Me.Should().Be("60.00%");
        row.Others.Should().Be("40.00%");
        row.Ratio.Should().Be("1.50×");
        row.Across.Should().Be("More often in 2 of 3 chats");
    }

    [Fact]
    public void Restarts_CountTheChatsOnTheSideOfTheRatio()
    {
        // Arrange
        ChatSummary WithInitiative(double mine) => Chat(Side(), Side()) with { OwnerInitiativeSharePercentage = mine };

        // Act
        var row = Row(View(WithInitiative(40), WithInitiative(30), WithInitiative(60)), "restarts");

        // Assert
        row.Ratio.Should().Be("0.67×");
        row.Across.Should().Be("Less often in 2 of 3 chats");
    }

    [Fact]
    public void Restarts_WhereITypicallyNeverWriteFirst_CountTheChatsWhereIDoLessOften()
    {
        // Arrange
        ChatSummary WithInitiative(double mine) => Chat(Side(), Side()) with { OwnerInitiativeSharePercentage = mine };
        ChatSummary GroupWithInitiative(double mine) => Group(5, Side(), Side()) with { OwnerInitiativeSharePercentage = mine };

        // Act
        var chats = Row(View(WithInitiative(0), WithInitiative(0), WithInitiative(0), WithInitiative(80)), "restarts");
        var groups = Row(GroupView(GroupWithInitiative(0), GroupWithInitiative(0), GroupWithInitiative(0), GroupWithInitiative(80)), "restarts");

        // Assert
        (chats.Me, chats.Ratio, chats.Across).Should().Be(("0%", "—", "Less often in 3 of 4 chats"));
        (groups.Me, groups.Ratio, groups.Across).Should().Be(("0%", "—", "Below the per-member average in 3 of 4 groups"));
    }

    [Fact]
    public void GroupCaption_CallsTheRowsWeighedAgainstOneMemberByTheirTitles()
    {
        // Act
        var view = GroupView(Group(5, Side(), Side()));

        // Assert
        view.Caption.Should().Contain("in Messages and Initiatives “×” weighs me against the average other member");
        view.Rows.Should().ContainSingle(row => row.Title == "Messages");
        view.Rows.Should().ContainSingle(row => row.Title.StartsWith("Initiatives", StringComparison.Ordinal));
    }

    [Fact]
    public void GroupCaption_SaysGroupsWhereASideWroteNothingAreLeftOut()
    {
        // Act
        var view = GroupView(Group(5, Side(), Side()));

        // Assert
        view.Caption.Should().EndWith("groups under 10 messages or where a side wrote nothing are left out.");
    }

    [Fact]
    public void Groups_WeighMyMessagesAgainstTheAverageOtherMember()
    {
        // Arrange
        var lively = Group(5, Side(60), Side(140));
        var quiet = Group(3, Side(10), Side(80));
        var unknownMembers = Group(1, Side(10), Side(10));

        // Act
        var row = Row(GroupView(lively, quiet, unknownMembers), "messages");

        // Assert
        row.Me.Should().Be("80 · 25.81%");
        row.Others.Should().Be("230 · 74.19%");
        row.Ratio.Should().Be("0.93×");
        row.Across.Should().Be("Below the per-member average in 1 of 2 groups");
    }

    [Fact]
    public void Groups_ShareTheOtherMembersRestartsPerMember()
    {
        // Arrange
        var lively = Group(5, Side(), Side()) with { OwnerInitiativeSharePercentage = 40 };
        var quiet = Group(3, Side(), Side()) with { OwnerInitiativeSharePercentage = 20 };

        // Act
        var row = Row(GroupView(lively, quiet), "restarts");

        // Assert
        row.Title.Should().Be("Initiatives after 6 h silence (typical group)");
        row.Me.Should().Be("30.00%");
        row.Others.Should().Be("27.50% per member");
        row.Ratio.Should().Be("1.09×");
        row.Across.Should().Be("Above the per-member average in 1 of 2 groups");
    }

    [Fact]
    public void Groups_CountRatesAcrossGroups()
    {
        // Arrange
        var group = Group(4, Side(text: 10, chars: 300), Side(text: 30, chars: 300));

        // Act
        var row = Row(GroupView(group), "avgLength");

        // Assert
        row.Across.Should().Be("Longer in 1 of 1 groups · typical 30.00 chars vs 10.00 chars");
    }

    [Fact]
    public void PeakHour_IsTheBusiestPooledHour_AndChatsShareItOneByOne()
    {
        // Arrange
        var apart = Chat(Side() with { HourCounts = Hours(23, 10) }, Side() with { HourCounts = Hours(17, 10) });
        var together = Chat(Side() with { HourCounts = Hours(23, 5) }, Side() with { HourCounts = Hours(23, 5) });

        // Act
        var row = Row(View(apart, together), "peakHour");

        // Assert
        row.Me.Should().Be("23:00 – 00:00");
        row.Others.Should().Be("17:00 – 18:00");
        row.Ratio.Should().Be("—");
        row.Across.Should().Be("Same peak hour in 1 of 2 chats");
    }

    [Fact]
    public void LanguageMix_WeighsEachChatByTheSidesTextMessages()
    {
        // Arrange
        var native = Chat(Side(text: 120) with { Languages = [new("uk", 1)] }, Side());
        var mixed = Chat(
            Side(text: 40) with
            {
                Languages = [new("ru", 0.5), new("en", 0.5)],
            },
            Side());

        // Act
        var row = Row(View(native, mixed), "languages");

        // Assert
        row.Me.Should().Be("uk 75.00% · en 12.50%");
        row.Others.Should().Be("—");
        (row.Ratio, row.Across).Should().Be(("—", "—"));
    }

    [Fact]
    public void LanguageMix_ReadsTheSharesOfTheGlobalLanguageSplit()
    {
        // Arrange — a fifth of the text went undetected, and "co" is too few messages to name.
        var mixed = Chat(
            Side(text: 300) with
            {
                Languages =
                [
                    new("ru", 0.5),
                    new("uk", 0.29),
                    new("co", 0.01),
                ],
            },
            Side());
        var native = Chat(Side(text: 100) with { Languages = [new("uk", 0.9)] }, Side());
        var result = new GlobalAnalysisResult([mixed, native], new GlobalStatisticsOptions { MinMessagesPerChat = Floor });

        // Act
        var mix = Row(new GlobalMeVsPartnersView(result, DialogKind.Private, new StatisticsConfiguration()), "languages").Me;
        var split = new GlobalRelationshipsView(result, DialogKind.Private).GlobalLanguageSplit;

        // Assert
        mix.Should().Be(string.Join(" · ", split.Take(2).Select(slice => $"{slice.Language} {NumberFormat.PercentValue(slice.Share)}")));
        mix.Should().Be("uk 44.25% · ru 37.50%");
    }

    [Fact]
    public void NoChats_LeaveEveryValueBlank()
    {
        // Act
        var view = View();

        // Assert
        (Row(view, "messages").Me, Row(view, "calls").Me).Should().Be(("0", "0"));
        view.Rows.Where(row => row.Key is not ("messages" or "calls")).Should().OnlyContain(row => row.Me == "—" && row.Across == "—");
    }
}
