using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.TestData.Exports;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.TestSupport;

/// <param name="Messages">Oldest first, as the app pages them out of the provider.</param>
/// <param name="Data">What the chat itself lists, where the provider's chats differ by source; null where it lists
/// nothing of its own.</param>
internal sealed record ImportedConversation(ConversationDescriptor Conversation, IReadOnlyList<DtoMessage> Messages, ProviderData? Data = null);

/// <summary>An export imported by its provider, with every chat read back the way the app reads it.</summary>
/// <param name="Summary">What the last file's import told.</param>
internal sealed record ImportedExport(FileImportDataProvider Provider, FileImportSummary Summary, IReadOnlyList<ImportedConversation> Conversations)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public IEnumerable<DtoMessage> Messages => Conversations.SelectMany(conversation => conversation.Messages);

    /// <summary>Imports the files one after another, as the parts of one export: each after the first is reviewed and
    /// applied, as the sign-in's summary adds a part.</summary>
    public static async Task<ImportedExport> OfAsync(FileImportDataProvider provider, params IEnumerable<ExportedFile> files)
    {
        await provider.LoadAsync(Cancellation);
        FileImportSummary? summary = null;
        foreach (var file in files)
        {
            var step = await provider.GetNextAuthProvider(FileOf(file), Cancellation);
            if (step is FileImportReviewAuthProvider review)
                step = await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation);

            summary = step.Should().BeOfType<FileImportedAuthProvider>().Which.Summary;
        }

        return await ReadBackAsync(provider, summary ?? throw new ArgumentException("No file to import.", nameof(files)));
    }

    /// <summary>Imports the files chosen together, as a provider that takes several files at once reads them.</summary>
    public static async Task<ImportedExport> OfChosenTogetherAsync(FileImportDataProvider provider, IEnumerable<ExportedFile> files)
    {
        await provider.LoadAsync(Cancellation);
        var chosen = new InMemoryChosenFiles([.. files.Select(file => (file.Name, file.Content))]);
        var step = await provider.GetNextAuthProvider(new FileImportAuthProvider { Files = chosen, TimeZone = TestTimeZones.Kyiv }, Cancellation);
        return await ReadBackAsync(provider, step.Should().BeOfType<FileImportedAuthProvider>().Which.Summary);
    }

    /// <summary>What the chat's page computes for a chat with people: its analysis under what the provider tells of it.</summary>
    public Task<DialogAnalysisResult> AnalyzeAsync(ImportedConversation imported) => AnalyzeAsync(
        imported, Provider.Profile.DataOf(imported.Data).ToDomain(), Provider.Profile.MediaTypes.ToDomain());

    /// <summary>The same under a source that tells <paramref name="knownData"/> and has <paramref name="mediaTypes"/>.</summary>
    public async Task<DialogAnalysisResult> AnalyzeAsync(ImportedConversation imported, SourceData knownData, MediaTypeSet mediaTypes)
    {
        var zones = ZoneTimeline.Utc;
        var appState = new ScopedAppState { User = await Provider.GetUserInfo(Cancellation) };
        var people = imported.Conversation.Kind == ConversationKind.Group
            ? new GroupPeople(await Provider.GetChatRoster(imported.Conversation.Id, Cancellation), [])
            : GroupPeople.None;

        return ConversationParticipants.Analyze(
            appState, imported.Conversation, people, [.. imported.Messages.Select(message => message.ToDomain(zones))],
            new StatisticsConfiguration().WithSource(knownData, mediaTypes), zones, Cancellation);
    }

    private static FileImportAuthProvider FileOf(ExportedFile file) => new()
    {
        Content = new MemoryStream(file.Content),
        FileName = file.Name,
        Length = file.Content.Length,
        TimeZone = TestTimeZones.Kyiv,
    };

    private static async Task<ImportedExport> ReadBackAsync(FileImportDataProvider provider, FileImportSummary summary)
    {
        var lists = await provider.GetUserConversations(Cancellation);
        IEnumerable<(ConversationDescriptor Conversation, ProviderData? Data)> conversations =
        [
            .. lists.Dialogs.Select(dialog => (ConversationDescriptor.FromDialog(dialog), dialog.Data)),
            .. lists.Chats.Select(chat => (ConversationDescriptor.FromChat(chat), chat.Data)),
            .. lists.Channels.Select(channel => (ConversationDescriptor.FromChannel(channel), (ProviderData?)null)),
        ];

        List<ImportedConversation> imported = [];
        foreach (var (conversation, data) in conversations)
            imported.Add(new ImportedConversation(conversation, await ReadAsync(provider, conversation), data));

        return new ImportedExport(provider, summary, imported);
    }

    private static async Task<List<DtoMessage>> ReadAsync(FileImportDataProvider provider, ConversationDescriptor conversation)
    {
        List<DtoMessage> messages = [];
        for (var offset = 0; ; offset += ProviderLimits.MessagePageSize)
        {
            var page = await provider.GetRequestedMessages(MessageDownloadParameters.Of(conversation, offset), Cancellation);
            messages.AddRange(page);
            if (page.Count < ProviderLimits.MessagePageSize)
                break;
        }

        return [.. messages.OrderBy(message => long.Parse(message.MessageId, CultureInfo.InvariantCulture))];
    }
}
