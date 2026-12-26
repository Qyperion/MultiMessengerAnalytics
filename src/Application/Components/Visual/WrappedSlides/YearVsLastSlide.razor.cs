using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Utilities;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class YearVsLastSlideComponent : WrappedSlideComponentBase
{
    // The planner gives this slide only to a year with a year before it to compare with.
    private WrappedPreviousYear PreviousYear => Slide.Data.PreviousYear!;

    protected WrappedYearLine Current => WrappedYearLine.Of(
        $"{Slide.Data.Year.ToString(CultureInfo.InvariantCulture)} · {NumberFormat.Integer(Slide.Data.TotalMessages)}",
        WrappedColors.Peak,
        Slide.Data.MonthlyMessages,
        coveredFrom: null,
        Slide.Data.CoveredTo);

    protected WrappedYearLine Previous => WrappedYearLine.Of(
        $"{PreviousYear.Year.ToString(CultureInfo.InvariantCulture)} · {NumberFormat.Integer(PreviousYear.Messages)}",
        WrappedColors.Faint,
        PreviousYear.MonthlyMessages,
        PreviousYear.CoveredFrom,
        coveredTo: null);
}
