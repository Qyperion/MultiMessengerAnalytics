namespace MultiMessengerAnalytics.ConversationProvider.Diagnostics;

public static class DiagnosticsMasking
{
    public const string Redacted = "[redacted]";

    public static string Phone(string phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
            return "(none)";

        var trimmed = phone.Trim();
        return trimmed.Length <= 4
            ? "***"
            : $"{trimmed[..3]}***{trimmed[^2..]}";
    }

    public static string? Session(string? sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
            return null;

        return sessionId.Length <= 6
            ? "***"
            : $"…{sessionId[^4..]}";
    }
}
