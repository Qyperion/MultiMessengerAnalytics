using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Models;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Synthetic;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Synthetic;

/// <summary>Sessions of the made-up messenger signed in as a user signs in, and their histories read as loading reads
/// them.</summary>
internal static class SyntheticSessions
{
    public static async Task<SyntheticDataProvider> SignedInAsync(
        SyntheticScenario scenario, RecordingConversationProviderCache? cache = null, RecordingApiCallRecorder? recorder = null)
    {
        var provider = await SyntheticDataProvider.OpenAsync("session-of-a-test", cache ?? new(), recorder ?? new());
        if (await provider.GetNextAuthProvider(new PhoneAuthProvider(scenario.Phone), TestContext.Current.CancellationToken) is not PhoneCodeAuthProvider codeStep)
            throw new InvalidOperationException("The made-up messenger did not ask for the code.");

        codeStep.Code = SyntheticScenarios.Code;
        if (await provider.GetNextAuthProvider(codeStep, TestContext.Current.CancellationToken) is PasswordAuthProvider passwordStep)
        {
            passwordStep.Password = SyntheticScenarios.Password;
            await provider.GetNextAuthProvider(passwordStep, TestContext.Current.CancellationToken);
        }

        return provider;
    }

    /// <summary>Every conversation of the list, as the app addresses it.</summary>
    public static async Task<IReadOnlyList<ConversationDescriptor>> ConversationsAsync(IDataProvider provider)
    {
        var list = await provider.GetUserConversations(TestContext.Current.CancellationToken);
        return
        [
            .. list.Dialogs.Select(ConversationDescriptor.FromDialog),
            .. list.Chats.Select(ConversationDescriptor.FromChat),
            .. list.Channels.Select(ConversationDescriptor.FromChannel),
        ];
    }

    /// <summary>Every page from the newest down, until one comes back shorter than a full page.</summary>
    public static async Task<IReadOnlyList<DtoMessage>> HistoryAsync(IDataProvider provider, DtoInputPeer peer, string? minMessageId = null)
    {
        var newest = await provider.GetLastMessageContainer(peer, TestContext.Current.CancellationToken);
        var lastMessageId = newest.Messages.FirstOrDefault()?.MessageId;
        List<DtoMessage> messages = [];
        for (var offset = 0; ; offset += ProviderLimits.MessagePageSize)
        {
            var page = await provider.GetRequestedMessages(
                new MessageDownloadParameters { InputPeer = peer, LastMessageId = lastMessageId, Offset = offset, MinMessageId = minMessageId },
                TestContext.Current.CancellationToken);
            messages.AddRange(page);
            if (page.Count < ProviderLimits.MessagePageSize)
                return messages;
        }
    }
}
