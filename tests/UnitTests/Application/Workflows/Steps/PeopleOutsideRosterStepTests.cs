using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows.Steps;

[Collection(NoRetryDelay.Collection)]
public class PeopleOutsideRosterStepTests
{
    [Fact]
    public async Task RunAsync_AsksForEachAuthorTheRosterLacks_ByTheirNewestMessage_AndKeepsWhomTheProviderNamed()
    {
        // Arrange
        var provider = new FakeDataProvider
        {
            MessageAuthorsHandler = _ => Task.FromResult<IReadOnlyList<DtoUser>>([WorkflowTestFactory.User("left")]),
        };
        var (appState, chat) = Group(provider);
        Hold(appState, chat.Id,
        [
            Written("me", "1"), Written("alice", "2"), Written("left", "3"), Written("left", "10"), Written("ghost", "4"),
            Written(string.Empty, "11"),
        ]);

        // Act
        var people = await RunAsync(appState, chat, "alice");

        // Assert
        provider.MessageAuthorBatches.Should().ContainSingle().Which.Should().BeEquivalentTo(
            [new DtoMessageAuthor("left", "10"), new DtoMessageAuthor("ghost", "4")]);
        people.OutsideRoster.Should().ContainSingle().Which.Id.Id.Should().Be("left");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RunAsync_AsksForWhomOnlyTheEventsName_WhereToldTo_AndForAnAuthorStillByAMessageOfTheirs(bool asksForPeopleOfEvents)
    {
        // Arrange
        var provider = new FakeDataProvider();
        var (appState, chat) = Group(provider);
        Hold(appState, chat.Id,
        [
            Written("writer", "1"),
            Service("2", new DtoServiceEvent { Kind = DtoServiceEventKind.ChatPhotoChanged, ActorUserId = "painter" }),
            Service("3", new DtoServiceAction { Type = DtoMembershipEventType.Joined, ActorUserId = "inviter", AffectedUserIds = ["alice", "guest"] }),
            Service("4", new DtoServiceAction { Type = DtoMembershipEventType.Left, ActorUserId = "writer", AffectedUserIds = null }),
            Service("5", new DtoServiceEvent { Kind = DtoServiceEventKind.Pinned, ActorUserId = "painter" }),
        ]);

        // Act
        await RunAsync(appState, chat, asksForPeopleOfEvents, "alice");

        // Assert
        DtoMessageAuthor[] ofEvents = [new("painter", "5"), new("inviter", "3"), new("guest", "3")];
        provider.MessageAuthorBatches.Should().ContainSingle().Which.Should().BeEquivalentTo(
            [new DtoMessageAuthor("writer", "1"), .. asksForPeopleOfEvents ? ofEvents : []]);
    }

    [Fact]
    public async Task RunAsync_AFailedBatch_IsAskedAuthorByAuthor_AndOneStillFailingStaysUnnamed()
    {
        // Arrange
        var provider = new FakeDataProvider
        {
            MessageAuthorsHandler = authors => authors.Count > 1 || authors[0].UserId == "gone"
                ? throw new InvalidOperationException("MSG_ID_INVALID")
                : Task.FromResult<IReadOnlyList<DtoUser>>([WorkflowTestFactory.User(authors[0].UserId)]),
        };
        var (appState, chat) = Group(provider);
        Hold(appState, chat.Id, [Written("left", "1"), Written("gone", "2")]);

        // Act
        var people = await RunAsync(appState, chat);

        // Assert
        provider.MessageAuthorBatches.Should().HaveCount(3);
        people.OutsideRoster.Should().ContainSingle().Which.Id.Id.Should().Be("left");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RunAsync_AfterAFailureThatLasts_AsksNoMore_AndKeepsWhomItNamed(bool sessionEnded)
    {
        // Arrange
        var authors = Enumerable.Range(1, ProviderLimits.MessageAuthorsBatchSize * 3).Select(i => string.Create(CultureInfo.InvariantCulture, $"left-{i}")).ToArray();
        var asked = 0;
        var provider = new FakeDataProvider
        {
            MessageAuthorsHandler = batch => asked++ == 0
                ? Task.FromResult<IReadOnlyList<DtoUser>>([WorkflowTestFactory.User(batch[0].UserId)])
                : throw WorkflowTestFactory.LastingFailure(sessionEnded),
        };
        var (appState, chat) = Group(provider);
        Hold(appState,
            chat.Id, [.. authors.Select((author, index) => Written(author, (index + 1).ToString(CultureInfo.InvariantCulture)))]);

        // Act
        var people = await RunAsync(appState, chat);

        // Assert
        provider.MessageAuthorBatches.Should().HaveCount(2);
        people.OutsideRoster.Should().ContainSingle();
    }

    [Fact]
    public async Task RunAsync_WithoutAConnection_RunsOutOfTriesOnce_AndNotForEachAuthorAgain()
    {
        // Arrange
        var provider = new FakeDataProvider { MessageAuthorsHandler = _ => throw new TransientProviderException(new IOException("no network")) };
        var (appState, chat) = Group(provider);
        Hold(appState, chat.Id, [Written("left-1", "1"), Written("left-2", "2")]);

        // Act
        var people = await RunAsync(appState, chat);

        // Assert
        provider.MessageAuthorBatches.Should().HaveCount(10).And.OnlyContain(batch => batch.Count == 2);
        people.OutsideRoster.Should().BeEmpty();
    }

    [Fact]
    public async Task RunAsync_AProviderThatCannotLookAuthorsUp_IsNotAsked()
    {
        // Arrange
        var provider = new FakeDataProvider { Capabilities = ProviderSets.AllCapabilities & ~ProviderCapabilities.AuthorLookup };
        var (appState, chat) = Group(provider);
        Hold(appState, chat.Id, [Written("left", "1")]);

        // Act
        var people = await RunAsync(appState, chat);

        // Assert
        provider.MessageAuthorBatches.Should().BeEmpty();
        people.OutsideRoster.Should().BeEmpty();
    }

    [Fact]
    public async Task RunAsync_APrivateChat_IsNotAsked()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var appState = WorkflowTestFactory.State(provider);
        appState.User = WorkflowTestFactory.User("me");
        var dialog = WorkflowTestFactory.Dialog("dlg-1", recipient: WorkflowTestFactory.User("friend"));
        Hold(appState, dialog.Id, [Written("stranger", "1")]);
        var step = new PeopleOutsideRosterStep { AppState = appState, Conversation = ConversationDescriptor.FromDialog(dialog) };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.MessageAuthorBatches.Should().BeEmpty();
    }

    private static (ScopedAppState AppState, DtoChat Chat) Group(FakeDataProvider provider)
    {
        var appState = WorkflowTestFactory.State(provider);
        appState.User = WorkflowTestFactory.User("me");
        return (appState, WorkflowTestFactory.Chat("chat-1"));
    }

    // Both a chat's load and the Global run ask while they hold the chunks.
    private static void Hold(ScopedAppState appState, DialogId chatId, DtoMessage[] messages)
    {
        appState.Residency.TryClaimMessageChunks(chatId);
        appState.Residency.AppendMessageChunk(chatId, new MessageChunk(messages));
    }

    private static Task<GroupPeople> RunAsync(ScopedAppState appState, DtoChat chat, params string[] memberIds) =>
        RunAsync(appState, chat, asksForPeopleOfEvents: false, memberIds);

    private static async Task<GroupPeople> RunAsync(ScopedAppState appState, DtoChat chat, bool asksForPeopleOfEvents, params string[] memberIds)
    {
        var step = new PeopleOutsideRosterStep
        {
            AppState = appState,
            Conversation = ConversationDescriptor.FromChat(chat),
            AsksForPeopleOfEvents = asksForPeopleOfEvents,
            People = new GroupPeople(new DtoChatRoster { Users = [.. memberIds.Select(id => WorkflowTestFactory.User(id))] }, []),
        };
        await step.RunAsync(new FakeStepExecutionContext(appState));
        return step.People;
    }

    private static DtoMessage Service(string messageId, DtoServiceEvent serviceEvent)
    {
        var message = Written(string.Empty, messageId);
        message.ServiceEvent = serviceEvent;
        return message;
    }

    private static DtoMessage Service(string messageId, DtoServiceAction serviceAction)
    {
        var message = Written(string.Empty, messageId);
        message.ServiceAction = serviceAction;
        return message;
    }

    private static DtoMessage Written(string fromId, string messageId)
    {
        var message = WorkflowTestFactory.Message(messageId);
        message.FromId = fromId;
        return message;
    }
}
