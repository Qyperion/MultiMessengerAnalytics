using System.Globalization;

namespace MultiMessengerAnalytics.Domain;

public readonly record struct ByteSize(long Bytes) : IComparable<ByteSize>
{
    private const int UnitStep = 1024;

    public static readonly ByteSize Zero = new(0);

    public static implicit operator ByteSize(long bytes) => new(bytes);
    public static implicit operator ByteSize(int bytes) => new(bytes);
    public static explicit operator long(ByteSize size) => size.Bytes;

    public static ByteSize operator +(ByteSize a, ByteSize b) => new(a.Bytes + b.Bytes);
    public static ByteSize operator -(ByteSize a, ByteSize b) => new(a.Bytes - b.Bytes);
    public static ByteSize operator /(ByteSize a, long divisor) => new(a.Bytes / divisor);

    public static bool operator <(ByteSize a, ByteSize b) => a.Bytes < b.Bytes;
    public static bool operator >(ByteSize a, ByteSize b) => a.Bytes > b.Bytes;
    public static bool operator <=(ByteSize a, ByteSize b) => a.Bytes <= b.Bytes;
    public static bool operator >=(ByteSize a, ByteSize b) => a.Bytes >= b.Bytes;

    public int CompareTo(ByteSize other) => Bytes.CompareTo(other.Bytes);

    /// <summary>Kilobytes and up always carry one decimal ("5,0 GB"), so sizes in one column line up.</summary>
    public override string ToString()
    {
        if (Bytes == 0)
            return "0 B";

        string[] suffixes = ["B", "KB", "MB", "GB", "TB", "PB", "EB"];
        double size = Math.Abs((double)Bytes);
        int place = 0;
        // The unit is judged by the rounded size, or one just under a megabyte would read "1024.0 KB".
        while (Rounded(size) >= UnitStep && place < suffixes.Length - 1)
        {
            size /= UnitStep;
            place++;
        }

        string format = place == 0 ? "0" : "0.0";
        return (Math.Sign(Bytes) * Rounded(size)).ToString(format, CultureInfo.CurrentCulture) + " " + suffixes[place];

        static double Rounded(double size) => Math.Round(size, 1, MidpointRounding.ToEven);
    }
}
