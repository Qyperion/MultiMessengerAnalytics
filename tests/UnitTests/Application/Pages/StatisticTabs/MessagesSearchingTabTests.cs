using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Models.MessagesSearching;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class MessagesSearchingTabTests
{
    private static readonly DateTime Start = new(2024, 5, 1, 20, 0, 0);

    [Theory]
    [InlineData(DialogKind.Group, false, false, CallType.GroupCallStart, CallType.GroupCall)]
    [InlineData(DialogKind.Private, false, true, CallType.AudioCall)]
    [InlineData(DialogKind.Private, true, true, CallType.AudioCall, CallType.VideoCall)]
    [InlineData(DialogKind.Group, true, true, CallType.VideoCall, CallType.GroupCall)]
    public async Task CallSearch_OffersTheTypesTheChatHas_AndAnOutcomeOnlyBesideACallBetweenTwo(
        DialogKind kind, bool types, bool outcomes, params CallType[] calls)
    {
        // Arrange
        var chat = Chat(kind, calls);
        await using var host = new TabRenderHost(new ScopedAppState());

        // Act
        var form = await host.RenderAsync(typeof(CallSearchForm), new Dictionary<string, object>
        {
            [nameof(CallSearchForm.SearchOptions)] = new CallSearchOptions(),
            [nameof(CallSearchForm.Authors)] = Array.Empty<SearchAuthor>(),
            [nameof(CallSearchForm.CallTypes)] = chat.CallTypes,
        }, []);
        var table = await host.RenderAsync(typeof(MessagesTable), new Dictionary<string, object>
        {
            [nameof(MessagesTable.Kind)] = MessagesTableKind.Call,
            [nameof(MessagesTable.CallTypes)] = chat.CallTypes,
            [nameof(MessagesTable.Messages)] = new[] { new MessageViewModel(chat.Messages.First(), "U1") },
            [nameof(MessagesTable.Total)] = 1,
        }, []);

        // Assert
        form.Contains("Contains call types", StringComparison.Ordinal).Should().Be(types);
        form.Contains("Outcome (", StringComparison.Ordinal).Should().Be(outcomes);
        table.Contains("Outcome", StringComparison.Ordinal).Should().Be(outcomes);
    }

    [Theory]
    [InlineData("me", 0)]
    [InlineData("u1", 1)]
    public void TheChatWithOneself_HasNoSenderToChoose(string ownerId, int authors) =>
        new Probe(Chat(DialogKind.Private, []), ownerId).Authors.Should().HaveCount(authors);

    private static DialogAnalysisResult Chat(DialogKind kind, CallType[] calls)
    {
        List<Message> messages = [.. calls.Select((type, index) => new Message
        {
            MessageId = $"{index + 1}", FromId = "u1", Date = Start.AddMinutes(index), Call = new Call { Type = type, Duration = 60 },
        })];
        messages.Add(TestMessages.Text("99", "u1", Start.AddHours(1)));
        return new DialogAnalysisResult("me", "Chat", messages, TestUsers.Named("u1"), new StatisticsConfiguration(), kind);
    }

    private sealed class Probe : MessagesSearchingTabComponent
    {
        public Probe(DialogAnalysisResult statistics, string? ownerId = null)
        {
            AppState = new ScopedAppState { User = new DtoUser { Id = new UserId { Id = ownerId ?? string.Empty } } };
            Statistics = statistics;
            OnParametersSet();
        }

        public IReadOnlyList<SearchAuthor> Authors => SearchAuthors;
    }
}
