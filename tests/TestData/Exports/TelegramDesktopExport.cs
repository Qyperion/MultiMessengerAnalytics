using MultiMessengerAnalytics.TestData.Scenario;

using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace MultiMessengerAnalytics.TestData.Exports;

/// <summary>Writes a world as the <c>result.json</c> of Telegram Desktop's "Export Telegram data", in JSON: what the
/// export holds of each feature and nothing the export leaves out (who a sticker pack is, an album, a video call, the
/// time a forward was first sent, the counters of a post, the member list of a group). The same world gives the same
/// bytes.</summary>
public static class TelegramDesktopExport
{
    public const string FileName = "result.json";

    public static byte[] Write(World world)
    {
        using var buffer = new MemoryStream();
        Write(world, buffer);
        return buffer.ToArray();
    }

    public static void Write(World world, Stream stream)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(stream);

        using var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        json.WriteStartObject();
        json.WriteString("about", "Here is the data you requested.");
        WriteOwner(json, world.Owner);
        WriteSection(json, "chats", "This page lists all chats from this export.", world, world.Chats.Where(chat => !chat.OwnerHasLeft));
        WriteSection(json, "left_chats", "This page lists all chats you have left.", world, world.Chats.Where(chat => chat.OwnerHasLeft));
        json.WriteEndObject();
    }

    private static void WriteOwner(Utf8JsonWriter json, Person owner)
    {
        json.WriteStartObject("personal_information");
        json.WriteNumber("user_id", owner.Id);
        json.WriteString("first_name", owner.FirstName);
        json.WriteString("last_name", owner.LastName);
        json.WriteString("phone_number", owner.Phone ?? string.Empty);
        json.WriteString("username", owner.Username is { } username ? "@" + username : string.Empty);
        json.WriteString("bio", string.Empty);
        json.WriteEndObject();
    }

    private static void WriteSection(Utf8JsonWriter json, string name, string about, World world, IEnumerable<Chat> chats)
    {
        json.WriteStartObject(name);
        json.WriteString("about", about);
        json.WriteStartArray("list");
        foreach (var chat in chats)
            WriteChat(json, world.Owner, chat);
        json.WriteEndArray();
        json.WriteEndObject();
    }

    private static void WriteChat(Utf8JsonWriter json, Person owner, Chat chat)
    {
        json.WriteStartObject();
        if (chat.Kind != ChatKind.Self)
            json.WriteString("name", chat.Kind is ChatKind.Private or ChatKind.Bot && !chat.Partner(owner).HasName ? null : chat.Name);
        json.WriteString("type", TypeOf(chat.Kind));
        json.WriteNumber("id", chat.Id);
        json.WriteStartArray("messages");
        var ids = new Dictionary<Message, long>(ReferenceEqualityComparer.Instance);
        for (var index = 0; index < chat.History.Count; index++)
        {
            var id = index + 1L;
            var entry = chat.History[index];
            if (entry is Message message)
                ids[message] = id;
            WriteEntry(json, new TelegramEntry(chat, id, entry, ids));
        }

        json.WriteEndArray();
        json.WriteEndObject();
    }

    private static void WriteEntry(Utf8JsonWriter json, TelegramEntry entry)
    {
        json.WriteStartObject();
        json.WriteNumber("id", entry.Id);
        json.WriteString("type", entry.Entry is Message ? "message" : "service");
        WriteTime(json, "date", entry.Entry.AtUtc);
        switch (entry.Entry)
        {
            case Message message:
                TelegramMessageWriter.Write(json, entry, message);
                break;
            case Call call:
                TelegramServiceWriter.WriteCall(json, call);
                break;
            case GroupEvent change:
                TelegramServiceWriter.WriteGroupEvent(json, change);
                break;
            case Pin pin:
                TelegramServiceWriter.WritePin(json, pin, entry.IdOf(pin.Pinned));
                break;
            case ChatEvent happened:
                TelegramServiceWriter.WriteChatEvent(json, happened);
                break;
        }

        json.WriteEndObject();
    }

    /// <summary>The export writes the exporting computer's wall time beside the moment; readers take the moment, and
    /// compare the wall times only among themselves, so they are written in UTC.</summary>
    internal static void WriteTime(Utf8JsonWriter json, string name, DateTime utc)
    {
        json.WriteString(name, utc.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture));
        json.WriteString(name + "_unixtime", new DateTimeOffset(utc).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture));
    }

    internal static string UserPeer(Person person) => "user" + person.Id.ToString(CultureInfo.InvariantCulture);

    internal static string ChannelPeer(Chat chat) => "channel" + chat.Id.ToString(CultureInfo.InvariantCulture);

    /// <summary>A deleted account is nameless in the export.</summary>
    internal static void WritePerson(Utf8JsonWriter json, string name, Person person)
    {
        json.WriteString(name, person.HasName ? person.FullName : null);
        json.WriteString(name + "_id", UserPeer(person));
    }

    private static string TypeOf(ChatKind kind) => kind switch
    {
        ChatKind.Private => "personal_chat",
        ChatKind.Bot => "bot_chat",
        ChatKind.Self => "saved_messages",
        ChatKind.Group => "private_group",
        ChatKind.Channel => "public_channel",
        ChatKind.Community => "public_supergroup",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No chat type of the export is known for this kind."),
    };
}

/// <summary>A line being written, with the ids of the messages written before it in its chat.</summary>
internal sealed record TelegramEntry(Chat Chat, long Id, Entry Entry, IReadOnlyDictionary<Message, long> Ids)
{
    public long IdOf(Message message) =>
        Ids.TryGetValue(message, out var id) ? id : throw new InvalidOperationException("A message answers or pins one that does not come before it.");
}
