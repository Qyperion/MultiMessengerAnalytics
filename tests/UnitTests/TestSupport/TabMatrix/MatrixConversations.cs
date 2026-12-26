using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.TestData.Generation;
using MultiMessengerAnalytics.TestData.Scenario;
using MultiMessengerAnalytics.TestData.Worlds;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TabMatrix;

/// <summary>A conversation of a generated world, imported as the app imports an export, under the name a failure gives it.</summary>
internal sealed record MatrixConversation(string Shape, ImportedExport Export, ImportedConversation Imported)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public string Id => Imported.Conversation.Id;

    public Task<DialogAnalysisResult> AnalyzeAsync(Knowledge knowledge) =>
        Export.AnalyzeAsync(Imported, knowledge.KnownData, knowledge.MediaTypes);

    /// <summary>What the channel's page computes: its posts under what the source tells, with the subscribers only a
    /// source of post counters gives.</summary>
    public ChannelAnalysisResult AnalyzeChannel(Knowledge knowledge)
    {
        var messages = Imported.Messages.Select(message => message.ToDomain(ZoneTimeline.Utc)).ToList();
        var configuration = new StatisticsConfiguration().WithSource(knowledge.KnownData, knowledge.MediaTypes);
        return new ChannelAnalysisResult(
            Id, Imported.Conversation.Title ?? string.Empty, messages, configuration,
            knowledge.Tells(SourceData.PostCounters) ? MatrixConversations.Subscribers : null,
            WorldGenerator.EndUtc, Cancellation);
    }

    /// <summary>A circuit signed in to the world's account with a provider that describes itself as
    /// <paramref name="knowledge"/> does.</summary>
    public async Task<ScopedAppState> SessionAsync(Knowledge knowledge)
    {
        var appState = new ScopedAppState();
        appState.Services.DataProvider = knowledge.Provider();
        appState.User = await Export.Provider.GetUserInfo(Cancellation);
        return appState;
    }

    public override string ToString() => Shape;
}

/// <summary>The conversations every tab is rendered for: a rich private chat, groups, the chat with oneself, a bot, the
/// channels and each conversation that tends to break rendering.</summary>
internal static class MatrixConversations
{
    public const string RichPrivateChat = "Rich private chat";
    public const string SmallGroup = "Small group";
    public const string LargeGroup = "Large group";
    public const string ChatWithOneself = "Chat with oneself";
    public const string BotChat = "Bot";
    public const string SignedChannel = "Signed channel";
    public const string UnsignedChannel = "Unsigned channel";

    public const int Subscribers = 1_240;

    private static readonly World StandardWorld = WorldGenerator.Create(WorldGenerator.StandardSeed);
    private static readonly World EdgeWorld = EdgeCases.World();

    private static readonly Lazy<Task<ImportedExport>> Standard = new(() => ImportedTelegramExport.OfAsync(StandardWorld));
    private static readonly Lazy<Task<ImportedExport>> Edge = new(() => ImportedTelegramExport.OfAsync(EdgeWorld));

    private static readonly IReadOnlyDictionary<string, (World World, Lazy<Task<ImportedExport>> Export, Chat Chat)> Dialogs =
        new Dictionary<string, (World, Lazy<Task<ImportedExport>>, Chat)>
        {
            [RichPrivateChat] = (StandardWorld, Standard, StandardChat(chat => chat.Id == WorldGenerator.DailyPartner.Id)),
            [SmallGroup] = (StandardWorld, Standard, StandardChat(chat => chat.Name == WorldGenerator.SmallGroupName)),
            [LargeGroup] = (StandardWorld, Standard, StandardChat(chat => chat.Name == WorldGenerator.LargeGroupName)),
            [ChatWithOneself] = (StandardWorld, Standard, StandardChat(chat => chat.Kind == ChatKind.Self)),
            [BotChat] = (StandardWorld, Standard, StandardChat(chat => chat.Kind == ChatKind.Bot)),
        }.Concat(EdgeCases.All
            .Where(edge => !edge.IsPassedOver)
            .Select(edge => KeyValuePair.Create(edge.Name, (EdgeWorld, Edge, edge.Chat))))
        .ToDictionary();

    private static readonly IReadOnlyDictionary<string, Chat> Channels = new Dictionary<string, Chat>
    {
        [SignedChannel] = StandardChat(chat => chat.Name == WorldGenerator.SignedChannelName),
        [UnsignedChannel] = StandardChat(chat => chat.Name == WorldGenerator.UnsignedChannelName),
    };

    public static IReadOnlyList<string> DialogShapes { get; } = [.. Dialogs.Keys];

    public static IReadOnlyList<string> EdgeCaseShapes { get; } = [.. EdgeCases.All.Where(edge => !edge.IsPassedOver).Select(edge => edge.Name)];

    public static IReadOnlyList<string> ChannelShapes { get; } = [.. Channels.Keys];

    public static ConversationKinds KindOf(string shape) => (Dialogs.TryGetValue(shape, out var dialog) ? dialog.Chat : Channels[shape]).Kind switch
    {
        ChatKind.Bot => ConversationKinds.Bots,
        ChatKind.Group or ChatKind.Community => ConversationKinds.Groups,
        ChatKind.Channel => ConversationKinds.Channels,
        _ => ConversationKinds.Private,
    };

    public static async Task<MatrixConversation> DialogAsync(string shape)
    {
        var (_, export, chat) = Dialogs[shape];
        return Find(shape, await export.Value, chat);
    }

    public static async Task<MatrixConversation> ChannelAsync(string shape) => Find(shape, await Standard.Value, Channels[shape]);

    /// <summary>Every chat with people of the standard world in the scope, private chats with the bot and oneself among
    /// them.</summary>
    public static async Task<IReadOnlyList<MatrixConversation>> ScopeAsync(DialogKind scope)
    {
        var export = await Standard.Value;
        return
        [
            .. StandardWorld.Chats
                .Where(chat => scope == DialogKind.Group ? chat.Kind == ChatKind.Group : chat.Kind is ChatKind.Private or ChatKind.Bot or ChatKind.Self)
                .Select(chat => Find(chat.Name, export, chat)),
        ];
    }

    private static MatrixConversation Find(string shape, ImportedExport export, Chat chat)
    {
        var id = chat.Id.ToString(CultureInfo.InvariantCulture);
        var kind = chat.Kind switch
        {
            ChatKind.Group or ChatKind.Community => ConversationKind.Group,
            ChatKind.Channel => ConversationKind.Channel,
            _ => ConversationKind.Private,
        };
        var imported = export.Conversations.SingleOrDefault(conversation =>
                           conversation.Conversation.Kind == kind && conversation.Conversation.Id == id)
                       ?? throw new InvalidOperationException(
                           $"The import holds no {kind} {id} for {shape}: {string.Join(", ", export.Conversations.Select(c => $"{c.Conversation.Kind} {c.Conversation.Id}"))}.");
        return new MatrixConversation(shape, export, imported);
    }

    private static Chat StandardChat(Func<Chat, bool> isIt) => StandardWorld.Chats.Single(isIt);
}
