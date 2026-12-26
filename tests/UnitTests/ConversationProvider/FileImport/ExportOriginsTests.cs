using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Instagram;
using MultiMessengerAnalytics.ConversationProvider.Messenger;
using MultiMessengerAnalytics.ConversationProvider.Signal;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport;

using System.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.FileImport;

public class ExportOriginsTests
{
    public static TheoryData<string, string> RootEntries => new()
    {
        { "your_instagram_activity/messages/inbox/alex_1/message_1.json", InstagramConversationProviderInfo.MessengerDisplayName },
        { "your_facebook_activity/messages/inbox/alex_1/message_1.json", MessengerConversationProviderInfo.MessengerDisplayName },
        { "your_activity_across_facebook/messages/inbox/alex_1/message_1.json", MessengerConversationProviderInfo.MessengerDisplayName },
        { "result.json", TelegramExportConversationProviderInfo.MessengerDisplayName },
        { "main.jsonl", SignalConversationProviderInfo.MessengerDisplayName },
    };

    [Theory]
    [MemberData(nameof(RootEntries))]
    public void MessengerOfEntry_AnEntryAtTheRootOfAnotherExport_NamesItsMessengerAsItsProviderDoes(string entryName, string messenger)
    {
        ExportOrigins.MessengerOfEntry(entryName).Should().Be(messenger);
    }

    [Theory]
    [InlineData("chat.txt")]
    [InlineData("messages/inbox/alex_1/message_1.json")]
    [InlineData("export/result.json")]
    [InlineData("your_instagram_activity")]
    public void MessengerOfEntry_AnEntryNoOtherExportIsToldBy_IsNone(string entryName)
    {
        ExportOrigins.MessengerOfEntry(entryName).Should().BeNull();
    }

    [Theory]
    [InlineData("\uFEFF{\"version\":\"1\",\"backupTimeMs\":\"1715636551000\"}\n", "Signal")]
    [InlineData("{\n \"name\": \"Alex\",\n \"type\": \"personal_chat\",\n \"messages\": []\n}\n", "Telegram")]
    [InlineData("  {\"chats\": {}}", "Telegram")]
    [InlineData("{\"profile\": {}}", null)]
    [InlineData("19.11.26, 20:21 - Alex: {\"messages\"}", null)]
    public void MessengerOfText_TellsTheJsonOfAnotherExport(string text, string? messenger)
    {
        ExportOrigins.MessengerOfText(Encoding.UTF8.GetBytes(text)).Should().Be(messenger);
    }

    [Theory]
    [InlineData("your_facebook_activity", true)]
    [InlineData("your_activity_across_facebook", true)]
    [InlineData("your_instagram_activity", false)]
    [InlineData("messages", false)]
    [InlineData(null, false)]
    public void IsFacebookActivity_TellsTheRootOfAFacebookExportByEitherNameItHad(string? folder, bool isFacebook)
    {
        ExportOrigins.IsFacebookActivity(folder).Should().Be(isFacebook);
    }

    [Theory]
    [InlineData("your_instagram_activity", true)]
    [InlineData("your_facebook_activity", false)]
    [InlineData(null, false)]
    public void IsInstagramActivity_TellsTheRootOfAnInstagramExport(string? folder, bool isInstagram)
    {
        ExportOrigins.IsInstagramActivity(folder).Should().Be(isInstagram);
    }

    [Theory]
    [InlineData("your_facebook_activity/messages/inbox/a_1/message_1.json", "your_facebook_activity")]
    [InlineData("result.json", null)]
    [InlineData("/result.json", null)]
    public void TopFolderOf_IsTheFolderAtTheArchivesRoot(string entryName, string? folder)
    {
        ExportOrigins.TopFolderOf(entryName).Should().Be(folder);
    }
}
