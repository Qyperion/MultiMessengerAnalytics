using System.Collections.Frozen;
using System.Globalization;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;

public enum HalfDay : byte
{
    None,
    Morning,
    Afternoon,

    /// <summary>A marker the reader does not know: the hour stays as written.</summary>
    Unknown,
}

/// <summary>The words a twelve-hour clock writes beside the hour. A phone writes them as its region does, the language
/// of WhatsApp aside, so they are not in the lists of languages: besides those seen in exports, they are the platform's
/// own data of every culture, which is where a phone takes them from too.</summary>
internal static class HalfDayMarkers
{
    // Seen in exports; "a. m." and "a.m." come down to "am".
    private static readonly string[] SeenMorning = ["am", "上午"];
    private static readonly string[] SeenAfternoon = ["pm", "下午"];

    private static readonly FrozenDictionary<string, HalfDay> ByMarker = Build();

    public static HalfDay Of(string marker) =>
        ByMarker.TryGetValue(Normalize(marker), out var halfDay) ? halfDay : HalfDay.Unknown;

    public static bool IsKnown(string marker) => ByMarker.ContainsKey(Normalize(marker));

    // Case, dots and spaces vary between regions writing the same marker.
    private static string Normalize(string marker) => string.Concat(marker
        .Where(character => character is not ('.' or ' ' or '\u00A0' or '\u202F'))
        .Select(character => char.ToLowerInvariant(character)));

    private static FrozenDictionary<string, HalfDay> Build()
    {
        var byMarker = new Dictionary<string, HalfDay>(StringComparer.Ordinal);
        var ambiguous = new HashSet<string>(StringComparer.Ordinal);
        void Add(string marker, HalfDay halfDay)
        {
            var normalized = Normalize(marker);
            if (normalized.Length == 0 || normalized.Any(char.IsDigit))
                return;

            if (byMarker.TryGetValue(normalized, out var known) && known != halfDay)
                ambiguous.Add(normalized);
            else
                byMarker[normalized] = halfDay;
        }

        foreach (var culture in CultureInfo.GetCultures(CultureTypes.AllCultures))
        {
            Add(culture.DateTimeFormat.AMDesignator, HalfDay.Morning);
            Add(culture.DateTimeFormat.PMDesignator, HalfDay.Afternoon);
        }

        foreach (var marker in ambiguous)
            byMarker.Remove(marker);

        foreach (var marker in SeenMorning)
            byMarker[Normalize(marker)] = HalfDay.Morning;

        foreach (var marker in SeenAfternoon)
            byMarker[Normalize(marker)] = HalfDay.Afternoon;

        return byMarker.ToFrozenDictionary(StringComparer.Ordinal);
    }
}
