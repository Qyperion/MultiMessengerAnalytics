using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Versioning.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Exceptions;
using MultiMessengerAnalytics.Infrastructure.DAL.Extensions;

using System.Text;

namespace MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Versioning;

public class MetadataService : IMetadataService
{
    private const int IntBytesCount = sizeof(int);

    // Every record stores its type's key, so a key is a stored contract: a type may move to another namespace or
    // assembly, its key may not change.
    internal static IReadOnlyDictionary<Type, string> TypeKeys { get; } = new Dictionary<Type, string>
    {
        [typeof(int)] = "int",
        [typeof(byte[])] = "bytes",
        [typeof(DtoMessage[])] = "messages",
        [typeof(DtoUser)] = "user",
        [typeof(DtoUserConversations)] = "user-conversations",
        [typeof(DtoUserPhoto)] = "user-photo",
        [typeof(CachedMessagesManifest)] = "messages-manifest",
        [typeof(ChannelCountersManifest)] = "channel-counters",
        [typeof(CachedChatSummary)] = "chat-summary",
        [typeof(CachedGlobalChatSelection)] = "global-chat-selection",
        [typeof(CachedEmptyChat)] = "empty-chat",
    };

    private static readonly IReadOnlyDictionary<string, Type> TypesByKey =
        TypeKeys.ToDictionary(pair => pair.Value, pair => pair.Key);

    public byte[] SerializeMetadataContainer(DtoMetadataContainer metadata)
    {
        if (!TypeKeys.TryGetValue(metadata.Type, out var typeKey))
            throw new InvalidOperationException($"Type '{metadata.Type.FullName}' has no cache metadata key.");

        byte[] versionBytes = BytesConvertExtensions.IntToBytes(metadata.Version);
        byte[] typeBytes = Encoding.UTF8.GetBytes(typeKey);
        byte[] typeBytesCountBytes = BytesConvertExtensions.IntToBytes(typeBytes.Length);

        return [.. versionBytes, .. typeBytesCountBytes, .. typeBytes, .. metadata.Bytes];
    }

    public DtoMetadataContainer DeserializeMetadataContainer(byte[] containerBytes)
    {
        ReadOnlySpan<byte> bytes = containerBytes.AsSpan();

        int version = BytesConvertExtensions.IntFromBytes(bytes[..IntBytesCount]);
        int typeBytesCount = BytesConvertExtensions.IntFromBytes(bytes.Slice(IntBytesCount, IntBytesCount));

        int typeStartIndex = IntBytesCount * 2;
        string typeKey = Encoding.UTF8.GetString(bytes.Slice(typeStartIndex, typeBytesCount));
        if (!TypesByKey.TryGetValue(typeKey, out var type))
            throw new VersionMismatchException($"Unknown cache metadata type '{typeKey}'.");

        int plainBytesStartIndex = typeStartIndex + typeBytesCount;
        byte[] plainBytes = bytes[plainBytesStartIndex..].ToArray();

        var metadataContainer = new DtoMetadataContainer
        {
            Version = version,
            Type = type,
            Bytes = plainBytes,
        };

        return metadataContainer;
    }
}
