using MultiMessengerAnalytics.TestData.Scenario;

using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MultiMessengerAnalytics.TestData.Exports;

/// <summary>
/// Writes a world as the <c>main.jsonl</c> of Signal's "Export chat history": a header, the account, a recipient for the
/// account, each person and each group, a chat for each, then the items of every chat mixed together in the order they
/// were sent — 64-bit numbers as strings, account ids (ACI) as base64. Signal has no bots and no channels, marks no
/// forward, album, link, hashtag or inline bot, keeps no length of a call with one person and no counters of a post: those
/// the world loses. A mention stands in the text as one placeholder character with the person's ACI. The same world gives
/// the same bytes.
/// </summary>
public static class SignalHistoryExport
{
    public const string FileName = "main.jsonl";

    private const ulong SelfRecipient = 1;
    private const ulong FirstPersonRecipient = 10;
    private const ulong FirstGroupRecipient = 5000;

    private static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static ExportedFile Write(World world)
    {
        ArgumentNullException.ThrowIfNull(world);

        var file = new FileWriter(world);
        return new ExportedFile(FileName, ExportedFile.TextType, Encoding.UTF8.GetBytes(file.Write()));
    }

    /// <summary>Sixteen bytes made from the person's id, in base64.</summary>
    internal static string AciOf(Person person)
    {
        var bytes = new byte[16];
        BitConverter.TryWriteBytes(bytes.AsSpan(0, 8), person.Id);
        bytes.AsSpan(8).Fill(0x5A);
        return Convert.ToBase64String(bytes);
    }

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Number(ulong value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Milliseconds(DateTime utc) => Number(new DateTimeOffset(utc).ToUnixTimeMilliseconds());

    private sealed class FileWriter(World world)
    {
        private readonly StringBuilder _lines = new();
        private readonly Dictionary<long, ulong> _recipients = [];
        private readonly Dictionary<Chat, ulong> _groupRecipients = new(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<Chat, ulong> _chatIds = new(ReferenceEqualityComparer.Instance);

        private Person Owner => world.Owner;

        public string Write()
        {
            Line(new JsonObject { ["version"] = "1", ["backupTimeMs"] = Milliseconds(new DateTime(2025, 11, 28, 20, 30, 0, DateTimeKind.Utc)), ["currentAppVersion"] = "Desktop 8.39.0" });
            var account = new JsonObject { ["givenName"] = Owner.FirstName, ["familyName"] = Owner.LastName };
            if (Owner.Username is { } username)
                account["username"] = username;
            account["accountSettings"] = new JsonObject { ["readReceipts"] = true };
            Record("account", account);
            Record("recipient", new JsonObject { ["id"] = Number(SelfRecipient), ["self"] = new JsonObject { ["avatarColor"] = "A100" } });
            _recipients[Owner.Id] = SelfRecipient;

            List<Chat> chats = [.. world.Chats.Where(chat => chat.Kind is ChatKind.Private or ChatKind.Self or ChatKind.Group && !chat.OwnerHasLeft)];
            var next = FirstPersonRecipient;
            foreach (var person in world.People.Where(person => person.Id != Owner.Id && !person.IsBot))
            {
                _recipients[person.Id] = next;
                Record("recipient", new JsonObject { ["id"] = Number(next++), ["contact"] = ContactOf(person) });
            }

            var group = FirstGroupRecipient;
            foreach (var chat in chats.Where(chat => chat.Kind == ChatKind.Group))
            {
                _groupRecipients[chat] = group;
                Record("recipient", new JsonObject { ["id"] = Number(group++), ["group"] = GroupOf(chat) });
            }

            var chatNumber = 1UL;
            foreach (var chat in chats)
            {
                var recipient = chat.Kind switch
                {
                    ChatKind.Group => _groupRecipients[chat],
                    ChatKind.Self => SelfRecipient,
                    _ => _recipients[chat.Partner(Owner).Id],
                };
                _chatIds[chat] = chatNumber;
                Record("chat", new JsonObject { ["id"] = Number(chatNumber++), ["recipientId"] = Number(recipient), ["expireTimerVersion"] = 1 });
            }

            var items = chats
                .SelectMany(chat => chat.History.Select(entry => (Chat: chat, Entry: entry)))
                .OrderBy(item => item.Entry.AtUtc);
            foreach (var (chat, entry) in items)
            {
                if (ItemOf(chat, entry) is { } item)
                    Record("chatItem", item);
            }

            return _lines.ToString();
        }

        private static JsonObject ContactOf(Person person)
        {
            var contact = new JsonObject { ["aci"] = AciOf(person) };
            if (person.FirstName.Length > 0)
                contact["profileGivenName"] = person.FirstName;
            if (person.LastName.Length > 0)
                contact["profileFamilyName"] = person.LastName;
            if (person.Username is { } username)
                contact["username"] = username;
            if (person.Phone is { } phone)
                contact["e164"] = new string([.. phone.Where(char.IsAsciiDigit)]);

            contact["registered"] = new JsonObject();
            return contact;
        }

        // The members of now, with their roles; one never given a rank is a member.
        private JsonObject GroupOf(Chat chat)
        {
            IEnumerable<(Person Person, MemberRank Rank)> members = chat.Roster.Count > 0
                ? chat.Roster.Select(place => (place.Person, place.Rank))
                : chat.Members.Select(member => (member, MemberRank.Member));
            return new JsonObject
            {
                ["whitelisted"] = true,
                ["snapshot"] = new JsonObject
                {
                    ["title"] = new JsonObject { ["title"] = chat.Name },
                    ["version"] = 3,
                    ["members"] = new JsonArray([.. members.Select(member => (JsonNode)new JsonObject
                    {
                        ["userId"] = AciOf(member.Person),
                        ["role"] = member.Rank == MemberRank.Member ? "DEFAULT" : "ADMINISTRATOR",
                    })]),
                },
            };
        }

        private JsonObject? ItemOf(Chat chat, Entry entry) => entry switch
        {
            Message message => MessageItem(chat, message),
            Call call when call.Kind == CallKind.Group => Update(chat, call.AtUtc, new JsonObject
            {
                ["groupCall"] = new JsonObject
                {
                    ["state"] = "GENERIC",
                    ["startedCallRecipientId"] = Number(_recipients[call.Author.Id]),
                    ["startedCallTimestamp"] = Milliseconds(call.AtUtc),
                    ["endedCallTimestamp"] = Milliseconds(call.AtUtc + call.Length),
                },
            }),
            Call call => Update(chat, call.AtUtc, new JsonObject { ["individualCall"] = IndividualCallOf(call) }),
            GroupEvent change when chat.Kind == ChatKind.Group => Update(chat, change.AtUtc, new JsonObject
            {
                ["groupChange"] = new JsonObject { ["updates"] = new JsonArray([.. ChangesOf(change)]) },
            }),
            Pin pin when ContentOf(pin.Pinned) is not null => Update(chat, pin.AtUtc, new JsonObject
            {
                ["pinMessage"] = new JsonObject { ["targetSentTimestamp"] = Milliseconds(pin.Pinned.AtUtc), ["authorId"] = Number(_recipients[pin.Pinned.Author.Id]) },
            }),
            _ => null,
        };

        // Not accepted, a call that came in was declined and one that went out was not answered.
        private JsonObject IndividualCallOf(Call call)
        {
            var isOutgoing = call.Author.Id == Owner.Id;
            return new JsonObject
            {
                ["type"] = call.Kind == CallKind.Video ? "VIDEO_CALL" : "AUDIO_CALL",
                ["direction"] = isOutgoing ? "OUTGOING" : "INCOMING",
                ["state"] = call.Outcome switch
                {
                    CallOutcome.Missed when !isOutgoing => "MISSED",
                    CallOutcome.Missed or CallOutcome.Declined => "NOT_ACCEPTED",
                    _ => "ACCEPTED",
                },
            };
        }

        private static IEnumerable<JsonNode> ChangesOf(GroupEvent change)
        {
            var by = AciOf(change.Author);
            switch (change.Change)
            {
                case GroupChange.Created:
                    yield return new JsonObject { ["groupCreationUpdate"] = new JsonObject { ["updaterAci"] = by } };
                    foreach (var member in change.Members)
                        yield return Added(member, by);
                    break;
                case GroupChange.Added:
                    foreach (var member in change.Members)
                        yield return Added(member, by);
                    break;
                case GroupChange.JoinedByLink:
                    yield return new JsonObject { ["groupMemberJoinedByLinkUpdate"] = new JsonObject { ["newMemberAci"] = by } };
                    break;
                case GroupChange.Left:
                    yield return new JsonObject { ["groupMemberLeftUpdate"] = new JsonObject { ["aci"] = by } };
                    break;
                case GroupChange.Removed:
                    foreach (var member in change.Members)
                        yield return new JsonObject { ["groupMemberRemovedUpdate"] = new JsonObject { ["removedAci"] = AciOf(member), ["removerAci"] = by } };
                    break;
                case GroupChange.Renamed:
                    yield return new JsonObject { ["groupNameUpdate"] = new JsonObject { ["newGroupName"] = change.Title, ["updaterAci"] = by } };
                    break;
            }
        }

        private static JsonObject Added(Person member, string by) =>
            new() { ["groupMemberAddedUpdate"] = new JsonObject { ["newMemberAci"] = AciOf(member), ["updaterAci"] = by } };

        // A service line names the account as its author and goes neither in nor out.
        private JsonObject Update(Chat chat, DateTime at, JsonObject update) => new()
        {
            ["chatId"] = Number(_chatIds[chat]),
            ["authorId"] = Number(SelfRecipient),
            ["dateSent"] = Milliseconds(at),
            ["directionless"] = new JsonObject(),
            ["updateMessage"] = update,
        };

        private JsonObject? MessageItem(Chat chat, Message message)
        {
            if (ContentOf(message) is not var (kind, content))
                return null;

            var item = new JsonObject
            {
                ["chatId"] = Number(_chatIds[chat]),
                ["authorId"] = Number(_recipients[message.Author.Id]),
                ["dateSent"] = Milliseconds(message.EditedAtUtc ?? message.AtUtc),
            };
            item[message.Author.Id == Owner.Id ? "outgoing" : "incoming"] = new JsonObject { ["dateReceived"] = Milliseconds(message.AtUtc.AddMilliseconds(40)) };

            // An edited message is its last version, the earlier one listed with the time it was first sent.
            if (message.EditedAtUtc is not null && kind == "standardMessage")
            {
                var earlier = new JsonObject
                {
                    ["chatId"] = Number(_chatIds[chat]),
                    ["authorId"] = Number(_recipients[message.Author.Id]),
                    ["dateSent"] = Milliseconds(message.AtUtc),
                    [message.Author.Id == Owner.Id ? "outgoing" : "incoming"] = new JsonObject(),
                    ["standardMessage"] = new JsonObject { ["text"] = new JsonObject { ["body"] = message.Text.Length > 1 ? message.Text[..^1] : "…" } },
                };
                item["revisions"] = new JsonArray(earlier);
            }

            if (message.Reactions.Count > 0)
                content["reactions"] = new JsonArray([.. ReactionsOf(message)]);

            item[kind] = content;
            return item;
        }

        /// <returns>Null for a message of nothing Signal keeps.</returns>
        private (string Kind, JsonObject Content)? ContentOf(Message message)
        {
            switch (message.Attachment)
            {
                case { Kind: AttachmentKind.Sticker } sticker:
                    return ("stickerMessage", new JsonObject
                    {
                        ["sticker"] = new JsonObject
                        {
                            ["packId"] = Convert.ToBase64String(BitConverter.GetBytes(sticker.Sticker?.Pack.Id ?? 0)),
                            ["stickerId"] = sticker.Sticker is { } sent ? char.ConvertToUtf32(sent.Emoji, 0) : 0,
                            ["emoji"] = sticker.Sticker?.Emoji,
                            ["data"] = new JsonObject { ["pointer"] = Pointer("image/webp", sticker.SizeBytes) },
                        },
                    });
                case { Kind: AttachmentKind.Contact, Contact: { } contact }:
                    return ("contactMessage", new JsonObject
                    {
                        ["contact"] = new JsonObject { ["name"] = new JsonObject { ["givenName"] = contact.FirstName, ["familyName"] = contact.LastName } },
                    });
                case { Kind: AttachmentKind.Poll, Poll: { } poll }:
                    return ("poll", new JsonObject
                    {
                        ["question"] = poll.Question,
                        ["options"] = new JsonArray([.. poll.Options.Select(option => (JsonNode)new JsonObject { ["option"] = option.Text })]),
                    });
            }

            var content = new JsonObject();
            if (message.Text.Length > 0)
                content["text"] = TextOf(message);
            if (message.Answers is { } answered && ContentOf(answered) is not null)
            {
                content["quote"] = new JsonObject
                {
                    ["authorId"] = Number(_recipients[answered.Author.Id]),
                    ["targetSentTimestamp"] = Milliseconds(answered.AtUtc),
                    ["type"] = "NORMAL",
                };
            }

            if (message.Attachment is { } attachment && AttachmentOf(attachment) is { } file)
                content["attachments"] = new JsonArray(file);
            else if (message.Attachment is { Kind: AttachmentKind.LinkPreview } && message.Marks.FirstOrDefault(mark => mark.Kind == MarkKind.Link) is { } link)
                content["linkPreview"] = new JsonArray(new JsonObject { ["url"] = message.Text.Substring(link.Start, link.Length) });

            return content.ContainsKey("text") || content.ContainsKey("attachments") ? ("standardMessage", content) : null;
        }

        private static JsonObject? AttachmentOf(Attachment attachment)
        {
            var (contentType, flag) = attachment.Kind switch
            {
                AttachmentKind.Photo => ("image/jpeg", null),
                AttachmentKind.Video or AttachmentKind.VideoMessage => ("video/mp4", null),
                AttachmentKind.VoiceMessage => ("audio/ogg", "VOICE_MESSAGE"),
                AttachmentKind.Audio => ("audio/mpeg", null),
                AttachmentKind.Animation => ("video/mp4", "GIF"),
                AttachmentKind.File => (attachment.MimeType ?? "application/octet-stream", null),
                _ => (null, null),
            };
            if (contentType is null)
                return null;

            var pointer = Pointer(contentType, attachment.SizeBytes);
            if (attachment.Kind == AttachmentKind.File && attachment.FileName is { } fileName)
                pointer["fileName"] = fileName;
            if (attachment.Kind is AttachmentKind.VoiceMessage or AttachmentKind.Audio && attachment.Length is { } length)
                pointer["audioDurationSeconds"] = (int)length.TotalSeconds;

            var file = new JsonObject { ["pointer"] = pointer };
            if (flag is not null)
                file["flag"] = flag;
            return file;
        }

        private static JsonObject Pointer(string contentType, long? size)
        {
            var pointer = new JsonObject { ["contentType"] = contentType };
            if (size is { } bytes)
                pointer["locatorInfo"] = new JsonObject { ["size"] = Number(bytes) };
            return pointer;
        }

        // A mention's words become one placeholder character, so the marks after it move back; a style keeps its place.
        private JsonObject TextOf(Message message)
        {
            var body = new StringBuilder();
            var ranges = new JsonArray();
            var at = 0;
            foreach (var mark in message.Marks.OrderBy(mark => mark.Start))
            {
                body.Append(message.Text, at, mark.Start - at);
                if (mark is { Kind: MarkKind.Mention or MarkKind.NameMention, Person: { } person })
                {
                    ranges.Add(new JsonObject { ["start"] = body.Length, ["length"] = 1, ["mentionAci"] = AciOf(person) });
                    body.Append('￼');
                }
                else
                {
                    if (StyleOf(mark.Kind) is { } style)
                        ranges.Add(new JsonObject { ["start"] = body.Length, ["length"] = mark.Length, ["style"] = style });
                    body.Append(message.Text, mark.Start, mark.Length);
                }

                at = mark.Start + mark.Length;
            }

            body.Append(message.Text, at, message.Text.Length - at);
            var text = new JsonObject { ["body"] = body.ToString() };
            if (ranges.Count > 0)
                text["bodyRanges"] = ranges;
            return text;
        }

        private static string? StyleOf(MarkKind kind) => kind switch
        {
            MarkKind.Bold => "BOLD",
            MarkKind.Italic => "ITALIC",
            MarkKind.Code => "MONOSPACE",
            _ => null,
        };

        private IEnumerable<JsonNode> ReactionsOf(Message message) =>
            message.Reactions
                .SelectMany(reaction => reaction.By.Select(by => (reaction.Emoji, By: by)))
                .Select((reaction, index) => (JsonNode)new JsonObject
                {
                    ["emoji"] = reaction.Emoji,
                    ["authorId"] = Number(_recipients[reaction.By.Id]),
                    ["sentTimestamp"] = Milliseconds(message.Reactions[0].LastAtUtc),
                    ["sortOrder"] = Number(index + 1L),
                });

        private void Record(string kind, JsonObject body) => Line(new JsonObject { [kind] = body });

        private void Line(JsonObject record) => _lines.Append(record.ToJsonString(Json)).Append('\n');
    }
}
