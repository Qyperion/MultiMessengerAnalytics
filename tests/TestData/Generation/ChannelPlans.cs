using MultiMessengerAnalytics.TestData.Scenario;

namespace MultiMessengerAnalytics.TestData.Generation;

/// <summary>The owner's own channel, which names who wrote each post, and one the owner follows, which does not.</summary>
internal static class ChannelPlans
{
    private const long DigestId = 30001;
    private const long CityNotesId = 30002;

    private static readonly Habits Posts = new()
    {
        Links = 0.3,
        Hashtags = 0.4,
        Reactions = 0.5,
        Attachments = 0.3,
        Captions = 1,
        AttachmentKinds = [(AttachmentKind.Photo, 0.8), (AttachmentKind.Video, 0.2)],
    };

    public static Chat Digest(Random random, Cast cast, double scale)
    {
        var (owner, sam) = (cast.Owner, cast.Played("Sam"));
        var weaver = new ChatWeaver(random, cast, [owner, sam], Language.English, Posts, scale) { IsChannel = true };
        var start = WorldGenerator.StartUtc.AddDays(20);
        weaver.Days(DateOnly.FromDateTime(start), DateOnly.FromDateTime(WorldGenerator.EndUtc), _ => 0.12, at =>
            weaver.Post(weaver.Random.NextDouble() < 0.7 ? owner : sam, at, start));
        return weaver.Build(DigestId, ChatKind.Channel, WorldGenerator.SignedChannelName) with { SignsPosts = true };
    }

    public static Chat CityNotes(Random random, Cast cast, double scale)
    {
        var ruth = cast.Played("Ruth");
        var weaver = new ChatWeaver(random, cast, [cast.Owner, ruth], Language.English, Posts, scale) { IsChannel = true };
        var start = WorldGenerator.StartUtc;
        weaver.Days(DateOnly.FromDateTime(start), DateOnly.FromDateTime(WorldGenerator.EndUtc), _ => 0.1, at => weaver.Post(ruth, at, start));
        return weaver.Build(CityNotesId, ChatKind.Channel, WorldGenerator.UnsignedChannelName);
    }
}
