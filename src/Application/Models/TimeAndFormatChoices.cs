using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Models;

public sealed class TimeAndFormatChoices
{
    // Weekdays and months stay English, as the interface does.
    private const string NowDayFormat = "dddd, d MMMM yyyy";
    private const string DayFormat = "dddd, d MMMM";

    private readonly TimeZoneInfo _startZone;
    private readonly CultureInfo _circuitCulture;

    public TimeAndFormatChoices(TimeZoneInfo timeZone, string? cultureName, int dayStartHour, CultureInfo circuitCulture)
    {
        _startZone = timeZone;
        _circuitCulture = circuitCulture;
        TimeZoneId = timeZone.Id;
        CultureName = cultureName ?? string.Empty;
        DayStartHour = dayStartHour;

        // Without a chosen format the circuit runs in the system one, so the default option can say which it is.
        var systemDefault = string.IsNullOrEmpty(CultureName)
            ? $"{RegionalFormatOption.SystemDefaultName} — {circuitCulture.DisplayName}"
            : RegionalFormatOption.SystemDefaultName;
        RegionalFormats = [new RegionalFormatOption(systemDefault, string.Empty), .. RegionalFormatOption.All.Skip(1)];
    }

    public IReadOnlyList<RegionalFormatOption> RegionalFormats { get; }

    public string TimeZoneId { get; set; }

    /// <summary><see langword="null"/> where the zones of other periods are not offered: the row is then left out.</summary>
    public ZonePeriodChoices? ZonePeriods { get; init; }

    /// <summary>Empty for the system format.</summary>
    public string CultureName { get; set; }

    public int DayStartHour { get; set; }

    public string? DetectedTimeZoneId { get; set; }

    public bool IsDetectedTimeZone => TimeZoneId == DetectedTimeZoneId;

    public TimeZoneInfo TimeZone => TimeZoneInfo.TryFindSystemTimeZoneById(TimeZoneId, out var zone) ? zone : _startZone;

    public string NowInTimeZone => $"{Time(Now)}, {Now.ToString(NowDayFormat, CultureInfo.InvariantCulture)}";

    public string RegionalFormatPreview => RegionalFormatOption.Preview(PickedCulture);

    public DayStartExample DayStartSample => DayStartExample.For(new DayBoundary(DayStartHour), Now);

    public string DayStartMoment => $"{Time(DayStartSample.Moment)} on {DayText(DayStartSample.Moment)}";

    public string DayStartDay => DayText(DayStartSample.Day);

    private CultureInfo PickedCulture => RegionalFormatOption.Resolve(CultureName, _circuitCulture);

    private string Time(DateTime moment) => moment.ToString("t", PickedCulture);

    private static string DayText(DateTime day) => day.ToString(DayFormat, CultureInfo.InvariantCulture);

    private DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZone);
}
