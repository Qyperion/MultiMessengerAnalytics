using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

/// <summary>Shares the fixture's <see cref="Random"/>, so draws keep the golden masters' order.</summary>
internal sealed class FixtureContent(Random rng, string[] questions, string longParagraph)
{
    public static readonly MediaType[] MediaCycle =
        [MediaType.Photo, MediaType.Video, MediaType.Audio, MediaType.Sticker, MediaType.File, MediaType.WebLink, MediaType.Geo, MediaType.Other];

    private static readonly string[] Fillers =
        ["yeah", "sure thing", "let me check", "haha okay", "sounds good", "on my way", "got it", "maybe later", "agreed", "no worries"];

    private static readonly string[] Shouts =
        ["STOP RIGHT THERE", "THIS IS HUGE NEWS", "ABSOLUTELY NOT TODAY"];

    private static readonly string[] EmojiTexts =
        ["this is great 😂😂", "love it ❤️ so much", "so funny 😅 really now"];

    private static readonly string[] LinkTexts =
        ["check http://example.com/post for details", "see https://news.example.org/a/b later"];

    private int _mediaIndex;

    public (string Text, MediaType Media, long MediaSize) Next()
    {
        var roll = rng.Next(0, 100);
        return roll switch
        {
            < 8 => (string.Empty, NextMedia(), 50 + rng.Next(0, 4000)),
            < 14 => (string.Empty, MediaType.VoiceMsg, 100 + rng.Next(0, 900)),
            < 18 => (string.Empty, MediaType.VideoMsg, 500 + rng.Next(0, 5000)),
            < 26 => (questions[rng.Next(questions.Length)], MediaType.None, 0),
            < 32 => (Shouts[rng.Next(Shouts.Length)], MediaType.None, 0),
            < 40 => (EmojiTexts[rng.Next(EmojiTexts.Length)], MediaType.None, 0),
            < 46 => (LinkTexts[rng.Next(LinkTexts.Length)], MediaType.WebLink, 0),
            < 52 => (longParagraph, MediaType.None, 0),
            < 58 => ("ok", MediaType.None, 0),
            _ => ($"{Fillers[rng.Next(Fillers.Length)]} {Fillers[rng.Next(Fillers.Length)]}", MediaType.None, 0),
        };
    }

    public List<Reaction> Reactions()
    {
        var reactions = new List<Reaction>
        {
            new() { Emoji = "👍", Count = 1 + rng.Next(0, 3), IsCustomEmoji = false },
        };
        if (rng.Next(0, 2) == 0)
            reactions.Add(new Reaction { Emoji = "❤️", Count = 1 + rng.Next(0, 2), IsCustomEmoji = false });
        if (rng.Next(0, 3) == 0)
            reactions.Add(new Reaction { Emoji = "custom-42", Count = 1, IsCustomEmoji = true });
        return reactions;
    }

    private MediaType NextMedia() => MediaCycle[_mediaIndex++ % MediaCycle.Length];
}
