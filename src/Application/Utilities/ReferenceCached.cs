using System.Runtime.CompilerServices;

namespace MultiMessengerAnalytics.Application.Utilities;

/// <summary>A value kept until it is asked for with other sources. An object compares by reference — an analysis is a
/// record, whose value equality would walk every field — a value or a string by value, and a tuple part by part.</summary>
public sealed class ReferenceCached<TSources, TValue>
{
    private (TSources Sources, TValue Value)? _cached;

    public TValue Get(TSources sources, Func<TSources, TValue> build)
    {
        if (_cached is { } cached && Same(cached.Sources, sources))
            return cached.Value;

        var value = build(sources);
        _cached = (sources, value);
        return value;
    }

    private static bool Same(object? first, object? second) =>
        first is ITuple firstParts && second is ITuple secondParts
            ? firstParts.Length == secondParts.Length
              && Enumerable.Range(0, firstParts.Length).All(index => Same(firstParts[index], secondParts[index]))
            : ReferenceEquals(first, second) || first is ValueType or string && first.Equals(second);
}
