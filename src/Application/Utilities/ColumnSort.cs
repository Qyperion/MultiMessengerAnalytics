namespace MultiMessengerAnalytics.Application.Utilities;

public static class ColumnSort
{
    /// <summary>A count not known yet sorts after every known one, ascending.</summary>
    public static int NullsLast(int? first, int? second) => (first ?? int.MaxValue).CompareTo(second ?? int.MaxValue);

    /// <summary>Strings of digits, such as ids and phone numbers, in the order of their numbers: a shorter one first,
    /// equal lengths ordinally.</summary>
    public static int Numerically(string first, string second) => first.Length == second.Length
        ? string.CompareOrdinal(first, second)
        : first.Length.CompareTo(second.Length);
}
