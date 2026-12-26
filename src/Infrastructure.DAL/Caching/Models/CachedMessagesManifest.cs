using ProtoBuf;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;

/// <summary>A reader that sees another schema version treats the cache as absent and rebuilds it.</summary>
[ProtoContract(SkipConstructor = true)]
public record CachedMessagesManifest
{
    // A bump discards every cached chunk: dialogs re-download fully and opted-in ones re-fetch reaction lists.
    public const int CurrentSchemaVersion = 1;

    [ProtoMember(1)] public int SchemaVersion { get; set; }
    [ProtoMember(2)] public int ChunkCount { get; set; }

    /// <summary>Chunks alone over-count the messages: a download's last chunk and every appended chunk are short.</summary>
    [ProtoMember(3)] public int MessageCount { get; set; }
}
