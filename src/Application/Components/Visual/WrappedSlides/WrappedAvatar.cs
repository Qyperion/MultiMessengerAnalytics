using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public sealed record WrappedAvatar(string Initials, string Color)
{
    private const int MaxInitials = 2;

    public static WrappedAvatar Of(string name, string color)
    {
        string initials = AvatarGenerator.InitialsOf(name);
        return new WrappedAvatar(initials[..Math.Min(initials.Length, MaxInitials)], color);
    }

    public static IReadOnlyList<WrappedAvatar> OfConversation(WrappedYearData data) => data.Kind == DialogKind.Group
        ? [Of(data.RecipientName, WrappedColors.Group)]
        :
        [
            Of(data.Owner.Name, WrappedColors.Owner),
            Of(data.Partner?.Name ?? data.RecipientName, WrappedColors.Partner),
        ];
}
