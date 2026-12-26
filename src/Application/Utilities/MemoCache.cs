namespace MultiMessengerAnalytics.Application.Utilities;

/// <summary>A null result is memoized like any other: cached, not recomputed.</summary>
public sealed class MemoCache
{
    private readonly Dictionary<string, object?> _values = [];

    public TValue GetOrCompute<TValue>(string key, Func<TValue> valueFactory)
    {
        if (_values.TryGetValue(key, out var cached))
            return (TValue)cached!;

        var value = valueFactory();
        _values[key] = value;
        return value;
    }

    public void Clear() => _values.Clear();
}
