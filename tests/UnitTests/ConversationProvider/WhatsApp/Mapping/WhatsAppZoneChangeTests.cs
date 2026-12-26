using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.WhatsAppFiles;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.Mapping;

public class WhatsAppZoneChangeTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public static TheoryData<string, byte[]> Chats => new()
    {
        { "a phone's chat", Archive((AndroidTextName, Utf8(Lines(
            "19.11.26, 15:21 - Alex: hi",
            "19.11.26, 15:21 - Ostap: hello",
            "19.11.26, 23:40 - Alex: late night")))) },
        { "a message that came late", Archive((AndroidTextName, Utf8(Lines(
            "19.11.26, 15:21 - Alex: hi",
            "19.11.26, 15:20 - Ostap: sent before, came after",
            "19.11.26, 15:22 - Alex: and on")))) },
        { "an hour the clock went through twice", Archive((AndroidTextName, Utf8(Lines(
            "25.10.26, 03:30 - Alex: first time round",
            "25.10.26, 03:45 - Ostap: still the first",
            "25.10.26, 03:10 - Alex: the second time round",
            "25.10.26, 04:05 - Ostap: after it")))) },
        { "Web's replies and album", WebArchive(Lines(
            "[11/19/26, 3:21:47 PM] Alex: look at this",
            "[11/19/26, 3:21:49 PM] Daria: <2 photos (album)>",
            "[11/19/26, 3:21:49 PM] Daria: <image omitted>",
            "[11/19/26, 3:21:49 PM] Daria: <image omitted>",
            "[11/19/26, 3:22:10 PM] You: nice"), "# WhatsApp Chat Export: Hike\n\n" + string.Join("\n\n",
            "[15:21] **Alex:** look at this",
            "[15:21] **Daria:** [Photos (album)]",
            "[15:21] **Daria:** [Image]",
            "[15:21] **Daria:** [Image]",
            "[15:22] **You:**\n> _Alex: look at this_\nnice") + "\n") },
    };

    [Theory]
    [MemberData(nameof(Chats))]
    public async Task Apply_MessagesReadInOneZone_AreWhatReadingTheFileInTheOtherMakes(string chat, byte[] file)
    {
        // Arrange
        foreach (var (readIn, zone) in new[] { (TestTimeZones.Kyiv, TimeZoneInfo.Utc), (TimeZoneInfo.Utc, TestTimeZones.Kyiv) })
        {
            var read = await ReadAsync(file, readIn);
            var expected = await ReadAsync(file, zone);

            // Act
            WhatsAppZoneChange.Apply(read, readIn, zone);

            // Assert
            read.Should().BeEquivalentTo(
                expected, options => options.ComparingByMembers<DtoMessage>().WithStrictOrdering(), $"{chat} read in {readIn.Id}, then in {zone.Id}");
        }
    }

    [Fact]
    public async Task Apply_TheTimesOfTheFile_ComeBackAsTheDeviceShowedThem()
    {
        // Arrange
        var read = await ReadAsync(Archive((AndroidTextName, Utf8(Lines("19.11.26, 15:21 - Alex: hi", "19.11.26, 15:22 - Ostap: hello")))), TestTimeZones.Kyiv);

        // Act
        WhatsAppZoneChange.Apply(read, TestTimeZones.Kyiv, TimeZoneInfo.Utc);

        // Assert
        read.Select(message => message.Date).Should().Equal(
            new DateTime(2026, 11, 19, 15, 21, 0, DateTimeKind.Utc), new DateTime(2026, 11, 19, 15, 22, 0, DateTimeKind.Utc));
    }

    [Fact]
    public async Task Apply_ARepliesAndAnAlbumsLinks_FollowTheIdsOfTheirMessages()
    {
        // Arrange
        var read = await ReadAsync(Chats.Single(row => row.Data.Item1 == "Web's replies and album").Data.Item2, TestTimeZones.Kyiv);

        // Act
        WhatsAppZoneChange.Apply(read, TestTimeZones.Kyiv, TimeZoneInfo.Utc);

        // Assert
        read.Single(message => message.Text == "nice").ReplyToMessageId.Should().Be(read.Single(message => message.Text == "look at this").MessageId);
        var photos = read.Where(message => message.Media.Type == DtoMediaType.Photo).ToList();
        photos.Should().HaveCount(2).And.OnlyContain(photo => photo.GroupedId == photos[0].MessageId);
    }

    private static async Task<List<DtoMessage>> ReadAsync(byte[] file, TimeZoneInfo zone)
    {
        var sink = new RecordingCorpusSink();
        await WhatsAppExportReader.ReadAsync(
            ZipArchives.Upload(file), new ExportFile("Hike.zip", zone, KnownOwner: WhatsAppAccount.WebOwner), sink, cancellationToken: Cancellation);
        return sink.Started.Single().Messages;
    }
}
