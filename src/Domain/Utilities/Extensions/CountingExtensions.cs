using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace MultiMessengerAnalytics.Domain.Utilities.Extensions;

public static class CountingExtensions
{
    extension<TKey, TCount>(Dictionary<TKey, TCount> counts)
        where TKey : notnull
        where TCount : struct, INumber<TCount>
    {
        public void Increment(TKey key) =>
            CollectionsMarshal.GetValueRefOrAddDefault(counts, key, out _)++;

        public void Increment(TKey key, TCount by) =>
            CollectionsMarshal.GetValueRefOrAddDefault(counts, key, out _) += by;

        public void IncrementIfPresent(TKey key)
        {
            ref var count = ref CollectionsMarshal.GetValueRefOrNullRef(counts, key);
            if (!Unsafe.IsNullRef(ref count))
                count++;
        }
    }
}
