using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Instagram;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.MetaJson;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Instagram;

/// <summary>The people of an Instagram export's tests, its account section and the pieces of its messages; every name
/// and id is made up.</summary>
internal static class InstagramJson
{
    public const string OwnerUsername = "ostap.test";
    public const string Partner = "Pat Partner";
    public const string PartnerFolder = "patpartner_" + PartnerChatId;
    public const string Reel = "https://www.instagram.com/reel/AbC123/";
    public const string OwnUkrainianLine = "Ви надіслали вкладення.";
    public const string PartnersUkrainianLine = "Pat Partner надсилає вкладення.";

    public static string PersonalInformation(string name = Owner, string username = OwnerUsername) => $$"""
        {
          "profile_user": [ {
            "media_map_data": {},
            "string_map_data": {
              "Email": { "href": "", "value": "someone@example.invalid", "timestamp": 0 },
              "Name": { "href": "", "value": {{Quote(name)}}, "timestamp": 0 },
              "Username": { "href": "", "value": {{Quote(username)}}, "timestamp": 0 }
            }
          } ]
        }
        """;

    public static string Share(string? link, string extra = "") =>
        $$"""
        "share": { {{(link is null ? string.Empty : $"\"link\": {Quote(link)}, ")}}"share_text": {{Quote("Someone else's caption")}}, "original_content_owner": "poster.name"{{(extra.Length == 0 ? string.Empty : ", " + extra)}} }
        """;

    public static string Reaction(string emoji, string actor) => $$"""{ "reaction": {{Quote(emoji)}}, "actor": {{Quote(actor)}} }""";

    public static long At(int second) => FirstTimestampMs + (second * 1000L);

    /// <summary>The messages of the archive's one chat, oldest first.</summary>
    public static async Task<(List<DtoMessage> Messages, ExportSummary Summary)> ReadChatAsync(params string[] oldestFirst)
    {
        var sink = new RecordingCorpusSink();
        var archive = new InstagramArchive().Chat(PartnerFolder, Private(Partner, [.. oldestFirst.Reverse()]));
        var summary = await archive.ReadAsync(sink);
        return (sink.Started.Single().Messages, summary);
    }

    public static async Task<(List<DtoMessage> Messages, ExportSummary Summary)> ReadGroupAsync(params string[] oldestFirst)
    {
        var sink = new RecordingCorpusSink();
        var archive = new InstagramArchive().Chat(GroupFolder, Group("Team", [Owner, Partner, "Mira Member"], [.. oldestFirst.Reverse()]));
        var summary = await archive.ReadAsync(sink);
        return (sink.Started.Single().Messages, summary);
    }
}

internal sealed class InstagramArchive() : MetaArchive<InstagramArchive>(MessagesRoot)
{
    public const string MessagesRoot = "your_instagram_activity/messages";
    public const string PersonalInformationPath = "personal_information/personal_information/personal_information.json";

    /// <param name="username">Empty for a profile that does not tell it.</param>
    public InstagramArchive Owner(string name = MetaJson.Owner, string username = InstagramJson.OwnerUsername) =>
        Entry(PersonalInformationPath, InstagramJson.PersonalInformation(name, username));

    public Task<ExportSummary> ReadAsync(RecordingCorpusSink sink, IProgress<ExportReadProgress>? progress = null) =>
        InstagramArchiveReader.ReadAsync(ZipArchives.Upload(Build()), sink, progress, TestContext.Current.CancellationToken);
}
