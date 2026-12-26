using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services.Statistics;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Collections;
using System.Globalization;
using System.Security.Claims;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows.Steps;

public class CalculateStatisticsStepTests
{
    [Fact]
    public async Task RunAsync_ForGroup_BuildsStatisticsWithRosterNamesMeAndDeletedFallback()
    {
        // Arrange
        var appState = WorkflowTestFactory.State(new FakeDataProvider());
        appState.User = WorkflowTestFactory.User("me");
        var chat = WorkflowTestFactory.Chat("chat-1", title: "The Group");
        // The roster includes me, who is also injected as an author: the dedup path.
        var people = new GroupPeople(new DtoChatRoster { Users = [WorkflowTestFactory.User("alice"), WorkflowTestFactory.User("me")] }, []);
        var step = WorkflowTestFactory.AnalysisStep(appState, ConversationDescriptor.FromChat(chat), BuildMessages("me", "alice", "ghost"), people);

        // Act
        var result = await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        result.Should().NotBeNull();
        var statistics = appState.Residency.GetStatistics(chat.Id);
        statistics.Should().NotBeNull();
        statistics.DialogKind.Should().Be(DialogKind.Group);
        statistics.TargetDialogName.Should().Be("The Group");

        statistics.Users.Should().ContainSingle(u => u.Id == "me").Which.FirstName.Should().Be("me");
        statistics.Users.Single(u => u.Id == "alice").FirstName.Should().Be("alice");
        statistics.Users.Single(u => u.Id == "ghost").FullName.Should().Be(User.DeletedAccountName);
    }

    [Fact]
    public async Task RunAsync_ForGroup_NamesAnAuthorOutsideTheRosterWhomTheProviderNamed()
    {
        // Arrange
        var appState = WorkflowTestFactory.State(new FakeDataProvider());
        appState.User = WorkflowTestFactory.User("me");
        var chat = WorkflowTestFactory.Chat("chat-1");
        var people = new GroupPeople(
            new DtoChatRoster { Users = [WorkflowTestFactory.User("alice")] },
            [new DtoUser { Id = "left", FirstName = "Остап", LastName = "Вигаданий" }]);
        var step = WorkflowTestFactory.AnalysisStep(appState, ConversationDescriptor.FromChat(chat), BuildMessages("me", "alice", "left", "ghost"), people);

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        var statistics = appState.Residency.GetStatistics(chat.Id);
        statistics.Should().NotBeNull();
        statistics.Users.Single(u => u.Id == "left").FullName.Should().Be("Остап Вигаданий");
        statistics.Users.Single(u => u.Id == "ghost").FullName.Should().Be(User.DeletedAccountName);
        statistics.Roster.Select(member => member.UserId).Should().NotContain("left");
    }

    [Fact]
    public async Task RunAsync_BuildsTheAnalysisUnderWhatTheSessionsProviderTells()
    {
        // Arrange
        var appState = WorkflowTestFactory.State(new FakeDataProvider { Data = ProviderData.ReplyLinks | ProviderData.PostCounters });
        appState.User = WorkflowTestFactory.User("me");
        var chat = WorkflowTestFactory.Chat("chat-1", title: "The Group");
        var channel = WorkflowTestFactory.Channel("chan-1", title: "The Channel", subscribersCount: 500);
        appState.Channels = [channel];
        var channelConversation = ConversationDescriptor.FromChannel(channel);

        // Act
        await WorkflowTestFactory.AnalysisStep(appState, ConversationDescriptor.FromChat(chat), BuildMessages("me", "alice"))
            .RunAsync(new FakeStepExecutionContext(appState));
        await WorkflowTestFactory.AnalysisStep(appState, channelConversation, BuildPosts("chan-1", count: 2))
            .RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        var dialog = appState.Residency.GetStatistics(chat.Id);
        dialog.Should().NotBeNull();
        dialog.Tells(SourceData.ReplyLinks).Should().BeTrue();
        dialog.Tells(SourceData.Albums).Should().BeFalse();
        var posts = appState.Residency.GetChannelStatistics(channelConversation.ResidencyKey);
        posts.Should().NotBeNull();
        posts.Tells(SourceData.PostCounters).Should().BeTrue();
        posts.Tells(SourceData.Edits).Should().BeFalse();
    }

    [Fact]
    public async Task RunAsync_WhenConversationHasNoMessages_RecordsEmptyConversationWithoutBuildingOrThrowing()
    {
        // The domain requires at least one message; a throw here would hang the loading page on "Calculating…".

        // Arrange
        var appState = WorkflowTestFactory.State(new FakeDataProvider());
        var chat = WorkflowTestFactory.Chat("empty-group", title: "Quiet Group");

        var step = WorkflowTestFactory.AnalysisStep(appState, ConversationDescriptor.FromChat(chat), []);

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        appState.Residency.HasStatistics(chat.Id).Should().BeFalse();
        appState.Residency.IsEmptyConversation(chat.Id).Should().BeTrue();
        appState.Residency.GetEmptyConversationKind(chat.Id).Should().Be(EmptyConversationKind.NoMessages);
    }

    [Fact]
    public async Task RunAsync_ForAChatOfServiceLinesAlone_RecordsItEmptyOfMessagesByPeople()
    {
        // Arrange
        var appState = WorkflowTestFactory.State(new FakeDataProvider());
        appState.User = WorkflowTestFactory.User("me");
        var dialog = WorkflowTestFactory.Dialog("dlg-pins", recipient: WorkflowTestFactory.User("recipient"));
        var chat = WorkflowTestFactory.Chat("group-photo", title: "Photo club");

        // Act
        await WorkflowTestFactory.AnalysisStep(appState, ConversationDescriptor.FromDialog(dialog), ServiceLines())
            .RunAsync(new FakeStepExecutionContext(appState));
        await WorkflowTestFactory.AnalysisStep(appState, ConversationDescriptor.FromChat(chat), ServiceLines())
            .RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        appState.Residency.HasStatistics(dialog.Id).Should().BeFalse();
        appState.Residency.GetEmptyConversationKind(dialog.Id).Should().Be(EmptyConversationKind.ServiceLinesOnly);
        appState.Residency.HasStatistics(chat.Id).Should().BeFalse();
        appState.Residency.GetEmptyConversationKind(chat.Id).Should().Be(EmptyConversationKind.ServiceLinesOnly);
    }

    [Fact]
    public async Task RunAsync_ForAChatWithOneMessageByAPersonAmongServiceLines_BuildsItsStatistics()
    {
        // Arrange
        var appState = WorkflowTestFactory.State(new FakeDataProvider());
        appState.User = WorkflowTestFactory.User("me");
        var dialog = WorkflowTestFactory.Dialog("dlg-one", recipient: WorkflowTestFactory.User("recipient"));

        // Act
        await WorkflowTestFactory.AnalysisStep(appState, ConversationDescriptor.FromDialog(dialog), [
            .. ServiceLines(),
            new Message { MessageId = "3", FromId = "recipient", Date = new DateTime(2026, 5, 1, 12, 0, 0), Text = "hi" },
        ])
            .RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        appState.Residency.HasStatistics(dialog.Id).Should().BeTrue();
        appState.Residency.IsEmptyConversation(dialog.Id).Should().BeFalse();
    }

    [Fact]
    public async Task RunAsync_WhenMessagesArrive_ClearsAStaleEmptyFlag()
    {
        // Arrange
        var appState = WorkflowTestFactory.State(new FakeDataProvider());
        appState.User = WorkflowTestFactory.User("me");
        var dialog = WorkflowTestFactory.Dialog("dlg-refilled", recipient: WorkflowTestFactory.User("recipient"));
        appState.Residency.MarkEmptyConversation(dialog.Id, EmptyConversationKind.NoMessages);

        var step = WorkflowTestFactory.AnalysisStep(appState, ConversationDescriptor.FromDialog(dialog), BuildMessages("me", "recipient"));

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        appState.Residency.HasStatistics(dialog.Id).Should().BeTrue();
        appState.Residency.IsEmptyConversation(dialog.Id).Should().BeFalse();
    }

    [Fact]
    public async Task RunAsync_ForPrivate_BuildsStatisticsWithMeAndRecipient()
    {
        // Arrange
        var appState = WorkflowTestFactory.State(new FakeDataProvider());
        appState.User = WorkflowTestFactory.User("me");
        var dialog = WorkflowTestFactory.Dialog("dlg-1", recipient: WorkflowTestFactory.User("recipient"));

        var step = WorkflowTestFactory.AnalysisStep(appState, ConversationDescriptor.FromDialog(dialog), BuildMessages("me", "recipient"));

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        var statistics = appState.Residency.GetStatistics(dialog.Id);
        statistics.Should().NotBeNull();
        statistics.DialogKind.Should().Be(DialogKind.Private);
        statistics.TargetDialogName.Should().Be("recipient");
        statistics.Users.Select(u => u.Id).Should().BeEquivalentTo(["me", "recipient"]);
    }

    [Fact]
    public async Task RunAsync_WithSharedAnalyses_GivesTwoVisitorsTheSameOne()
    {
        // Arrange
        var shared = new SharedAnalyses();
        var channel = ConversationDescriptor.FromChannel(WorkflowTestFactory.Channel("chan-1"));

        async Task<ScopedAppState> VisitAsync()
        {
            var visitor = WorkflowTestFactory.State(new FakeDataProvider());
            visitor.User = WorkflowTestFactory.User("me");
            var dialog = WorkflowTestFactory.Dialog("dlg-1", recipient: WorkflowTestFactory.User("recipient"));
            await WorkflowTestFactory.AnalysisStep(visitor, ConversationDescriptor.FromDialog(dialog), BuildMessages("me", "recipient"), shared: shared)
                .RunAsync(new FakeStepExecutionContext(visitor));
            await WorkflowTestFactory.AnalysisStep(visitor, channel, BuildPosts("chan-1", count: 2), shared: shared)
                .RunAsync(new FakeStepExecutionContext(visitor));
            return visitor;
        }

        // Act
        var first = (await VisitAsync()).Residency;
        var second = (await VisitAsync()).Residency;

        // Assert
        second.GetStatistics("dlg-1").Should().NotBeNull().And.BeSameAs(first.GetStatistics("dlg-1"));
        second.GetChannelStatistics(channel.ResidencyKey).Should().NotBeNull().And.BeSameAs(first.GetChannelStatistics(channel.ResidencyKey));
    }

    [Fact]
    public async Task RunAsync_ForPrivate_ListsTheOwnerFirstInTheOwnersColor_WhenTheRecipientWroteFirst()
    {
        // Arrange
        var appState = WorkflowTestFactory.State(new FakeDataProvider());
        appState.User = WorkflowTestFactory.User("me");
        var dialog = WorkflowTestFactory.Dialog("dlg-owner", recipient: WorkflowTestFactory.User("recipient"));

        var step = WorkflowTestFactory.AnalysisStep(appState, ConversationDescriptor.FromDialog(dialog), BuildMessages("recipient", "me"));

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        var statistics = appState.Residency.GetStatistics(dialog.Id);
        statistics.Should().NotBeNull();
        statistics.Users.Select(user => user.Id).Should().Equal("me", "recipient");
        statistics.UsersStatistics.Where(stats => stats.User is not null).Select(stats => stats.MemberId)
            .Should().Equal("me", "recipient");

        var colors = new GroupPresentationContext(statistics).UserColorMap;
        colors["me"].Should().Be(UserColorsPalette.Primary);
        colors["recipient"].Should().Be(UserColorsPalette.Secondary);
    }

    [Fact]
    public async Task RunAsync_ForPrivate_TheRatioReadsOwnerOverRecipient_TheInverseOfTheFirstMessageOrder()
    {
        // Arrange
        var appState = WorkflowTestFactory.State(new FakeDataProvider());
        appState.User = WorkflowTestFactory.User("me");
        var dialog = WorkflowTestFactory.Dialog("dlg-ratio", recipient: WorkflowTestFactory.User("recipient"));
        var messages = BuildSequence("recipient", "recipient", "me", "recipient", "me", "recipient");

        var step = WorkflowTestFactory.AnalysisStep(appState, ConversationDescriptor.FromDialog(dialog), messages);
        var messagesRow = new TableStatItem(
            "Messages", stats => stats.CountStatistics.MessagesCount.ToString(CultureInfo.InvariantCulture), Magnitude: stats => stats.CountStatistics.MessagesCount);

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));
        var statistics = appState.Residency.GetStatistics(dialog.Id);
        statistics.Should().NotBeNull();
        var byFirstMessage = Analyses.PrivateChat(dialog.Id, "recipient", messages, statistics.Users);

        // Assert
        var (owner, recipient) = ParticipantRatio.PairFor([messagesRow], statistics.UsersStatistics)!.Value;
        owner.MemberId.Should().Be("me");
        ParticipantRatio.Format(messagesRow, owner, recipient).Should().Be(NumberFormat.Times(2, 4));

        var (first, second) = ParticipantRatio.PairFor([messagesRow], byFirstMessage.UsersStatistics)!.Value;
        ParticipantRatio.Format(messagesRow, first, second).Should().Be(NumberFormat.Times(4, 2));
    }

    [Fact]
    public async Task RunAsync_ForGroup_KeepsTheOrderOfFirstMessages()
    {
        // Arrange
        var appState = WorkflowTestFactory.State(new FakeDataProvider());
        appState.User = WorkflowTestFactory.User("me");
        var chat = WorkflowTestFactory.Chat("chat-order", title: "The Group");
        var people = new GroupPeople(new DtoChatRoster { Users = [WorkflowTestFactory.User("alice"), WorkflowTestFactory.User("bob")] }, []);
        var step = WorkflowTestFactory.AnalysisStep(appState, ConversationDescriptor.FromChat(chat), BuildMessages("alice", "me", "bob"), people);

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        var statistics = appState.Residency.GetStatistics(chat.Id);
        statistics.Should().NotBeNull();
        statistics.UsersStatistics.Where(stats => stats.User is not null).Select(stats => stats.MemberId)
            .Should().Equal("alice", "me", "bob");
    }

    [Fact]
    public async Task RunAsync_ForChannel_PublishesChannelStatisticsAndLeavesTheDialogPathUntouched()
    {
        // Arrange
        var appState = WorkflowTestFactory.State(new FakeDataProvider());
        var channel = WorkflowTestFactory.Channel("chan-1", title: "The Channel", subscribersCount: 500);
        appState.Channels = [channel];
        var conversation = ConversationDescriptor.FromChannel(channel);
        // A stale empty flag from a prior empty load must drop once posts arrive.
        appState.Residency.MarkEmptyConversation(conversation.ResidencyKey, EmptyConversationKind.NoMessages);

        var step = WorkflowTestFactory.AnalysisStep(appState, conversation, BuildPosts("chan-1", count: 5));

        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Act
        var statistics = appState.Residency.GetChannelStatistics(conversation.ResidencyKey);

        // Assert
        statistics.Should().NotBeNull();
        statistics.TargetChannelName.Should().Be("The Channel");
        statistics.SubscribersCount.Should().Be(500);
        statistics.Messages.Should().HaveCount(5);
        appState.Residency.HasStatistics(conversation.ResidencyKey).Should().BeFalse();
        appState.Residency.IsEmptyConversation(conversation.ResidencyKey).Should().BeFalse();
    }

    [Fact]
    public async Task RunAsync_ForChannelWithNoPosts_RecordsEmptyConversationWithoutBuilding()
    {
        // Arrange
        var appState = WorkflowTestFactory.State(new FakeDataProvider());
        var conversation = ConversationDescriptor.FromChannel(WorkflowTestFactory.Channel("chan-empty"));

        var step = WorkflowTestFactory.AnalysisStep(appState, conversation, []);

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        appState.Residency.HasChannelStatistics(conversation.ResidencyKey).Should().BeFalse();
        appState.Residency.IsEmptyConversation(conversation.ResidencyKey).Should().BeTrue();
    }

    [Fact]
    public async Task RunAsync_ForChannelWithOnlyServiceRecords_RecordsEmptyConversationWithoutThrowing()
    {
        // Arrange
        var appState = WorkflowTestFactory.State(new FakeDataProvider());
        var conversation = ConversationDescriptor.FromChannel(WorkflowTestFactory.Channel("chan-created"));

        var step = WorkflowTestFactory.AnalysisStep(appState, conversation, [
            new Message { MessageId = "1", FromId = "chan-created", Date = new DateTime(2026, 5, 1, 9, 0, 0) },
        ]);

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        appState.Residency.HasChannelStatistics(conversation.ResidencyKey).Should().BeFalse();
        appState.Residency.IsEmptyConversation(conversation.ResidencyKey).Should().BeTrue();
    }

    [Fact]
    public async Task RunAsync_ForChannel_WithoutPersistedRefreshInstant_FallsBackToTheLoadMoment()
    {
        // Caching off leaves no persisted "counters as of" instant; the channel is absent from AppState.Channels.

        // Arrange
        var appState = WorkflowTestFactory.State(new FakeDataProvider());
        var conversation = ConversationDescriptor.FromChannel(WorkflowTestFactory.Channel("chan-nocache"));

        var step = WorkflowTestFactory.AnalysisStep(appState, conversation, BuildPosts("chan-nocache", count: 3));

        var before = DateTime.UtcNow;
        await step.RunAsync(new FakeStepExecutionContext(appState));
        var after = DateTime.UtcNow;

        // Act
        var statistics = appState.Residency.GetChannelStatistics(conversation.ResidencyKey);

        // Assert
        statistics.Should().NotBeNull();
        // UserPrincipal is null → UTC display zone, so the fallback instant is directly comparable to UtcNow.
        statistics.CountersFetchedAt.Should().BeOnOrAfter(before).And.BeOnOrBefore(after);
        statistics.SubscribersCount.Should().BeNull();
    }

    [Fact]
    public async Task RunAsync_WhenTheLoadedChatsAreClearedMeanwhile_KeepsItsOwnMessages()
    {
        // Arrange
        var (appState, conversation) = PrivateChat();
        var messages = BuildMessages("me", "recipient");
        var step = WorkflowTestFactory.AnalysisStep(appState, conversation, messages);

        // Act
        appState.Residency.ClearCalculatedStatistics();
        appState.Residency.ClearDialogLoadState(conversation.ResidencyKey);
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        appState.Residency.GetStatistics(conversation.ResidencyKey)!.Messages.Should().HaveCount(messages.Count);
        appState.Residency.IsEmptyConversation(conversation.ResidencyKey).Should().BeFalse();
        step.Run.Messages.Should().BeEmpty("the analysis holds them now, and the finished run outlives an evicted chat");
    }

    [Fact]
    public async Task RunAsync_WhenASettingIsSavedWhileItCounts_CountsAgainUnderIt()
    {
        // Arrange
        var (appState, conversation) = PrivateChat();
        var messages = new ReadBehind(BuildMessages("me", "recipient"), onAnalysis: () =>
        {
            appState.StatisticsSettings = appState.StatisticsSettings with { DayStartHour = 0 };
            appState.Residency.ClearCalculatedStatistics();
        });

        // Act
        await WorkflowTestFactory.AnalysisStep(appState, conversation, messages).RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        appState.Residency.GetStatistics(conversation.ResidencyKey)!.Configuration.DayBoundary.StartHour.Should().Be(0);
    }

    [Fact]
    public async Task RunAsync_WhenTheTimeZoneIsSavedWhileItCounts_PublishesNothing()
    {
        // Arrange
        var (appState, conversation) = PrivateChat();
        var messages = new ReadBehind(BuildMessages("me", "recipient"), onAnalysis: () => appState.UserPrincipal = UserPrincipal.FromClaims(
            [new Claim(CustomClaimTypes.Timezone, "Asia/Tokyo")]));

        // Act
        await WorkflowTestFactory.AnalysisStep(appState, conversation, messages).RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        appState.Residency.HasStatistics(conversation.ResidencyKey).Should().BeFalse();
        appState.Residency.IsEmptyConversation(conversation.ResidencyKey).Should().BeFalse();
    }

    private static (ScopedAppState AppState, ConversationDescriptor Conversation) PrivateChat()
    {
        var appState = WorkflowTestFactory.State(new FakeDataProvider());
        appState.User = WorkflowTestFactory.User("me");
        return (appState, ConversationDescriptor.FromDialog(WorkflowTestFactory.Dialog("dlg-1", recipient: WorkflowTestFactory.User("recipient"))));
    }

    /// <summary>Messages whose second reading, the analysis after the look for an empty chat, does something first.</summary>
    private sealed class ReadBehind(IReadOnlyCollection<Message> messages, Action onAnalysis) : IReadOnlyCollection<Message>
    {
        private int _readings;

        public int Count => messages.Count;

        public IEnumerator<Message> GetEnumerator()
        {
            if (++_readings == 2)
                onAnalysis();
            return messages.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private static IReadOnlyCollection<Message> BuildPosts(string channelId, int count)
    {
        var messages = new List<Message>();
        var when = new DateTime(2026, 5, 1, 9, 0, 0);
        for (var i = 0; i < count; i++)
        {
            messages.Add(new Message
            {
                MessageId = $"post-{i}",
                FromId = channelId,
                Date = when,
                Text = "channel post",
                IsPost = true,
                Views = 10 + i,
            });
            when = when.AddHours(3);
        }
        return messages;
    }

    // Not the shared MessagesBuilder, which only emits two fixed FromIds.
    private static IReadOnlyCollection<Message> BuildMessages(params string[] fromIds)
    {
        var messages = new List<Message>();
        var when = new DateTime(2026, 5, 1, 9, 0, 0);
        for (var round = 0; round < 3; round++)
        {
            foreach (var fromId in fromIds)
            {
                messages.Add(new Message
                {
                    MessageId = $"{fromId}-{round}",
                    FromId = fromId,
                    Date = when,
                    Text = "hello there friend",
                });
                when = when.AddHours(1);
            }
        }
        return messages;
    }

    // Such as a pin and a new photo: lines of the service carry no author.
    private static List<Message> ServiceLines() =>
    [
        new Message { MessageId = "1", Date = new DateTime(2026, 5, 1, 9, 0, 0) },
        new Message { MessageId = "2", Date = new DateTime(2026, 5, 1, 10, 0, 0) },
    ];

    private static IReadOnlyCollection<Message> BuildSequence(params string[] fromIds) =>
        fromIds.Select((fromId, index) => new Message
        {
            MessageId = $"msg-{index}",
            FromId = fromId,
            Date = new DateTime(2026, 5, 1, 9, 0, 0).AddHours(index),
            Text = "hello there friend",
        }).ToList();
}
