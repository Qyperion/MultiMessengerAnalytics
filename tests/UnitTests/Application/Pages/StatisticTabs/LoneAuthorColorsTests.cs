using ApexCharts;

using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Services.Statistics;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Reflection;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

/// <summary>A period in which only the owner's partner wrote: they keep the color they have in the whole history.</summary>
public class LoneAuthorColorsTests
{
    private const BindingFlags MemberFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private const string OwnerId = "me";
    private const string PartnerId = "lea";

    [Fact]
    public void Overview_DrawsThePartnerInTheirOwnColor()
    {
        // Arrange
        var tab = Shown<CountStatisticsTabComponent>();

        // Act
        string[] first =
        [
            ColorsOf<UserMessagesStatistics>(tab, "RatioMessagesDonutOptions")[0],
            ColorsOf<UserMessagesStatistics>(tab, "RatioCharsDonutOptions")[0],
            ColorsOf<ChartPoint>(tab, "MessagesDistributionByCountOptions")[0],
            ColorsOf<ChartPoint>(tab, "MessagesDistributionByPercentOptions")[0],
            GetMember<IReadOnlyList<AverageLengthEntry>>(tab, "AverageMessageLengths")[0].Color,
        ];

        // Assert
        first.Should().OnlyContain(color => color == UserColorsPalette.Secondary);
    }

    [Fact]
    public void Volume_DrawsTheOnlyLineInThePartnersColor()
    {
        // Arrange
        var tab = Shown<VolumeTrendsTabComponent>();

        // Act
        var first = new[] { "MessagesOptions", "CharsOptions", "CumulativeOptions" }.Select(name => ColorsOf<ChartPoint>(tab, name)[0]);

        // Assert
        first.Should().OnlyContain(color => color == UserColorsPalette.Secondary);
    }

    [Theory]
    [InlineData(typeof(CallStatisticsTabComponent), "DurationDistributionOptions")]
    [InlineData(typeof(MediaStatisticsTabComponent), "ComparisonChartOptions")]
    [InlineData(typeof(StyleTrendsTabComponent), "StyleChartOptions")]
    [InlineData(typeof(WordComparisonTabComponent), "LengthDistributionOptions")]
    [InlineData(typeof(WritingAnalysisTabComponent), "FingerprintChartOptions")]
    public void AChartOfThePartnerAlone_WearsTheirColorOnly(Type tabType, string optionsName)
    {
        // Arrange
        var tab = Shown((StatisticsTabBase)Activator.CreateInstance(tabType)!);

        // Act
        dynamic options = GetMember<object>(tab, optionsName);

        // Assert
        ((IEnumerable<string>)options.Colors).Should().Equal(UserColorsPalette.Secondary);
    }

    [Fact]
    public void Fingerprint_WithoutTheOwnersPunctuation_StillDrawsThePartnerInTheirOwnColor()
    {
        // Arrange — the owner writes in the period too, yet without a punctuation mark.
        var tab = Shown(new WritingAnalysisTabComponent(), ownersLine: "fine");

        // Act
        var colors = ColorsOf<PunctuationFingerprintViewModel>(tab, "FingerprintChartOptions");

        // Assert
        colors.Should().Equal(UserColorsPalette.Secondary);
    }

    private static TTab Shown<TTab>() where TTab : StatisticsTabBase, new() => Shown(new TTab());

    private static TTab Shown<TTab>(TTab tab, string? ownersLine = null) where TTab : StatisticsTabBase
    {
        var history = History(ownersLine);
        var bounds = new PeriodBounds(new DateTime(2024, 1, 1), new DateTime(2025, 1, 1));
        var period = PeriodSliceService.BuildPeriodSlice(history, bounds, StatisticsSettings.Default)!;
        var historyColors = new GroupPresentationContext(history).UserColorMap;

        TestCircuit.Inject(tab);
        SetParameter(tab, nameof(StatisticsTabBase.Statistics), period);
        SetParameter(
            tab, nameof(StatisticsTabBase.PageMemberColors),
            new MemberColors(period, new GroupPresentationContext(period).UserColorMapKeeping(historyColors)));
        typeof(ComponentBase).GetMethod("OnParametersSet", MemberFlags)!.Invoke(tab, null);
        return tab;
    }

    /// <summary>Both write in 2023; in 2024 the partner does, and the owner only when given a line.</summary>
    private static DialogAnalysisResult History(string? ownersLine)
    {
        var start = new DateTime(2023, 3, 6, 9, 0, 0);
        List<Message> messages =
        [
            TestMessages.Text("1", OwnerId, start, "Hello, how are you?"),
            TestMessages.Text("2", PartnerId, start.AddMinutes(5), "Fine, thank you!"),
        ];
        messages.AddRange(Enumerable.Range(0, 12).Select(index =>
            TestMessages.Text($"{index + 3}", PartnerId, start.AddYears(1).AddDays(index * 9), "Well... shall we meet, or not?")));
        if (ownersLine is not null)
            messages.Add(TestMessages.Text("99", OwnerId, start.AddYears(1).AddDays(200), ownersLine));

        User[] users = [new() { Id = OwnerId, FirstName = "Mira" }, new() { Id = PartnerId, FirstName = "Lea" }];
        return new DialogAnalysisResult(
            "p", "Lea", messages, users, new StatisticsConfiguration(), DialogKind.Private, participantOrder: [OwnerId, PartnerId]);
    }

    private static List<string> ColorsOf<TItem>(StatisticsTabBase tab, string optionsName) where TItem : class =>
        GetMember<ApexChartOptions<TItem>>(tab, optionsName).Colors;

    private static void SetParameter(StatisticsTabBase tab, string name, object value) =>
        typeof(StatisticsTabBase).GetProperty(name)!.SetValue(tab, value);

    private static T GetMember<T>(StatisticsTabBase tab, string name)
    {
        for (var type = tab.GetType(); type is not null; type = type.BaseType)
        {
            if (type.GetProperty(name, MemberFlags) is { } property)
                return (T)property.GetValue(tab)!;
            if (type.GetField(name, MemberFlags) is { } field)
                return (T)field.GetValue(tab)!;
        }

        throw new ArgumentException($"{tab.GetType().Name} has no member {name}.", nameof(name));
    }
}
