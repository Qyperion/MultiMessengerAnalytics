using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Signal;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Signal;

/// <summary>A <c>main.jsonl</c> written line by line in the shape Signal's exporter writes it: 64-bit numbers as
/// strings, bytes in base64, defaults left out. Every name, text and id is made up.</summary>
internal sealed class SignalExport
{
    public const string OwnerFirstName = "Ostap";
    public const string OwnerLastName = "Testovyi";
    public const string Owner = $"{OwnerFirstName} {OwnerLastName}";

    public const ulong SelfRecipient = 1;
    public const ulong AlexRecipient = 10;
    public const ulong DariaRecipient = 11;
    public const ulong GroupRecipient = 80;

    public const ulong AlexChat = 1;
    public const ulong DariaChat = 2;
    public const ulong GroupChat = 3;

    public const long FirstSentMs = 1_700_000_000_000;

    public const long ExportedMs = 1_715_636_551_000;

    public static readonly string Header = $$"""{"version":"1","backupTimeMs":"{{Number(ExportedMs)}}","currentAppVersion":"Desktop 8.39.0"}""";

    public static readonly string OwnerAci = AciOf(1);
    public static readonly string AlexAci = AciOf(10);
    public static readonly string DariaAci = AciOf(11);

    public static readonly string OwnerId = ExportIds.Of(Owner);
    public static readonly string AlexId = IdOfAci(AlexAci);
    public static readonly string DariaId = IdOfAci(DariaAci);

    private readonly List<string> _lines = [];

    public SignalExport()
        : this(Header)
    {
    }

    /// <param name="header">The first line; null for none.</param>
    public SignalExport(string? header)
    {
        if (header is not null)
            _lines.Add(header);
    }

    /// <summary>The account, the recipient of the chat with oneself, Alex and Daria with a chat each, and a group of
    /// the three of them.</summary>
    public static SignalExport WithChats() => new SignalExport()
        .Account()
        .Self()
        .Contact(AlexRecipient, AlexAci, "Alex", "Brook")
        .Contact(DariaRecipient, DariaAci, "Daria", "Stone")
        .Group(GroupRecipient, "Team", (OwnerAci, "ADMINISTRATOR"), (AlexAci, "DEFAULT"), (DariaAci, "DEFAULT"))
        .Chat(AlexChat, AlexRecipient)
        .Chat(DariaChat, DariaRecipient)
        .Chat(GroupChat, GroupRecipient);

    // One example of each kind the file holds, and of what tempts a reader to make up the kinds it does not hold: two
    // photos sent together.
    public static SignalExport EveryKindOfMessage() => new SignalExport()
        .Account()
        .Self()
        .Contact(AlexRecipient, AlexAci, "Alex", "Brook", more: """ "e164":"380500000001","username":"alex.10" """)
        .Contact(DariaRecipient, DariaAci, "Daria", "Stone")
        .Group(GroupRecipient, "Team", (OwnerAci, "ADMINISTRATOR"), (AlexAci, "DEFAULT"), (DariaAci, "DEFAULT"))
        .Chat(AlexChat, AlexRecipient)
        .Chat(DariaChat, DariaRecipient)
        .Chat(GroupChat, GroupRecipient)
        .Text(AlexChat, AlexRecipient, FirstSentMs, "hello")
        .Item(AlexChat, SelfRecipient, FirstSentMs + 1000, "standardMessage", new JsonObject
        {
            ["quote"] = new JsonObject { ["authorId"] = Number(AlexRecipient), ["targetSentTimestamp"] = Number(FirstSentMs), ["type"] = "NORMAL" },
            ["text"] = Body("hi"),
            ["reactions"] = new JsonArray(Reaction("👍", AlexRecipient, FirstSentMs + 1500)),
        })
        .Text(AlexChat, AlexRecipient, FirstSentMs + 2000, "fixed", new JsonObject
        {
            ["revisions"] = new JsonArray(Revision(AlexChat, AlexRecipient, FirstSentMs + 1500, "fixd")),
        })
        .Item(AlexChat, SelfRecipient, FirstSentMs + 3000, "standardMessage", new JsonObject
        {
            ["attachments"] = new JsonArray(Attachment("image/jpeg", 2048), Attachment("image/jpeg", 4096)),
        })
        .Item(AlexChat, SelfRecipient, FirstSentMs + 3500, "stickerMessage", Json("""{"sticker":{"packId":"EYOjAUAllDC7xOT1QXuiTA==","stickerId":3,"emoji":"🙂"}}"""))
        .Item(AlexChat, SelfRecipient, FirstSentMs + 3600, "standardMessage", new JsonObject
        {
            ["text"] = Body("at noon", Json("""{"start":3,"length":4,"style":"BOLD"}""")),
        })
        .Update(AlexChat, FirstSentMs + 4000, Call("VIDEO_CALL", "NOT_ACCEPTED"))
        .Text(DariaChat, DariaRecipient, FirstSentMs + 5000, "hey")
        .Item(GroupChat, AlexRecipient, FirstSentMs + 6000, "standardMessage", new JsonObject
        {
            ["text"] = Body("￼ look", Json($$"""{"length":1,"mentionAci":"{{DariaAci}}"}""")),
        })
        .Update(GroupChat, FirstSentMs + 7000, Json($$$"""{"groupChange":{"updates":[{"groupMemberLeftUpdate":{"aci":"{{{DariaAci}}}"}}]}}"""));

    private static JsonObject Attachment(string contentType, long size) => new()
    {
        ["pointer"] = new JsonObject { ["contentType"] = contentType, ["locatorInfo"] = new JsonObject { ["size"] = size } },
    };

    private static JsonObject Call(string type, string state) => new()
    {
        ["individualCall"] = new JsonObject { ["type"] = type, ["direction"] = "INCOMING", ["state"] = state },
    };

    /// <summary>Sixteen bytes of the seed, in base64.</summary>
    public static string AciOf(byte seed) => Convert.ToBase64String(Enumerable.Repeat(seed, 16).ToArray());

    public static string IdOfAci(string aci) => ExportIds.Of(Convert.FromBase64String(aci));

    public static string IdAt(long sentMs, int sameMillisecond = 0) => ((sentMs * 1000) + sameMillisecond).ToString(CultureInfo.InvariantCulture);

    /// <summary>A 64-bit number as the exporter writes it.</summary>
    public static string Number(ulong value) => value.ToString(CultureInfo.InvariantCulture);

    public static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);

    public static JsonObject Json(string json) => JsonNode.Parse(json)!.AsObject();

    public static JsonObject Body(string body, params JsonObject[] ranges)
    {
        var text = new JsonObject { ["body"] = body };
        if (ranges.Length > 0)
            text["bodyRanges"] = new JsonArray([.. ranges]);

        return text;
    }

    public static JsonObject StandardText(string body) => new() { ["text"] = Body(body) };

    /// <summary>An earlier version of an edited message, as the item lists it.</summary>
    public static JsonObject Revision(ulong chatId, ulong authorId, long sentMs, string body) => new()
    {
        ["chatId"] = Number(chatId),
        ["authorId"] = Number(authorId),
        ["dateSent"] = Number(sentMs),
        [authorId == SelfRecipient ? "outgoing" : "incoming"] = new JsonObject(),
        ["standardMessage"] = StandardText(body),
    };

    public static JsonObject Reaction(string emoji, ulong authorId, long sentMs) =>
        new() { ["emoji"] = emoji, ["authorId"] = Number(authorId), ["sentTimestamp"] = Number(sentMs), ["sortOrder"] = "1" };

    public SignalExport Line(string json)
    {
        _lines.Add(json);
        return this;
    }

    public SignalExport Record(string kind, JsonNode body) => Line(new JsonObject { [kind] = body }.ToJsonString());

    public SignalExport Account(string given = OwnerFirstName, string family = OwnerLastName) => Record("account", new JsonObject
    {
        ["username"] = "ostap.01",
        ["givenName"] = given,
        ["familyName"] = family,
        ["accountSettings"] = new JsonObject { ["readReceipts"] = true },
    });

    public SignalExport Self() =>
        Record("recipient", new JsonObject { ["id"] = Number(SelfRecipient), ["self"] = new JsonObject { ["avatarColor"] = "A100" } });

    /// <param name="more">More fields of the contact, such as <c>"e164":"380500000000"</c>.</param>
    public SignalExport Contact(ulong recipientId, string? aci, string given, string family = "", string more = "")
    {
        var contact = more.Length > 0 ? Json($"{{{more}}}") : new JsonObject();
        if (aci is not null)
            contact["aci"] = aci;

        if (given.Length > 0)
            contact["profileGivenName"] = given;

        if (family.Length > 0)
            contact["profileFamilyName"] = family;

        contact["registered"] = new JsonObject();
        return Record("recipient", new JsonObject { ["id"] = Number(recipientId), ["contact"] = contact });
    }

    public SignalExport Group(ulong recipientId, string title, params (string Aci, string Role)[] members) => Record("recipient", new JsonObject
    {
        ["id"] = Number(recipientId),
        ["group"] = new JsonObject
        {
            ["whitelisted"] = true,
            ["snapshot"] = new JsonObject
            {
                ["title"] = new JsonObject { ["title"] = title },
                ["version"] = 3,
                ["members"] = new JsonArray([.. members.Select(member => (JsonNode)new JsonObject { ["userId"] = member.Aci, ["role"] = member.Role })]),
            },
        },
    });

    public SignalExport Chat(ulong chatId, ulong recipientId) =>
        Record("chat", new JsonObject { ["id"] = Number(chatId), ["recipientId"] = Number(recipientId), ["expireTimerVersion"] = 1 });

    /// <param name="kind">What the item holds, such as <c>stickerMessage</c>.</param>
    /// <param name="more">More fields of the item, such as <c>revisions</c>.</param>
    public SignalExport Item(ulong chatId, ulong authorId, long sentMs, string kind, JsonNode content, JsonObject? more = null)
    {
        var item = new JsonObject
        {
            ["chatId"] = Number(chatId),
            ["authorId"] = Number(authorId),
            ["dateSent"] = Number(sentMs),
        };
        item[authorId == SelfRecipient ? "outgoing" : "incoming"] = new JsonObject { ["dateReceived"] = Number(sentMs + 40) };
        if (more is not null)
        {
            foreach (var (key, value) in more)
                item[key] = value?.DeepClone();
        }

        item[kind] = content;
        return Record("chatItem", item);
    }

    public SignalExport Text(ulong chatId, ulong authorId, long sentMs, string body, JsonObject? more = null) =>
        Item(chatId, authorId, sentMs, "standardMessage", StandardText(body), more);

    /// <param name="update">The one key of the update and its value, such as <c>{"simpleUpdate":{…}}</c>.</param>
    public SignalExport Update(ulong chatId, long sentMs, JsonObject update) => Record("chatItem", new JsonObject
    {
        ["chatId"] = Number(chatId),
        ["authorId"] = Number(SelfRecipient),
        ["dateSent"] = Number(sentMs),
        ["directionless"] = new JsonObject(),
        ["updateMessage"] = update,
    });

    /// <param name="lastLineEnds">False to leave the last line without its line end.</param>
    public byte[] Build(bool lastLineEnds = true) =>
        Encoding.UTF8.GetBytes(string.Join("\n", _lines) + (lastLineEnds && _lines.Count > 0 ? "\n" : string.Empty));

    public Task<ExportSummary> ReadAsync(RecordingCorpusSink sink, IProgress<ExportReadProgress>? progress = null, bool lastLineEnds = true) =>
        SignalExportReader.ReadAsync(new MemoryStream(Build(lastLineEnds)), sink, progress, TestContext.Current.CancellationToken);

    public async Task<SignalFormatException> RejectionAsync(bool lastLineEnds = true)
    {
        var sink = new RecordingCorpusSink();
        var reading = () => ReadAsync(sink, lastLineEnds: lastLineEnds);
        return (await reading.Should().ThrowAsync<SignalFormatException>()).Which;
    }
}
