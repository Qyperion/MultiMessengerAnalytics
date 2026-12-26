using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using TL;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

public static class MediaMappingExtensions
{
    extension(MessageMedia model)
    {
        public DtoMedia ToDto()
        {
            return model switch
            {
                MessageMediaDocument doc => doc.ToDto(),
                MessageMediaPhoto photo => photo.ToDto(),
                MessageMediaGeo _ => new DtoMedia { Type = DtoMediaType.Geo },
                MessageMediaVenue _ => new DtoMedia { Type = DtoMediaType.Geo },
                // Only a fully loaded preview (WebPage) carries a final url; pending/empty previews stay url-less.
                MessageMediaWebPage webPage => new DtoMedia
                {
                    Type = DtoMediaType.WebLink,
                    Url = (webPage.webpage as WebPage)?.url,
                },
                MessageMediaContact _ => new DtoMedia { Type = DtoMediaType.Contact },
                MessageMediaPoll poll => new DtoMedia { Type = DtoMediaType.Poll, Poll = MapPoll(poll) },
                MessageMediaDice dice => new DtoMedia
                {
                    Type = DtoMediaType.Dice,
                    DiceEmoji = dice.emoticon,
                    DiceValue = dice.value,
                },
                _ => new DtoMedia { Type = DtoMediaType.Other }
            };
        }
    }

    extension(MessageMediaDocument model)
    {
        public DtoMedia ToDto()
        {
            if (model.document is not Document doc)
                return new DtoMedia { Type = DtoMediaType.File };

            var attributes = doc.attributes ?? [];
            var sticker = attributes.OfType<DocumentAttributeSticker>().FirstOrDefault();
            var video = attributes.OfType<DocumentAttributeVideo>().FirstOrDefault();
            var audio = attributes.OfType<DocumentAttributeAudio>().FirstOrDefault();

            var result = new DtoMedia
            {
                Size = doc.size,
                FileName = attributes.OfType<DocumentAttributeFilename>().FirstOrDefault()?.file_name,
                DurationSeconds = audio is not null ? audio.duration : video?.duration ?? 0,
                StickerAltEmoji = sticker?.alt,
            };

            // Attributes first: mime sniffing misreads animated stickers (x-tgsticker, webm), GIFs and voice notes.
            if (sticker is not null)
            {
                result.Type = DtoMediaType.Sticker;
                result.StickerId = doc.id;
                if (sticker.stickerset is InputStickerSetID set)
                {
                    result.StickerSetId = set.id;
                    result.StickerSetAccessHash = set.access_hash;
                }
            }
            else if (attributes.OfType<DocumentAttributeAnimated>().Any())
                result.Type = DtoMediaType.Gif;
            else if (video is not null)
                result.Type = video.flags.HasFlag(DocumentAttributeVideo.Flags.round_message) ? DtoMediaType.VideoMsg : DtoMediaType.Video;
            else if (audio is not null)
                result.Type = audio.flags.HasFlag(DocumentAttributeAudio.Flags.voice) ? DtoMediaType.VoiceMsg : DtoMediaType.Audio;
            else
                result.Type = MediaMimeType.Sniff(doc.mime_type);

            return result;
        }
    }

    extension(MessageMediaPhoto model)
    {
        public DtoMedia ToDto()
        {
            if (model.photo is not Photo photo)
                return new DtoMedia { Type = DtoMediaType.Photo };

            var largestSize = photo.sizes?.OrderByDescending(GetPhotoSize).FirstOrDefault();
            var size = GetPhotoSize(largestSize);

            return new DtoMedia
            {
                Type = DtoMediaType.Photo,
                Size = size
            };
        }
    }

    private static DtoPoll? MapPoll(MessageMediaPoll media)
    {
        if (media.poll is not { } poll)
            return null;

        var results = media.results?.results ?? [];
        var areVotesTold = results.Any(HasVoters);
        int? totalVoters = media.results is { } told && told.flags.HasFlag(PollResults.Flags.has_total_voters) ? told.total_voters : null;

        return new DtoPoll
        {
            Question = poll.question?.text,
            IsClosed = poll.flags.HasFlag(Poll.Flags.closed),
            IsQuiz = poll.flags.HasFlag(Poll.Flags.quiz),
            IsMultipleChoice = poll.flags.HasFlag(Poll.Flags.multiple_choice),
            TotalVoters = totalVoters,
            Options = (poll.answers ?? []).OfType<PollAnswer>().Select(answer =>
            {
                var votes = results.FirstOrDefault(result => string.Equals(result.option, answer.option, StringComparison.Ordinal));
                return new DtoPollOption
                {
                    Text = answer.text?.text,
                    Voters = VotersOf(votes),
                    IsChosen = votes is not null && votes.flags.HasFlag(PollAnswerVoters.Flags.chosen),
                };
            }).ToList(),
        };

        int? VotersOf(PollAnswerVoters? votes)
        {
            if (votes is not null && HasVoters(votes))
                return votes.voters;

            var isUnvoted = votes is null && areVotesTold;
            return isUnvoted || totalVoters == 0 ? 0 : null;
        }
    }

    // Telegram keeps the votes from those who have not voted, or from everyone until the poll closes, and may still tell how
    // many voted in all.
    private static bool HasVoters(PollAnswerVoters votes) => votes.flags.HasFlag(PollAnswerVoters.Flags.has_voters);

    private static long GetPhotoSize(PhotoSizeBase? photoSize)
    {
        return photoSize switch
        {
            PhotoSize ps => ps.size,
            PhotoCachedSize pcs => pcs.bytes?.Length ?? 0,
            PhotoSizeProgressive psp => psp.sizes?.LastOrDefault() ?? 0,
            _ => 0
        };
    }
}
