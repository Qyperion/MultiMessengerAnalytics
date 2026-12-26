using MultiMessengerAnalytics.ConversationProvider.FileImport.Json;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.Signal.Reading;

using System.Collections.Frozen;
using System.Text.Json;

namespace MultiMessengerAnalytics.ConversationProvider.Signal.Mapping;

/// <summary>Service lines of a chat: a call, who joined or left a group and its new name become messages; a pin marks
/// the message pinned; everything else is the service's own line and is left out.</summary>
internal sealed class SignalUpdates(SignalPeople people, SignalDiagnostics diagnostics)
{
    private static readonly FrozenSet<string> GroupCallStates = new[]
    {
        "UNKNOWN_STATE", "GENERIC", "JOINED", "RINGING", "ACCEPTED", "DECLINED", "MISSED", "MISSED_NOTIFICATION_PROFILE", "OUTGOING_RING",
    }.ToFrozenSet(StringComparer.Ordinal);

    public IReadOnlyList<SignalDraft> Map(JsonElement update, SignalItem item, SignalChat chat, DtoUser author)
    {
        var kind = update.FirstKey();
        switch (kind)
        {
            case SignalKeys.IndividualCall:
                return [IndividualCallOf(update.GetProperty(kind), chat, author)];

            case SignalKeys.GroupCall:
                return [GroupCallOf(update.GetProperty(kind), author)];

            case SignalKeys.GroupChange:
                var events = MembershipOf(update.GetProperty(kind), item, chat);
                if (events.Count == 0)
                    diagnostics.ServiceLines++;

                return events;

            case SignalKeys.PinMessage:
                Pin(update.GetProperty(kind), chat);
                diagnostics.ServiceLines++;
                return [];

            case null:
                diagnostics.ServiceLines++;
                return [];

            case not null when SignalKeys.ServiceUpdates.Contains(kind):
                diagnostics.ServiceLines++;
                return [];

            default:
                diagnostics.UnknownActions.Add(kind);
                return [];
        }
    }

    // The item names the account as its author whichever way the call went; the direction tells who called. A value
    // left out is read as the schema says to read its default: an incoming audio call that was accepted. Its length is
    // not in the export, so a call that took place keeps none.
    private SignalDraft IndividualCallOf(JsonElement call, SignalChat chat, DtoUser author)
    {
        var isOutgoing = call.EnumOf("direction") switch
        {
            "OUTGOING" => true,
            null or "INCOMING" or "UNKNOWN_DIRECTION" => false,
            var direction => Unknown("individualCall.direction", direction, false),
        };

        var type = call.EnumOf("type") switch
        {
            "VIDEO_CALL" => DtoCallType.VideoCall,
            null or "AUDIO_CALL" or "UNKNOWN_TYPE" => DtoCallType.AudioCall,
            var callType => Unknown("individualCall.type", callType, DtoCallType.AudioCall),
        };

        // Not accepted is a declined call only when it came in, told as Telegram tells it, by the callee being busy:
        // Desktop and iOS write an outgoing call nobody answered so, and Telegram tells that one as missed.
        var reason = call.EnumOf("state") switch
        {
            null or "ACCEPTED" or "UNKNOWN_STATE" => DtoCallDiscardReason.Answered,
            "NOT_ACCEPTED" => isOutgoing ? DtoCallDiscardReason.Missed : DtoCallDiscardReason.Busy,
            "MISSED" or "MISSED_NOTIFICATION_PROFILE" => DtoCallDiscardReason.Missed,
            var state => Unknown("individualCall.state", state, DtoCallDiscardReason.None),
        };

        var caller = isOutgoing ? people.Owner : chat.Partner ?? author;
        var message = SignalMessageMapper.MessageOf(caller.Id.Id, string.Empty, [], new DtoMedia(), new DtoCall { Type = type, DiscardReason = reason }, []);
        return new SignalDraft(message, caller);
    }

    // Whoever started the call, else whoever rang; only a call that ended carries its length.
    private SignalDraft GroupCallOf(JsonElement call, DtoUser author)
    {
        if (call.EnumOf("state") is { } state && !GroupCallStates.Contains(state))
            diagnostics.NoteUnknownValue("groupCall.state", state);

        var starter = (call.UInt64Of("startedCallRecipientId") ?? call.UInt64Of("ringerRecipientId")) is { } starterId ? people.AuthorOf(starterId) : author;
        var duration = 0;
        if (call.MillisecondsOf("startedCallTimestamp") is { } startedMs && call.MillisecondsOf("endedCallTimestamp") is { } endedMs && endedMs >= startedMs)
            duration = (int)Math.Min((endedMs - startedMs) / 1000, int.MaxValue);

        var message = SignalMessageMapper.MessageOf(starter.Id.Id, string.Empty, [], new DtoMedia(), new DtoCall { Type = DtoCallType.GroupCall, Duration = duration }, []);
        return new SignalDraft(message, starter);
    }

    // One service line may hold several changes: those of a kind make one message, the members listed together.
    private List<SignalDraft> MembershipOf(JsonElement change, SignalItem item, SignalChat chat)
    {
        var joined = new MembershipEvent(DtoMembershipEventType.Joined);
        var left = new MembershipEvent(DtoMembershipEventType.Left);
        var renamed = new MembershipEvent(DtoMembershipEventType.TitleChanged);
        foreach (var entry in change.ItemsOf("updates"))
        {
            var kind = entry.FirstKey();
            var body = kind is null ? default : entry.GetProperty(kind);
            switch (kind)
            {
                case "groupMemberJoinedUpdate" or "groupMemberJoinedByLinkUpdate":
                    joined.Add(Person(body.BytesOf("newMemberAci")), actor: null);
                    break;
                case "groupMemberAddedUpdate":
                    joined.Add(Person(body.BytesOf("newMemberAci")), Person(body.BytesOf("updaterAci") ?? body.BytesOf("inviterAci")));
                    break;
                case "groupInvitationAcceptedUpdate":
                    joined.Add(Person(body.BytesOf("newMemberAci")), Person(body.BytesOf("inviterAci")));
                    break;
                case "groupJoinRequestApprovalUpdate":
                    if (body.IsTrue("wasApproved"))
                        joined.Add(Person(body.BytesOf("requestorAci")), Person(body.BytesOf("updaterAci")));
                    break;
                case "groupMemberLeftUpdate":
                    left.Add(Person(body.BytesOf("aci")), actor: null);
                    break;
                case "groupMemberRemovedUpdate":
                    left.Add(Person(body.BytesOf("removedAci")), Person(body.BytesOf("removerAci")));
                    break;
                case "groupNameUpdate":
                    renamed.Rename(body.StringOf("newGroupName") ?? string.Empty, Person(body.BytesOf("updaterAci")));
                    break;
                case not null when SignalKeys.OtherGroupChanges.Contains(kind):
                    break;
                default:
                    diagnostics.UnknownActions.Add($"{SignalKeys.GroupChange}.{kind}");
                    break;
            }
        }

        var date = DateTimeOffset.FromUnixTimeMilliseconds(item.DatedMs).UtcDateTime;
        foreach (var (member, inviter) in joined.Joins)
            chat.NoteJoin(member.Id.Id, date, inviter?.Id.Id);

        return [.. new[] { joined, left, renamed }.Where(happened => happened.HasHappened).Select(Draft)];
    }

    private SignalDraft Draft(MembershipEvent change)
    {
        var message = SignalMessageMapper.MessageOf(string.Empty, string.Empty, [], new DtoMedia(), new DtoCall(), []);
        message.ServiceAction = new DtoServiceAction
        {
            Type = change.Type,
            AffectedUserIds = [.. change.Members.Select(member => member.Id.Id)],
            ActorUserId = change.Actor?.Id.Id ?? string.Empty,
            NewTitle = change.NewTitle,
        };

        // A membership message stays out of the per-user scopes: its actor is on the action, and is credited with it.
        return new SignalDraft(message, change.Actor);
    }

    // A pin names its message as a quote does.
    private static void Pin(JsonElement pin, SignalChat chat)
    {
        if (pin.MillisecondsOf("targetSentTimestamp") is { } targetSentMs && chat.Find(pin.UInt64Of("authorId") ?? 0, targetSentMs) is { } id)
            chat.Pin(id);
    }

    /// <returns>Null for no ACI; <see cref="ResolvedPerson.User"/> is null for one neither a contact's nor known to
    /// be the account's.</returns>
    private ResolvedPerson? Person(byte[]? aciBytes) =>
        SignalPeople.AciOf(aciBytes) is { } aci ? new ResolvedPerson(people.ByAci(aci)) : null;

    private T Unknown<T>(string field, string value, T fallback)
    {
        diagnostics.NoteUnknownValue(field, value);
        return fallback;
    }

    private readonly record struct ResolvedPerson(DtoUser? User);

    /// <summary>The members of one kind of change in a service line, and whoever made it: the first change's maker, or
    /// the member when they made it themself.</summary>
    private sealed class MembershipEvent(DtoMembershipEventType type)
    {
        private readonly List<DtoUser> _members = [];
        private readonly List<(DtoUser Member, DtoUser? Inviter)> _joins = [];

        public DtoMembershipEventType Type => type;

        public IReadOnlyList<DtoUser> Members => _members;

        public IReadOnlyList<(DtoUser Member, DtoUser? Inviter)> Joins => _joins;

        public DtoUser? Actor { get; private set; }

        public string? NewTitle { get; private set; }

        public bool HasHappened { get; private set; }

        // A change of a member no one knows names no one: with its maker alone it would read as the maker's own.
        public void Add(ResolvedPerson? member, ResolvedPerson? actor)
        {
            if (member?.User is not { } user)
                return;

            HasHappened = true;
            var maker = actor?.User ?? user;
            Actor ??= maker;
            if (_members.TrueForAll(known => known.Id.Id != user.Id.Id))
                _members.Add(user);

            _joins.Add((user, maker.Id.Id == user.Id.Id ? null : maker));
        }

        public void Rename(string newTitle, ResolvedPerson? actor)
        {
            HasHappened = true;
            NewTitle = newTitle;
            Actor ??= actor?.User;
        }
    }
}
