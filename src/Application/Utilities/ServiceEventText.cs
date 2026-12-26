using MultiMessengerAnalytics.Domain.Models;

using System.Text;

namespace MultiMessengerAnalytics.Application.Utilities;

public static class ServiceEventText
{
    /// <summary>What happened, without who did it; null for an event the source gave no name.</summary>
    /// <param name="otherName">The provider's own name of an <see cref="ServiceEventKind.Other"/> event.</param>
    public static string? NameOf(ServiceEventKind kind, string? otherName) => kind switch
    {
        ServiceEventKind.Pinned => "Pinned a message",
        ServiceEventKind.ChatPhotoChanged => "Chat photo changed",
        ServiceEventKind.ChatPhotoRemoved => "Chat photo removed",
        ServiceEventKind.ThemeChanged => "Theme changed",
        ServiceEventKind.WallpaperChanged => "Wallpaper changed",
        ServiceEventKind.AutoDeleteTimerChanged => "Auto-delete timer changed",
        ServiceEventKind.Gift => "Gift",
        ServiceEventKind.Boost => "Boost",
        ServiceEventKind.Screenshot => "Screenshot taken",
        ServiceEventKind.ContactJoined => "Contact joined the messenger",
        ServiceEventKind.HistoryCleared => "History cleared",
        ServiceEventKind.GameScore => "Game score",
        ServiceEventKind.GroupCallInvite => "Invited to a group call",
        ServiceEventKind.GroupCallScheduled => "Group call scheduled",
        ServiceEventKind.ChatUpgraded => "Chat upgraded",
        ServiceEventKind.TopicCreated => "Topic created",
        ServiceEventKind.TopicEdited => "Topic edited",
        ServiceEventKind.CustomAction => "Custom service line",
        ServiceEventKind.Payment => "Payment",
        ServiceEventKind.MessageUnsent => "Deleted for everyone",
        _ => otherName is { Length: > 0 } name ? InWords(name) : null,
    };

    /// <summary>"SuggestProfilePhoto" reads as "Suggest profile photo".</summary>
    public static string InWords(string providerName)
    {
        var words = new StringBuilder(providerName.Length + 8);
        for (int index = 0; index < providerName.Length; index++)
        {
            char letter = providerName[index];
            if (index > 0 && char.IsUpper(letter))
                words.Append(' ').Append(char.ToLowerInvariant(letter));
            else
                words.Append(letter);
        }

        return words.ToString();
    }
}
