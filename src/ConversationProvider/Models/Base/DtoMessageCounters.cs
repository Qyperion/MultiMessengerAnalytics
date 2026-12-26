namespace MultiMessengerAnalytics.ConversationProvider.Models.Base;

/// <summary>A null counter was not reported: keep the cached value rather than overwrite it with null.</summary>
public sealed record DtoMessageCounters(string MessageId, int? Views, int? ForwardsCount, int? CommentsCount);
