using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Utilities;

/// <summary>What recorded messages are called: a source without video messages names voice alone.</summary>
public readonly record struct VoiceLabels(bool HasVideoMessages)
{
    public static VoiceLabels For(MediaTypeSet mediaTypes) => new(mediaTypes.Contains(MediaType.VideoMsg));

    public string Tab => HasVideoMessages ? "Voice/video messages" : VoiceMessages;

    public string Messages => HasVideoMessages ? "Voice and video messages" : VoiceMessages;

    public string Card => HasVideoMessages ? "Voice & video" : VoiceMessages;

    public string ByUser => $"{Card} by user";

    public string ByMember => $"{Card} by member";

    /// <summary>Its place in the list of what a message can be, in lower case.</summary>
    public string CompositionBucket => HasVideoMessages ? "voice/video" : "voice";

    public string NoneIn(string where) => HasVideoMessages ? $"No voice or video messages {where}." : $"No voice messages {where}.";

    private const string VoiceMessages = "Voice messages";
}
