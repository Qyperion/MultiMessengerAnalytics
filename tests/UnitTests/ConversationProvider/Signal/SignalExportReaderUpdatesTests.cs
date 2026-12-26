using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Text.Json.Nodes;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.ConversationProvider.Signal.SignalExport;
using static MultiMessengerAnalytics.UnitTests.TestSupport.FileImports;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Signal;

public class SignalExportReaderUpdatesTests
{
    private static readonly string TeamId = ExportIds.Of("Team");

    private static async Task<(ExportSummary Summary, RecordingCorpusSink Sink)> ReadAsync(SignalExport export)
    {
        var sink = new RecordingCorpusSink();
        return (await export.ReadAsync(sink), sink);
    }

    /// <summary>A call with one person; a value given as null is left out, as the exporter leaves out a default.</summary>
    private static JsonObject Call(string? type, string? direction, string? state)
    {
        var call = new JsonObject { ["callId"] = "161785824215933742" };
        foreach (var (key, value) in new[] { ("type", type), ("direction", direction), ("state", state) })
        {
            if (value is not null)
                call[key] = value;
        }

        call["startedCallTimestamp"] = Number(FirstSentMs);
        call["read"] = true;
        return new JsonObject { ["individualCall"] = call };
    }

    /// <param name="updates">Pairs of the kind of a change and its fields.</param>
    private static JsonObject GroupChange(params (string Kind, JsonObject Fields)[] updates) => new()
    {
        ["groupChange"] = new JsonObject
        {
            ["updates"] = new JsonArray([.. updates.Select(update => (JsonNode)new JsonObject { [update.Kind] = update.Fields })]),
        },
    };

    [Theory]
    [InlineData("OUTGOING", "ACCEPTED", true, DtoCallDiscardReason.Answered)]
    [InlineData("INCOMING", "ACCEPTED", false, DtoCallDiscardReason.Answered)]
    [InlineData("INCOMING", "NOT_ACCEPTED", false, DtoCallDiscardReason.Busy)]
    [InlineData("OUTGOING", "NOT_ACCEPTED", true, DtoCallDiscardReason.Missed)]
    [InlineData("INCOMING", "MISSED", false, DtoCallDiscardReason.Missed)]
    [InlineData("OUTGOING", "MISSED", true, DtoCallDiscardReason.Missed)]
    [InlineData("OUTGOING", "MISSED_NOTIFICATION_PROFILE", true, DtoCallDiscardReason.Missed)]
    [InlineData(null, "NOT_ACCEPTED", false, DtoCallDiscardReason.Busy)]
    [InlineData("UNKNOWN_DIRECTION", "MISSED", false, DtoCallDiscardReason.Missed)]
    [InlineData("OUTGOING", null, true, DtoCallDiscardReason.Answered)]
    [InlineData("INCOMING", "UNKNOWN_STATE", false, DtoCallDiscardReason.Answered)]
    [InlineData(null, null, false, DtoCallDiscardReason.Answered)]
    public async Task ReadAsync_CallWithOnePerson_WhoCalledFromTheDirection_HowItEndedFromTheStateAndTheDirection(
        string? direction, string? state, bool isByOwner, DtoCallDiscardReason reason)
    {
        // Act
        var (summary, sink) = await ReadAsync(WithChats().Update(AlexChat, FirstSentMs, Call("AUDIO_CALL", direction, state)));

        // Assert
        sink.Started.Single().Messages.Single().Should().BeEquivalentTo(new
        {
            FromId = isByOwner ? OwnerId : AlexId,
            Call = new DtoCall { Type = DtoCallType.AudioCall, DiscardReason = reason },
        });
        summary.UnknownValues.Should().BeEmpty();
    }

    [Fact]
    public async Task ReadAsync_CallWithOnePerson_VideoToldFromAudio_AnUnknownStateNamedAndLeftUntold()
    {
        // Act
        var (summary, sink) = await ReadAsync(WithChats()
            .Update(AlexChat, FirstSentMs, Call("VIDEO_CALL", "INCOMING", "ACCEPTED"))
            .Update(AlexChat, FirstSentMs + 1, Call(null, "INCOMING", "ACCEPTED"))
            .Update(AlexChat, FirstSentMs + 2, Call("AUDIO_CALL", "INCOMING", "FUTURE_STATE")));

        // Assert
        sink.Started.Single().Messages.Select(message => message.Call).Should().Equal(
            new DtoCall { Type = DtoCallType.VideoCall, DiscardReason = DtoCallDiscardReason.Answered },
            new DtoCall { Type = DtoCallType.AudioCall, DiscardReason = DtoCallDiscardReason.Answered },
            new DtoCall { Type = DtoCallType.AudioCall, DiscardReason = DtoCallDiscardReason.None });
        summary.UnknownValues.Should().Equal("individualCall.state=FUTURE_STATE");
    }

    [Fact]
    public async Task ReadAsync_GroupCall_ByWhoStartedIt_LastingFromStartToEnd()
    {
        // Act
        var (_, sink) = await ReadAsync(WithChats()
            .Update(GroupChat, FirstSentMs, new JsonObject
            {
                ["groupCall"] = new JsonObject
                {
                    ["state"] = "GENERIC",
                    ["startedCallRecipientId"] = Number(DariaRecipient),
                    ["startedCallTimestamp"] = Number(FirstSentMs),
                    ["endedCallTimestamp"] = Number(FirstSentMs + 125_400),
                },
            })
            .Update(GroupChat, FirstSentMs + 1, new JsonObject
            {
                ["groupCall"] = new JsonObject
                {
                    ["state"] = "MISSED",
                    ["ringerRecipientId"] = Number(AlexRecipient),
                    ["startedCallTimestamp"] = Number(FirstSentMs + 1),
                },
            }));

        // Assert
        sink.Started.Single().Messages.Select(message => (message.FromId, message.Call)).Should().Equal(
            (DariaId, new DtoCall { Type = DtoCallType.GroupCall, Duration = 125 }),
            (AlexId, new DtoCall { Type = DtoCallType.GroupCall }));
    }

    [Fact]
    public async Task ReadAsync_GroupChange_MessagePerKindOfChange_WithNextIds_OutOfThePerUserScopes()
    {
        // Act
        var (summary, sink) = await ReadAsync(WithChats().Update(GroupChat, FirstSentMs, GroupChange(
            ("groupNameUpdate", new JsonObject { ["updaterAci"] = OwnerAci, ["newGroupName"] = "Team 2" }),
            ("groupMemberAddedUpdate", new JsonObject { ["updaterAci"] = OwnerAci, ["newMemberAci"] = AlexAci }),
            ("groupMemberJoinedByLinkUpdate", new JsonObject { ["newMemberAci"] = DariaAci }),
            ("groupAvatarUpdate", new JsonObject { ["updaterAci"] = AlexAci }),
            ("groupMemberRemovedUpdate", new JsonObject { ["removerAci"] = AlexAci, ["removedAci"] = DariaAci })))
            .Text(GroupChat, SelfRecipient, FirstSentMs + 1000, "hi"));

        // Assert
        var messages = sink.Started.Single().Messages.Where(message => message.ServiceAction is not null).ToList();
        messages.Select(message => message.MessageId).Should().Equal(IdAt(FirstSentMs), IdAt(FirstSentMs, 1), IdAt(FirstSentMs, 2));
        messages.Should().OnlyContain(message => message.FromId == string.Empty && message.Date == At(FirstSentMs));
        messages.Select(message => message.ServiceAction).Should().BeEquivalentTo(new[]
        {
            new DtoServiceAction { Type = DtoMembershipEventType.Joined, AffectedUserIds = [AlexId, DariaId], ActorUserId = OwnerId },
            new DtoServiceAction { Type = DtoMembershipEventType.Left, AffectedUserIds = [DariaId], ActorUserId = AlexId },
            new DtoServiceAction { Type = DtoMembershipEventType.TitleChanged, AffectedUserIds = [], ActorUserId = OwnerId, NewTitle = "Team 2" },
        }, options => options.WithStrictOrdering());
        sink.Completed.Single().MessagesByParticipant.Should().BeEquivalentTo(new Dictionary<string, int> { [OwnerId] = 3, [AlexId] = 1 });
        summary.ServiceLines.Should().Be(0);
    }

    [Fact]
    public async Task ReadAsync_MemberWhoJoinedInTheHistory_HasTheDateAndWhoAddedThemInTheRoster()
    {
        // Act
        var (_, sink) = await ReadAsync(WithChats()
            .Update(GroupChat, FirstSentMs, GroupChange(("groupMemberAddedUpdate", new JsonObject { ["updaterAci"] = OwnerAci, ["newMemberAci"] = AlexAci })))
            .Update(GroupChat, FirstSentMs + 5000, GroupChange(("groupInvitationAcceptedUpdate", new JsonObject { ["newMemberAci"] = DariaAci })))
            .Text(GroupChat, AlexRecipient, FirstSentMs + 6000, "hi"));

        // Assert
        sink.Completed.Single().Roster!.Participants.Select(place => (place.UserId, place.JoinedDate, place.InviterUserId)).Should().Equal(
            (OwnerId, null, null),
            (AlexId, At(FirstSentMs), OwnerId),
            (DariaId, At(FirstSentMs + 5000), null));
    }

    [Fact]
    public async Task ReadAsync_GroupChangeOfNoMemberOrName_IsALineOfTheService()
    {
        // Act
        var (summary, sink) = await ReadAsync(WithChats()
            .Text(GroupChat, AlexRecipient, FirstSentMs, "hi")
            .Update(GroupChat, FirstSentMs + 1, GroupChange(("groupDescriptionUpdate", new JsonObject { ["newDescription"] = "about us" })))
            .Update(GroupChat, FirstSentMs + 2, GroupChange(("groupJoinRequestApprovalUpdate", new JsonObject { ["requestorAci"] = DariaAci, ["updaterAci"] = OwnerAci })))
            .Update(GroupChat, FirstSentMs + 3, GroupChange(("groupFutureUpdate", new JsonObject()))));

        // Assert
        sink.Started.Single().Messages.Should().ContainSingle();
        summary.ServiceLines.Should().Be(3);
        summary.UnknownActions.Should().Equal("groupChange.groupFutureUpdate");
    }

    [Fact]
    public async Task ReadAsync_Pin_MarksTheMessageItNames_ItsOwnLineLeftOut()
    {
        // Act
        var (summary, sink) = await ReadAsync(WithChats()
            .Text(AlexChat, AlexRecipient, FirstSentMs, "pin me")
            .Text(AlexChat, SelfRecipient, FirstSentMs + 1, "not me")
            .Update(AlexChat, FirstSentMs + 2, new JsonObject
            {
                ["pinMessage"] = new JsonObject { ["targetSentTimestamp"] = Number(FirstSentMs), ["authorId"] = Number(AlexRecipient) },
            })
            .Update(AlexChat, FirstSentMs + 3, new JsonObject
            {
                ["pinMessage"] = new JsonObject { ["targetSentTimestamp"] = Number(FirstSentMs + 1), ["authorId"] = Number(AlexRecipient) },
            }));

        // Assert
        sink.Started.Single().Messages.Should().HaveCount(2);
        sink.Completed.Single().Patches.PinnedMessageIds.Should().BeEquivalentTo([IdAt(FirstSentMs)]);
        summary.ServiceLines.Should().Be(2);
    }

    [Fact]
    public async Task ReadAsync_OtherUpdates_AreLinesOfTheService_AnUnknownOneNamed()
    {
        // Act
        var (summary, sink) = await ReadAsync(WithChats()
            .Text(AlexChat, AlexRecipient, FirstSentMs, "hi")
            .Update(AlexChat, FirstSentMs + 1, Json("""{"simpleUpdate":{"type":"JOINED_SIGNAL"}}"""))
            .Update(AlexChat, FirstSentMs + 2, Json("""{"expirationTimerChange":{"expiresInMs":"86400000"}}"""))
            .Update(AlexChat, FirstSentMs + 3, Json("""{"profileChange":{"previousName":"Al","newName":"Alex"}}"""))
            .Update(AlexChat, FirstSentMs + 4, Json("""{"futureUpdate":{}}""")));

        // Assert
        sink.Started.Single().Messages.Should().ContainSingle();
        summary.ServiceLines.Should().Be(3);
        summary.UnknownActions.Should().Equal("futureUpdate");
    }
}
