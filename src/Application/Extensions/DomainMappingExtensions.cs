using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

namespace MultiMessengerAnalytics.Application.Extensions;

public static class DomainMappingExtensions
{
    private static readonly (ProviderData Provider, SourceData Domain)[] DataKinds =
    [
        (ProviderData.PostCounters, SourceData.PostCounters),
        (ProviderData.Roster, SourceData.Roster),
        (ProviderData.CallKinds, SourceData.CallKinds),
        (ProviderData.Edits, SourceData.Edits),
        (ProviderData.ExactEdits, SourceData.ExactEdits),
        (ProviderData.Albums, SourceData.Albums),
        (ProviderData.Forwards, SourceData.Forwards),
        (ProviderData.ForwardDates, SourceData.ForwardDates),
        (ProviderData.ReplyLinks, SourceData.ReplyLinks),
        (ProviderData.TextEntities, SourceData.TextEntities),
        (ProviderData.MemberEvents, SourceData.MemberEvents),
        (ProviderData.MediaDetails, SourceData.MediaDetails),
        (ProviderData.PeopleContacts, SourceData.PeopleContacts),
        (ProviderData.DeclinedCalls, SourceData.DeclinedCalls),
        (ProviderData.CallDurations, SourceData.CallDurations),
        (ProviderData.RosterJoins, SourceData.RosterJoins),
        (ProviderData.Reactions, SourceData.Reactions),
        (ProviderData.Seconds, SourceData.Seconds),
        (ProviderData.Calls, SourceData.Calls),
        (ProviderData.EditDates, SourceData.EditDates),
        (ProviderData.ForwardSources, SourceData.ForwardSources),
        (ProviderData.StickerPacks, SourceData.StickerPacks),
        (ProviderData.InlineBots, SourceData.InlineBots),
        (ProviderData.Polls, SourceData.Polls),
        (ProviderData.Formatting, SourceData.Formatting),
    ];

    extension(ProviderData data)
    {
        public SourceData ToDomain() => DataKinds
            .Where(kind => data.HasFlag(kind.Provider))
            .Aggregate(SourceData.None, (known, kind) => known | kind.Domain);
    }

    extension(SourceData data)
    {
        public ProviderData ToProviderData() => DataKinds
            .Where(kind => data.HasFlag(kind.Domain))
            .Aggregate(ProviderData.None, (told, kind) => told | kind.Provider);

        public IEnumerable<SourceData> Kinds() => DataKinds
            .Where(kind => data.HasFlag(kind.Domain))
            .Select(kind => kind.Domain);
    }

    extension(ConversationKind kind)
    {
        public DialogKind ToDialogKind()
        {
            return kind switch
            {
                ConversationKind.Private => DialogKind.Private,
                ConversationKind.Group => DialogKind.Group,
                _ => throw new NotSupportedException()
            };
        }
    }

    extension(DialogKind kind)
    {
        public ConversationKind ToConversationKind()
        {
            return kind switch
            {
                DialogKind.Private => ConversationKind.Private,
                DialogKind.Group => ConversationKind.Group,
                _ => throw new NotSupportedException()
            };
        }
    }

    extension(IEnumerable<DtoMediaType> types)
    {
        public MediaTypeSet ToDomain() => MediaTypeSet.Of(types.Select(type => type.ToDomain()));
    }

    extension(DtoMediaType model)
    {
        public MediaType ToDomain()
        {
            return model switch
            {
                DtoMediaType.None => MediaType.None,
                DtoMediaType.Photo => MediaType.Photo,
                DtoMediaType.Video => MediaType.Video,
                DtoMediaType.Audio => MediaType.Audio,
                DtoMediaType.Sticker => MediaType.Sticker,
                DtoMediaType.File => MediaType.File,
                DtoMediaType.WebLink => MediaType.WebLink,
                DtoMediaType.Geo => MediaType.Geo,
                DtoMediaType.VoiceMsg => MediaType.VoiceMsg,
                DtoMediaType.VideoMsg => MediaType.VideoMsg,
                DtoMediaType.Other => MediaType.Other,
                DtoMediaType.Gif => MediaType.Gif,
                DtoMediaType.Poll => MediaType.Poll,
                DtoMediaType.Dice => MediaType.Dice,
                DtoMediaType.Contact => MediaType.Contact,
                DtoMediaType.SharedReel => MediaType.SharedReel,
                DtoMediaType.SharedPost => MediaType.SharedPost,
                DtoMediaType.SharedStory => MediaType.SharedStory,
                _ => throw new NotSupportedException()
            };
        }
    }

    extension(DtoUser model)
    {
        public User ToDomain()
        {
            return new User
            {
                Id = model.Id,
                FirstName = model.FirstName,
                LastName = model.LastName,
                Username = model.UserName,
                IsBot = model.IsBot,
            };
        }
    }

    extension(DtoChatParticipant model)
    {
        public ChatMember ToDomain(ZoneTimeline zones)
        {
            return new ChatMember(
                UserId: model.UserId,
                JoinedDate: model.JoinedDate?.ToZone(zones),
                InviterUserId: model.InviterUserId,
                Rank: model.Rank.ToDomain());
        }
    }

    extension(DtoChatParticipantRank model)
    {
        public ChatMemberRank ToDomain()
        {
            return model switch
            {
                DtoChatParticipantRank.Member => ChatMemberRank.Member,
                DtoChatParticipantRank.Admin => ChatMemberRank.Admin,
                DtoChatParticipantRank.Creator => ChatMemberRank.Creator,
                _ => throw new NotSupportedException()
            };
        }
    }

    extension(DtoMessage model)
    {
        /// <summary>The zones are applied once here, never inside the modules: each date in the zone of its own
        /// instant.</summary>
        public Message ToDomain(ZoneTimeline zones)
        {
            return new Message
            {
                MessageId = model.MessageId,
                FromId = model.FromId,
                Date = model.Date.ToZone(zones),
                Text = model.Text,
                Media = model.Media.ToDomain(),
                Call = model.Call?.ToDomain() ?? new Call(),
                IsForwarded = model.IsForwarded,
                ForwardInfo = model.ForwardInfo?.ToDomain(zones),
                ReplyToMessageId = model.ReplyToMessageId,
                EditDate = model.EditDate?.ToZone(zones),
                // An empty list reads back as null (SkipConstructor); the guard also spares ~85% of messages an allocation.
                Reactions = model.Reactions is { Count: > 0 } r ? r.Select(x => x.ToDomain()).ToList() : [],
                ServiceAction = model.ServiceAction?.ToDomain(),
                ServiceEvent = model.ServiceEvent?.ToDomain(),
                Entities = model.Entities is { Count: > 0 } e ? e.Select(x => x.ToDomain()).ToList() : [],
                ViaBotId = model.ViaBotId ?? string.Empty,
                ViaBotName = model.ViaBotName ?? string.Empty,
                GroupedId = model.GroupedId ?? string.Empty,
                IsPinned = model.IsPinned,
                Views = model.Views,
                ForwardsCount = model.ForwardsCount,
                CommentsCount = model.CommentsCount,
                PostAuthor = model.PostAuthor ?? string.Empty,
                IsPost = model.IsPost,
            };
        }
    }

    extension(DtoForwardInfo model)
    {
        public ForwardInfo ToDomain(ZoneTimeline zones)
        {
            return new ForwardInfo
            {
                SourceUserId = model.SourceUserId ?? string.Empty,
                SourceName = model.SourceName ?? string.Empty,
                // An unknown date must stay the default: shifted into a zone it would read as a real date in year 1.
                OriginalDate = model.OriginalDate == default ? default : model.OriginalDate.ToZone(zones),
            };
        }
    }

    extension(DtoTextEntity model)
    {
        public TextEntity ToDomain()
        {
            return new TextEntity
            {
                Type = model.Type.ToDomain(),
                Offset = model.Offset,
                Length = model.Length,
                Url = model.Url ?? string.Empty,
                UserId = model.UserId ?? string.Empty,
            };
        }
    }

    extension(DtoTextEntityType model)
    {
        public TextEntityType ToDomain()
        {
            return model switch
            {
                DtoTextEntityType.Mention => TextEntityType.Mention,
                DtoTextEntityType.MentionName => TextEntityType.MentionName,
                DtoTextEntityType.Url => TextEntityType.Url,
                DtoTextEntityType.TextUrl => TextEntityType.TextUrl,
                DtoTextEntityType.Hashtag => TextEntityType.Hashtag,
                DtoTextEntityType.BotCommand => TextEntityType.BotCommand,
                DtoTextEntityType.Code => TextEntityType.Code,
                DtoTextEntityType.Pre => TextEntityType.Pre,
                DtoTextEntityType.Spoiler => TextEntityType.Spoiler,
                DtoTextEntityType.CustomEmoji => TextEntityType.CustomEmoji,
                DtoTextEntityType.Other => TextEntityType.Other,
                DtoTextEntityType.Bold => TextEntityType.Bold,
                DtoTextEntityType.Italic => TextEntityType.Italic,
                DtoTextEntityType.Underline => TextEntityType.Underline,
                DtoTextEntityType.Strikethrough => TextEntityType.Strikethrough,
                DtoTextEntityType.Blockquote => TextEntityType.Blockquote,
                _ => throw new NotSupportedException()
            };
        }
    }

    extension(DtoServiceAction model)
    {
        public MessageServiceAction ToDomain()
        {
            return new MessageServiceAction
            {
                Type = model.Type.ToDomain(),
                AffectedUserIds = model.AffectedUserIds is { Count: > 0 } ids ? ids.ToList() : [],
                ActorUserId = model.ActorUserId,
                NewTitle = model.NewTitle,
            };
        }
    }

    extension(DtoServiceEvent model)
    {
        public MessageServiceEvent ToDomain()
        {
            return new MessageServiceEvent
            {
                Kind = model.Kind.ToDomain(),
                ActorUserId = model.ActorUserId,
                TargetMessageId = model.TargetMessageId,
                Value = model.Value,
            };
        }
    }

    extension(DtoServiceEventKind model)
    {
        public ServiceEventKind ToDomain()
        {
            return model switch
            {
                DtoServiceEventKind.Other => ServiceEventKind.Other,
                DtoServiceEventKind.Pinned => ServiceEventKind.Pinned,
                DtoServiceEventKind.ChatPhotoChanged => ServiceEventKind.ChatPhotoChanged,
                DtoServiceEventKind.ChatPhotoRemoved => ServiceEventKind.ChatPhotoRemoved,
                DtoServiceEventKind.ThemeChanged => ServiceEventKind.ThemeChanged,
                DtoServiceEventKind.WallpaperChanged => ServiceEventKind.WallpaperChanged,
                DtoServiceEventKind.AutoDeleteTimerChanged => ServiceEventKind.AutoDeleteTimerChanged,
                DtoServiceEventKind.Gift => ServiceEventKind.Gift,
                DtoServiceEventKind.Boost => ServiceEventKind.Boost,
                DtoServiceEventKind.Screenshot => ServiceEventKind.Screenshot,
                DtoServiceEventKind.ContactJoined => ServiceEventKind.ContactJoined,
                DtoServiceEventKind.HistoryCleared => ServiceEventKind.HistoryCleared,
                DtoServiceEventKind.GameScore => ServiceEventKind.GameScore,
                DtoServiceEventKind.GroupCallInvite => ServiceEventKind.GroupCallInvite,
                DtoServiceEventKind.GroupCallScheduled => ServiceEventKind.GroupCallScheduled,
                DtoServiceEventKind.ChatUpgraded => ServiceEventKind.ChatUpgraded,
                DtoServiceEventKind.TopicCreated => ServiceEventKind.TopicCreated,
                DtoServiceEventKind.TopicEdited => ServiceEventKind.TopicEdited,
                DtoServiceEventKind.CustomAction => ServiceEventKind.CustomAction,
                DtoServiceEventKind.Payment => ServiceEventKind.Payment,
                DtoServiceEventKind.MessageUnsent => ServiceEventKind.MessageUnsent,
                _ => throw new NotSupportedException()
            };
        }
    }

    extension(DtoMembershipEventType model)
    {
        public MembershipEventType ToDomain()
        {
            return model switch
            {
                DtoMembershipEventType.Joined => MembershipEventType.Joined,
                DtoMembershipEventType.Left => MembershipEventType.Left,
                DtoMembershipEventType.TitleChanged => MembershipEventType.TitleChanged,
                _ => throw new NotSupportedException()
            };
        }
    }

    extension(DtoReaction model)
    {
        public Reaction ToDomain()
        {
            return new Reaction
            {
                Emoji = model.Emoji,
                Count = model.Count,
                IsCustomEmoji = model.IsCustomEmoji,
                ReactorUserIds = model.ReactorUserIds is { Count: > 0 } ids ? ids.ToArray() : [],
            };
        }
    }

    extension(DtoMedia model)
    {
        public Media ToDomain()
        {
            return new Media
            {
                Size = model.Size,
                Type = model.Type.ToDomain(),
                DurationSeconds = model.DurationSeconds,
                FileName = model.FileName ?? string.Empty,
                Url = model.Url ?? string.Empty,
                StickerAltEmoji = model.StickerAltEmoji ?? string.Empty,
                StickerId = model.StickerId,
                StickerSetId = model.StickerSetId,
                StickerSetAccessHash = model.StickerSetAccessHash,
                Poll = model.Poll?.ToDomain(),
                DiceEmoji = model.DiceEmoji ?? string.Empty,
                DiceValue = model.DiceValue,
            };
        }
    }

    extension(DtoPoll model)
    {
        public Poll ToDomain()
        {
            return new Poll
            {
                Question = model.Question ?? string.Empty,
                IsClosed = model.IsClosed,
                IsQuiz = model.IsQuiz,
                IsMultipleChoice = model.IsMultipleChoice,
                TotalVoters = model.TotalVoters,
                Options = model.Options is { Count: > 0 } options
                    ? options.Select(option => new PollOption
                    {
                        Text = option.Text ?? string.Empty,
                        Voters = option.Voters,
                        IsChosen = option.IsChosen,
                    }).ToList()
                    : [],
            };
        }
    }

    extension(DtoCallType model)
    {
        public CallType ToDomain()
        {
            return model switch
            {
                DtoCallType.None => CallType.None,
                DtoCallType.AudioCall => CallType.AudioCall,
                DtoCallType.VideoCall => CallType.VideoCall,
                DtoCallType.GroupCall => CallType.GroupCall,
                DtoCallType.GroupCallStart => CallType.GroupCallStart,
                _ => throw new NotSupportedException()
            };
        }
    }

    extension(DtoCallDiscardReason model)
    {
        public CallDiscardReason ToDomain()
        {
            return model switch
            {
                DtoCallDiscardReason.None => CallDiscardReason.None,
                DtoCallDiscardReason.Missed => CallDiscardReason.Missed,
                DtoCallDiscardReason.Busy => CallDiscardReason.Busy,
                DtoCallDiscardReason.Hangup => CallDiscardReason.Hangup,
                DtoCallDiscardReason.Disconnect => CallDiscardReason.Disconnect,
                DtoCallDiscardReason.Answered => CallDiscardReason.Answered,
                _ => throw new NotSupportedException()
            };
        }
    }

    extension(DtoCall model)
    {
        public Call ToDomain()
        {
            return new Call
            {
                Duration = model.Duration,
                Type = model.Type.ToDomain(),
                DiscardReason = model.DiscardReason.ToDomain(),
            };
        }
    }
}
