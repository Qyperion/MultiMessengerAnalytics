using ApexCharts;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

public class GlobalRelationshipsStyleLanguageTabComponent : GlobalRelationshipsTabBase
{
    // Public so ApexChart's TItem resolves in the generated Razor class.
    public sealed record LanguageSlice(string Language, double Share);

    protected ChatLeague StyleMirroringLeague => View.StyleMirroringLeague;
    protected bool HasStyleMirroring => View.HasStyleMirroring;

    /// <summary>Whether the league floor leaves out chats that hold the text messages both sides need.</summary>
    protected bool LeagueFloorCutsStyleMirroring => View.LeagueFloor > 2 * StatisticsConstants.Stylometry.MinTextMessagesPerSide;

    protected static int StyleDimensionsCount => Enum.GetValues<StyleDimension>().Length;

    protected static string VocabularyEndRowsInWords => NumberFormat.InWords(GlobalRelationshipsView.VocabularyEndRows);

    protected bool HasVocabularyRichness => !IsGroup && View.HasVocabularyRichness;
    protected IReadOnlyList<VocabularyRichnessRow> MyRichestVocabulary => View.MyRichestVocabulary;
    protected IReadOnlyList<VocabularyRichnessRow> PartnersRichestVocabulary => View.PartnersRichestVocabulary;

    protected bool HasLanguageMap => View.HasLanguageMap;
    protected IReadOnlyList<LanguageMapRow> LanguageMap => View.LanguageMap;

    protected bool HasGlobalLanguageSplit => View.HasGlobalLanguageSplit;

    protected IReadOnlyList<LanguageSlice> LanguageSplitSlices => GetOrCompute(nameof(LanguageSplitSlices), () =>
        (IReadOnlyList<LanguageSlice>)[.. View.GlobalLanguageSplit.Select(slice => new LanguageSlice(slice.Language, slice.Share))]);

    protected ApexChartOptions<LanguageSlice> LanguageSplitOptions => GetOrCompute(nameof(LanguageSplitOptions), () =>
        CreateCircularChartOptions<LanguageSlice>(
            colors: [.. LanguageSplitSlices.Select((slice, index) =>
                slice.Language == DetectedLanguageRows.OtherName ? UserColorsPalette.Others : UserColorsPalette.ColorAt(index))]));

    protected static string FormatLanguageMix(IReadOnlyList<DetectedLang> languages) =>
        string.Join(" · ", languages.Select(language => $"{language.Language} {NumberFormat.Percent(language.Fraction)}"));
}
