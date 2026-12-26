using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Application.Navigation;

/// <param name="Icon">The list's own, in the menu and on Home.</param>
/// <param name="AvatarIcon">What a conversation of the list without a photo shows in its place.</param>
public sealed record DialogListLink(string Title, string Route, string Icon, string AvatarIcon, string MenuKey, ConversationKinds Kind)
{
    /// <summary>A dialog without a recipient is in neither the private chats nor the bots.</summary>
    public bool Holds(DtoDialog dialog) => Kind switch
    {
        ConversationKinds.Private => dialog.Recipient?.IsBot == false,
        ConversationKinds.Bots => dialog.Recipient?.IsBot == true,
        _ => false,
    };
}

public static class ConversationLists
{
    public static DialogListLink PrivateChats { get; } = new("Private chats", AppRoutes.Dialogs, "user", "user", "dialogs", ConversationKinds.Private);
    public static DialogListLink Bots { get; } = new("Bots", AppRoutes.Bots, "robot", "user", "bots", ConversationKinds.Bots);
    public static DialogListLink Groups { get; } = new("Groups", AppRoutes.Groups, "usergroup-add", "team", "groups", ConversationKinds.Groups);
    public static DialogListLink Channels { get; } = new("Channels", AppRoutes.Channels, "notification", "notification", "channels", ConversationKinds.Channels);

    private static readonly DialogListLink[] All = [PrivateChats, Bots, Groups, Channels];

    /// <summary>The lists the menu and Home's cards show, in their order: those of the kinds the messenger has.</summary>
    /// <param name="offers">Whether the session's messenger has a kind of conversation; every kind when not given.</param>
    public static IReadOnlyList<DialogListLink> Shown(Func<ConversationKinds, bool>? offers = null) =>
        [.. All.Where(list => offers?.Invoke(list.Kind) ?? true)];

    /// <summary>The list a scope of Global statistics takes its chats from, and its name.</summary>
    public static DialogListLink Of(DialogKind scope) => scope == DialogKind.Group ? Groups : PrivateChats;

    public static DialogListLink Of(ConversationDescriptor conversation) => conversation switch
    {
        { Kind: ConversationKind.Group } => Groups,
        { Kind: ConversationKind.Channel } => Channels,
        { Recipient.IsBot: true } => Bots,
        _ => PrivateChats,
    };
}
