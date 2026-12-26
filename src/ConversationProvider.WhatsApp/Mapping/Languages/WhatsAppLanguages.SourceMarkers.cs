using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;

using System.Collections.Frozen;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping.Languages;

internal static partial class WhatsAppLanguages
{
    /// <summary>The markers whose shape is the source's own, in every language.</summary>
    internal sealed class SourceMarkers
    {
        public SourceMarkers(WhatsAppSource source)
        {
            Omitted = All
                .SelectMany(language => new (SourceWords Words, WhatsAppMedia Media)[]
                {
                    (language.PhotoOmitted, WhatsAppMedia.Photo),
                    (language.VideoOmitted, WhatsAppMedia.Video),
                    // iPhone leaves out a voice message and an audio file in the same words; people send far more of the first.
                    (language.AudioOmitted, source == WhatsAppSource.IPhone ? WhatsAppMedia.Voice : WhatsAppMedia.Audio),
                    (language.VoiceOmitted, WhatsAppMedia.Voice),
                    (language.VideoMessageOmitted, WhatsAppMedia.VideoMessage),
                    (language.GifOmitted, WhatsAppMedia.Gif),
                    (language.StickerOmitted, WhatsAppMedia.Sticker),
                    (language.DocumentOmitted, WhatsAppMedia.File),
                    (language.ContactOmitted, WhatsAppMedia.Contact),
                    (language.LocationOmitted, WhatsAppMedia.Location),
                    (language.MediaOmitted, WhatsAppMedia.Other),
                })
                .SelectMany(pair => pair.Words[source].Items.Select(marker => (Marker: marker, pair.Media)))
                .DistinctBy(pair => pair.Marker)
                .ToFrozenDictionary(pair => pair.Marker, pair => pair.Media, StringComparer.Ordinal);
            MediaNames = All
                .SelectMany(language => new (SourceWords Words, WhatsAppMedia Media)[]
                {
                    (language.PhotoName, WhatsAppMedia.Photo),
                    (language.VideoName, WhatsAppMedia.Video),
                    (language.AudioName, WhatsAppMedia.Audio),
                    (language.VoiceName, WhatsAppMedia.Voice),
                    (language.VideoMessageName, WhatsAppMedia.VideoMessage),
                    (language.DocumentName, WhatsAppMedia.File),
                    (language.StickerName, WhatsAppMedia.Sticker),
                })
                .SelectMany(pair => pair.Words[source].Items.Select(name => (Name: name, pair.Media)))
                .DistinctBy(pair => pair.Name, StringComparer.OrdinalIgnoreCase)
                .ToFrozenDictionary(pair => pair.Name, pair => pair.Media, StringComparer.OrdinalIgnoreCase);
            DocumentOmittedEnds = [.. OfSource(source, language => language.DocumentOmitted).Distinct()];
            FileAttachedWords = SetOf(OfSource(source, language => language.FileAttached));
            GifAttachedWords = [.. OfSource(source, language => language.GifAttached).Distinct()];
            ContactsSharedWords = SetOf(OfSource(source, language => language.ContactsShared));
            PollWords = SetOf(OfSource(source, language => language.Poll));
            ContactLabels = SetOf(OfSource(source, language => language.Contact));
            LocationLabels = SetOf(OfSource(source, language => language.Location));
        }

        /// <summary>Web: the whole marker in angle brackets; iPhone: the whole text.</summary>
        public FrozenDictionary<string, WhatsAppMedia> Omitted { get; }

        /// <summary>The words for the kinds of media, in any case of their letters.</summary>
        public FrozenDictionary<string, WhatsAppMedia> MediaNames { get; }

        public IReadOnlyList<string> DocumentOmittedEnds { get; }

        public FrozenSet<string> FileAttachedWords { get; }

        public IReadOnlyList<string> GifAttachedWords { get; }

        public FrozenSet<string> ContactsSharedWords { get; }

        public FrozenSet<string> PollWords { get; }

        public FrozenSet<string> ContactLabels { get; }

        public FrozenSet<string> LocationLabels { get; }
    }
}
