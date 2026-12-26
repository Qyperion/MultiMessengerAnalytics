using MultiMessengerAnalytics.ConversationProvider.Models.Base;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport;

/// <summary>For a format whose times carry no zone: makes a chat's messages, oldest first, what its file read in
/// <paramref name="zone"/> would have made them, though they were read in <paramref name="readIn"/>.</summary>
public delegate void ExportZoneChange(IReadOnlyList<DtoMessage> messages, TimeZoneInfo readIn, TimeZoneInfo zone);
