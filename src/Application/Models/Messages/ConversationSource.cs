using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Models.Messages;

/// <param name="OwnerId">Puts the owner's messages on the right in a private chat.</param>
public sealed record ConversationSource(
    IReadOnlyCollection<Message> Messages,
    IReadOnlyDictionary<string, string> Names,
    IReadOnlyDictionary<string, string> Colors,
    string? OwnerId,
    bool IsGroup,
    bool WithinPeriod)
{
    /// <summary>What the analysis the messages come from knows about them.</summary>
    public SourceData KnownData { get; init; } = SourceData.All;

    public bool Tells(SourceData data) => KnownData.HasFlag(data);

    /// <summary>The conversation the messages belong to, for what the provider is asked about one of them; null where
    /// they are shown without it.</summary>
    public (ConversationKind Kind, string Id)? Conversation { get; init; }

    /// <param name="rosterNames">Of those a service line may name without a message of theirs in
    /// <paramref name="statistics"/>, as <see cref="RosterNames"/> builds them.</param>
    public static ConversationSource Of(
        DialogAnalysisResult statistics, IReadOnlyDictionary<string, string> colors, string? ownerId, bool withinPeriod,
        IReadOnlyDictionary<string, string> rosterNames)
    {
        var names = rosterNames.ToDictionary(entry => entry.Key, entry => MemberDisplayName.Of(entry.Value, entry.Key), StringComparer.Ordinal);
        foreach (var user in statistics.Users)
            if (!string.IsNullOrEmpty(user.Id))
                names[user.Id] = MemberDisplayName.Of(user);

        return new ConversationSource(
            statistics.Messages, names, colors, ownerId, statistics.DialogKind == DialogKind.Group, withinPeriod)
        {
            KnownData = statistics.Configuration.KnownData,
            Conversation = (statistics.DialogKind.ToConversationKind(), statistics.TargetDialogId),
        };
    }

    public static ConversationSource Of(ChannelAnalysisResult statistics)
    {
        var none = new Dictionary<string, string>();
        return new ConversationSource(statistics.Messages, none, none, OwnerId: null, IsGroup: false, WithinPeriod: false)
        {
            IsChannel = true,
            KnownData = statistics.Configuration.KnownData,
            Conversation = (ConversationKind.Channel, statistics.TargetChannelId),
        };
    }

    public bool IsChannel { get; init; }

    public string NameOf(string userId) => Names.GetValueOrDefault(userId, userId);

    public string ColorOf(string userId) =>
        IsChannel ? SeriesColorsPalette.WholeConversation : Colors.GetValueOrDefault(userId, UserColorsPalette.Others);

    public bool IsOwn(Message message) => !IsGroup && OwnerId is { Length: > 0 } && message.FromId == OwnerId;
}
