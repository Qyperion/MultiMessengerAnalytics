using System.Globalization;

namespace MultiMessengerAnalytics.UnitTests.TestSupport;

internal sealed class CultureScope : IDisposable
{
    private readonly CultureInfo _original = CultureInfo.CurrentCulture;

    private CultureScope(CultureInfo culture) => CultureInfo.CurrentCulture = culture;

    public static CultureScope Invariant() => new(CultureInfo.InvariantCulture);

    public static CultureScope Use(string name) => new(CultureInfo.GetCultureInfo(name));

    public static CultureScope Use(CultureInfo culture) => new(culture);

    public void Dispose() => CultureInfo.CurrentCulture = _original;
}
