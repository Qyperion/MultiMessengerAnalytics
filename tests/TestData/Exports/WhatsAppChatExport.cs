using MultiMessengerAnalytics.TestData.Generation;
using MultiMessengerAnalytics.TestData.Scenario;

using System.Globalization;
using System.Text;

namespace MultiMessengerAnalytics.TestData.Exports;

/// <summary>Where WhatsApp's "Export chat" was made: each writes its lines its own way and tells different things.</summary>
public enum WhatsAppDevice
{
    /// <summary>A bare text, <c>dd.MM.yy, HH:mm - Author: text</c>: no seconds, every attachment one line of its own,
    /// edits marked, no call but a missed one.</summary>
    Android,

    /// <summary><c>_chat.txt</c> in a ZIP, <c>[dd.MM.yy, HH:mm:ss] Author: text</c>, a message ending with a carriage return
    /// and a line feed: edits marked, every call with its kind and length.</summary>
    IPhone,

    /// <summary><c>chat.txt</c> and <c>chat.md</c> in a ZIP, <c>[M/d/yy, h:mm:ss AM] Author: text</c>, the owner as
    /// "You": forwards marked and, in <c>chat.md</c>, the message each reply quotes.</summary>
    Web,
}

/// <summary>
/// Writes one chat of a world as WhatsApp's "Export chat" writes it on a device, in English, without media: times on the
/// people's clock (<see cref="KyivTime"/>) and no zone, people by their profile's names. WhatsApp has no bots and no
/// channels, and its export holds no reaction, no mention, no poll, no pin and no group's member list; what a device does
/// not write of an attachment, a call or an edit the world loses. The same chat gives the same bytes.
/// </summary>
public static class WhatsAppChatExport
{
    private const string Lrm = "‎";

    public static ExportedFile Write(World world, Chat chat, WhatsAppDevice device)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(chat);

        if (chat.Kind is not (ChatKind.Private or ChatKind.Self or ChatKind.Group))
            throw new ArgumentException($"WhatsApp has no {chat.Kind} chat.", nameof(chat));
        if (chat.Kind == ChatKind.Self && device != WhatsAppDevice.Android)
            throw new ArgumentException("Only Android's export tells the chat with oneself by a line of its own.", nameof(device));

        var name = chat.Kind == ChatKind.Self ? world.Owner.FullName : chat.Name;
        var lines = new LineWriter(world.Owner, chat, device).Lines();
        return device switch
        {
            WhatsAppDevice.Android => new ExportedFile($"WhatsApp Chat with {name}.txt", ExportedFile.TextType, Encoding.UTF8.GetBytes(AndroidText(lines))),
            WhatsAppDevice.IPhone => new ExportedFile($"WhatsApp Chat - {name}.zip", ExportedFile.ZipType, ExportZip.Of([("_chat.txt", Encoding.UTF8.GetBytes(IPhoneText(lines)))])),
            _ => new ExportedFile($"{name}.zip", ExportedFile.ZipType, ExportZip.Of(
            [
                ("chat.txt", Encoding.UTF8.GetBytes(WebText(lines))),
                ("chat.md", Encoding.UTF8.GetBytes(WebMarkdown(name, lines))),
            ])),
        };
    }

    private static string AndroidText(IEnumerable<ChatLine> lines) => string.Concat(lines.Select(line =>
        $"{line.Local.ToString("dd.MM.yy, HH:mm", CultureInfo.InvariantCulture)} - {(line.Author is { } author ? author + ": " : string.Empty)}{line.Text}\n"));

    // A line of the service goes under a name too: the chat's, or the person it is about.
    private static string IPhoneText(IEnumerable<ChatLine> lines) => string.Concat(lines.Select(line =>
    {
        var start = $"[{line.Local.ToString("dd.MM.yy, HH:mm:ss", CultureInfo.InvariantCulture)}] {line.Author ?? line.ServiceAuthor}:";
        return (line.IsMedia ? Lrm : string.Empty) + start + (line.Text.Length > 0 ? " " + line.Text : string.Empty) + "\r\n";
    }));

    private static string WebText(IEnumerable<ChatLine> lines) => string.Concat(lines.Select(line =>
        $"[{line.Local.ToString("M/d/yy, h:mm:ss tt", CultureInfo.InvariantCulture)}] {(line.Author is { } author ? author + ": " : "- ")}{line.Text}\n"));

    // The same lines in the same order, to the minute, with the message each reply quotes.
    private static string WebMarkdown(string name, IEnumerable<ChatLine> lines)
    {
        var markdown = new StringBuilder($"# WhatsApp Chat Export: {name}\n");
        foreach (var line in lines)
        {
            var time = line.Local.ToString("HH:mm", CultureInfo.InvariantCulture);
            markdown.Append('\n');
            if (line.Author is null)
                markdown.Append(CultureInfo.InvariantCulture, $"[{time}] __{line.Text}__\n");
            else if (line.Quote is var (author, text))
                markdown.Append(CultureInfo.InvariantCulture, $"[{time}] **{line.Author}:**\n> _{author}: {text}_\n{line.Text}\n");
            else
                markdown.Append(CultureInfo.InvariantCulture, $"[{time}] **{line.Author}:** {line.Text}\n");
        }

        return markdown.ToString();
    }

    /// <param name="Author">Null for a line of the service.</param>
    /// <param name="ServiceAuthor">The name iPhone writes a line of the service under.</param>
    /// <param name="IsMedia">An attachment iPhone marks with a direction mark before the line.</param>
    private sealed record ChatLine(DateTime Local, string? Author, string Text)
    {
        public string? ServiceAuthor { get; init; }

        public bool IsMedia { get; init; }

        public (string Author, string Text)? Quote { get; init; }
    }

    private sealed class LineWriter(Person owner, Chat chat, WhatsAppDevice device)
    {
        private readonly List<ChatLine> _lines = [];
        private string? _title;

        public List<ChatLine> Lines()
        {
            var first = chat.History.Count > 0 ? chat.History[0].AtUtc : WorldGenerator.StartUtc;
            Service(first, chat.Kind == ChatKind.Self && device == WhatsAppDevice.Android
                ? "Messages to yourself are end-to-end encrypted."
                : device == WhatsAppDevice.IPhone
                    ? Lrm + "Messages and calls are end-to-end encrypted. Only people in this chat can read, listen to, or share them."
                    : "Messages and calls are end-to-end encrypted. Tap to learn more.");

            for (var at = 0; at < chat.History.Count; at++)
            {
                switch (chat.History[at])
                {
                    case Message { Album: { } album } message:
                        var photos = chat.History.Skip(at).TakeWhile(entry => entry is Message { Album: { } same } && same == album).Cast<Message>().ToList();
                        Album(message, photos);
                        at += photos.Count - 1;
                        break;
                    case Message message:
                        Message(message);
                        break;
                    case Call call when device == WhatsAppDevice.IPhone:
                        Call(call);
                        break;
                    case GroupEvent change when chat.Kind == ChatKind.Group:
                        Event(change);
                        break;
                }
            }

            return _lines;
        }

        private void Message(Message message)
        {
            var author = AuthorOf(message.Author);
            if (message.Attachment is { Kind: not AttachmentKind.LinkPreview } attachment)
            {
                if (MediaOf(attachment) is not { } media)
                {
                    if (message.Text.Length > 0)
                        Add(message, author, TextOf(message));
                    return;
                }

                var caption = device == WhatsAppDevice.Web && message.Text.Length > 0 ? " " + message.Text : string.Empty;
                Add(message, author, media + caption, isMedia: true);
                return;
            }

            var text = TextOf(message);
            if (device == WhatsAppDevice.Web && message.Forwarded is not null)
                text = "[Forwarded] " + text;
            else if (device != WhatsAppDevice.Web && message.EditedAtUtc is not null)
                text += device == WhatsAppDevice.IPhone ? $" {Lrm}<This message was edited>" : " <This message was edited>";

            Add(message, author, text);
        }

        // A phone leaves the marks of formatting in the text; Web takes them out.
        private string TextOf(Message message)
        {
            if (device == WhatsAppDevice.Web)
                return message.Text;

            var text = new StringBuilder(message.Text);
            foreach (var mark in message.Marks.OrderByDescending(mark => mark.Start))
            {
                char? sign = mark.Kind switch
                {
                    MarkKind.Bold => '*',
                    MarkKind.Italic => '_',
                    MarkKind.Code => '`',
                    _ => null,
                };
                if (sign is { } around)
                    text.Insert(mark.Start + mark.Length, around).Insert(mark.Start, around);
            }

            return text.ToString();
        }

        // A line announces the album, its photos follow: on Web each in the line's second, on a phone in its minute.
        private void Album(Message first, List<Message> photos)
        {
            var author = AuthorOf(first.Author);
            var at = KyivTime.ToLocal(first.AtUtc);
            _lines.Add(new ChatLine(at, author, device == WhatsAppDevice.Web
                ? string.Create(CultureInfo.InvariantCulture, $"<{photos.Count} photos (album)>")
                : string.Empty));
            foreach (var photo in photos)
            {
                var caption = device == WhatsAppDevice.Web && photo.Text.Length > 0 ? " " + photo.Text : string.Empty;
                var time = device == WhatsAppDevice.Web ? at : KyivTime.ToLocal(photo.AtUtc);
                if (device != WhatsAppDevice.Web && time.Minute != at.Minute)
                    time = at;
                _lines.Add(new ChatLine(time, author, MediaOf(photo.Attachment!)! + caption) { IsMedia = true });
            }
        }

        private void Call(Call call)
        {
            var kind = call.Kind switch
            {
                CallKind.Video => "Video call",
                CallKind.Group => "Group call",
                _ => "Voice call",
            };
            var text = call.Outcome switch
            {
                CallOutcome.Missed when call.Kind != CallKind.Group => $"{Lrm}Missed {kind.ToLowerInvariant()}, {Lrm}Tap to call back",
                CallOutcome.Declined => $"{Lrm}{kind}, {Lrm}No answer",
                _ when call.Kind == CallKind.Group => $"{Lrm}{kind}, {Lrm}{LengthOf(call.Length)} • {Lrm}{Math.Max(2, chat.Members.Count / 2)} joined",
                _ => $"{Lrm}{kind}, {Lrm}{LengthOf(call.Length)}",
            };
            _lines.Add(new ChatLine(KyivTime.ToLocal(call.AtUtc), AuthorOf(call.Author), text));
        }

        private static string LengthOf(TimeSpan length) => length.TotalSeconds < 60
            ? string.Create(CultureInfo.InvariantCulture, $"{(int)length.TotalSeconds} sec")
            : string.Create(CultureInfo.InvariantCulture, $"{(int)length.TotalMinutes} min");

        private void Event(GroupEvent change)
        {
            var by = Actor(change.Author);
            var title = _title;
            _title = change.Title ?? _title;
            var members = change.Members.Where(member => member.Id != owner.Id).Select(NameOf).ToList();
            var addsOwner = change.Members.Any(member => member.Id == owner.Id);
            switch (change.Change)
            {
                case GroupChange.Created:
                    Service(change.AtUtc, device switch
                    {
                        WhatsAppDevice.Android => $"{by} created group \"{change.Title}\"",
                        WhatsAppDevice.IPhone => $"{by} created group “{change.Title}”",
                        _ => $"{by} created the group",
                    });
                    Added(change, by, members, addsOwner);
                    break;
                case GroupChange.Added:
                    Added(change, by, members, addsOwner);
                    break;
                case GroupChange.JoinedByLink:
                    Service(change.AtUtc, device == WhatsAppDevice.Web ? $"{by} joined via invite link" : $"{by} joined using this group's invite link", by);
                    break;
                case GroupChange.Left:
                    Service(change.AtUtc, $"{by} left", by);
                    break;
                case GroupChange.Removed:
                    foreach (var member in members)
                        Service(change.AtUtc, $"{by} removed {member}", member);
                    break;
                case GroupChange.Renamed:
                    Service(change.AtUtc, device switch
                    {
                        WhatsAppDevice.Android => $"{by} changed the group name from \"{title}\" to \"{change.Title}\"",
                        WhatsAppDevice.IPhone => $"{by} changed the group name to “{change.Title}”",
                        _ => $"{by} changed the group name to '{change.Title}'",
                    });
                    break;
            }
        }

        private void Added(GroupEvent change, string by, List<string> members, bool addsOwner)
        {
            if (addsOwner)
                Service(change.AtUtc, $"{by} added you");
            if (members.Count > 0)
                Service(change.AtUtc, $"{by} added {Listed(members)}");
        }

        private static string Listed(List<string> names) =>
            names.Count == 1 ? names[0] : $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}";

        private void Service(DateTime utc, string text, string? about = null) =>
            _lines.Add(new ChatLine(KyivTime.ToLocal(utc), null, device == WhatsAppDevice.IPhone && !text.StartsWith(Lrm, StringComparison.Ordinal) ? Lrm + text : text)
            {
                ServiceAuthor = about ?? (chat.Kind == ChatKind.Self ? owner.FullName : chat.Name),
            });

        private void Add(Message message, string author, string text, bool isMedia = false) =>
            _lines.Add(new ChatLine(KyivTime.ToLocal(message.AtUtc), author, text)
            {
                IsMedia = isMedia && device == WhatsAppDevice.IPhone,
                Quote = device == WhatsAppDevice.Web && message.Answers is { } answered && QuoteOf(answered) is { } quote ? quote : null,
            });

        // Only a text written as it is can be quoted by its words.
        private (string Author, string Text)? QuoteOf(Message answered) =>
            answered is { Attachment: null or { Kind: AttachmentKind.LinkPreview }, Forwarded: null, Album: null, Text.Length: > 0 } && !answered.Text.Contains('\n', StringComparison.Ordinal)
                ? (AuthorOf(answered.Author), answered.Text)
                : null;

        private string AuthorOf(Person person) => device == WhatsAppDevice.Web && person.Id == owner.Id ? "You" : NameOf(person);

        private string Actor(Person person) => person.Id == owner.Id ? "You" : NameOf(person);

        private static string NameOf(Person person) => person.HasName ? person.FullName : "~ " + person.Id.ToString(CultureInfo.InvariantCulture);

        private string? MediaOf(Attachment attachment) => device switch
        {
            WhatsAppDevice.Android => attachment.Kind switch
            {
                AttachmentKind.Location when attachment.Place is var (latitude, longitude) =>
                    string.Create(CultureInfo.InvariantCulture, $"location: https://maps.google.com/?q={latitude:0.000000},{longitude:0.000000}"),
                AttachmentKind.Photo or AttachmentKind.Video or AttachmentKind.VideoMessage or AttachmentKind.VoiceMessage or AttachmentKind.Audio
                    or AttachmentKind.Animation or AttachmentKind.Sticker or AttachmentKind.File => "<Media omitted>",
                _ => null,
            },
            WhatsAppDevice.IPhone => attachment.Kind switch
            {
                AttachmentKind.Photo => Lrm + "image omitted",
                AttachmentKind.Video or AttachmentKind.VideoMessage => Lrm + "video omitted",
                AttachmentKind.VoiceMessage or AttachmentKind.Audio => Lrm + "audio omitted",
                AttachmentKind.Animation => Lrm + "GIF omitted",
                AttachmentKind.Sticker => Lrm + "sticker omitted",
                AttachmentKind.File => Lrm + "document omitted",
                AttachmentKind.Contact => Lrm + "Contact card omitted",
                _ => null,
            },
            _ => attachment.Kind switch
            {
                AttachmentKind.Photo => "<image omitted>",
                AttachmentKind.Video => "<video omitted>",
                AttachmentKind.VideoMessage => "<video message omitted>",
                AttachmentKind.VoiceMessage => "<voice message omitted>",
                AttachmentKind.Audio => "<audio omitted>",
                AttachmentKind.Animation => "<GIF omitted>",
                AttachmentKind.Sticker => "<sticker omitted>",
                AttachmentKind.File => "<document omitted>",
                AttachmentKind.Contact => "<Contact card omitted>",
                AttachmentKind.Location => "<Location omitted>",
                _ => null,
            },
        };
    }
}
