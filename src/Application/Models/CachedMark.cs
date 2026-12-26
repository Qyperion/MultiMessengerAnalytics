namespace MultiMessengerAnalytics.Application.Models;

/// <summary>The mark of a chat whose messages are already on this computer, in the chat lists and the chat finder.</summary>
public static class CachedMark
{
    public const string Label = "cached";

    public const string Hint = "Already downloaded — opening fetches only what is new.";
}
