using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class CoverSlideComponent : WrappedSlideComponentBase
{
    protected static readonly IReadOnlyList<string> MonthInitials =
        CalendarNames.ShortMonths.Select(month => month[..1]).ToList();

    private bool IsGroup => Slide.Data.Kind == DialogKind.Group;

    protected IReadOnlyList<WrappedSeries> Months =>
        [new WrappedSeries(Slide.Data.RecipientName, IsGroup ? WrappedColors.Group : WrappedColors.Owner, Slide.Data.MonthlyMessages)];
}
