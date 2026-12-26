using System.Globalization;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

/// <summary>The UI keys per-user dictionaries and chart series by name, and accounts may share one.</summary>
public sealed class UniqueDisplayNames
{
    private readonly HashSet<string> _taken = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _lastNumberByName = new(StringComparer.Ordinal);

    public string Claim(string name)
    {
        if (_taken.Add(name))
            return name;

        var number = _lastNumberByName.GetValueOrDefault(name, 1);
        string numbered;
        do
            numbered = $"{name} {++number}";
        while (!_taken.Add(numbered));

        _lastNumberByName[name] = number;
        return numbered;
    }

    /// <summary>Whether <paramref name="claimed"/> is <paramref name="name"/> with a number <see cref="Claim"/> gives.</summary>
    public static bool IsNumbered(string claimed, string name) =>
        claimed.StartsWith($"{name} ", StringComparison.Ordinal)
        && int.TryParse(claimed.AsSpan(name.Length + 1), NumberStyles.None, CultureInfo.InvariantCulture, out _);
}
