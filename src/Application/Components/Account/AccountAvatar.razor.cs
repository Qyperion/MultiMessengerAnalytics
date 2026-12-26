using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Services;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Components.Account;

/// <summary>An account's photo, or its initials where it has none; a name of no letters gets the person glyph.</summary>
public class AccountAvatarComponent : ComponentBase
{
    private const int ShownInitials = 2;

    [Parameter] public string? PhotoSrc { get; set; }

    [Parameter, EditorRequired] public string Name { get; set; } = string.Empty;

    [Parameter, EditorRequired] public int Pixels { get; set; }

    /// <summary>For the place around to style the avatar through its own <c>::deep</c> rules.</summary>
    [Parameter] public string? Class { get; set; }

    protected string Size => Pixels.ToString(CultureInfo.InvariantCulture);

    protected string InitialsClass => Class is null ? "account-avatar__initials" : $"account-avatar__initials {Class}";

    protected string Initials => InitialsOf(Name);

    public static string InitialsOf(string name) => string.Concat(AvatarGenerator.InitialsOf(name).Take(ShownInitials));
}
