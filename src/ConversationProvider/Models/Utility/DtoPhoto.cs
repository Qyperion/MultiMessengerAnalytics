using ProtoBuf;

using System.Text.Json.Serialization;

namespace MultiMessengerAnalytics.ConversationProvider.Models.Utility;

[ProtoContract(SkipConstructor = true)]
public record DtoPhoto
{
    [ProtoMember(1)] public string? PhotoSrc { get; set; }

    /// <summary>Null on a photo hydrated from cache, where only <see cref="PhotoSrc"/> survives.</summary>
    [JsonIgnore]
    public IPhotoLocation? PhotoLocation { get; set; }
}
