using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.E2ETests.Invariants;

using System.Globalization;

using Xunit;

using static Microsoft.Playwright.Assertions;

namespace MultiMessengerAnalytics.E2ETests.Walk;

public class PeriodSliceTests(SessionPage<SmallWorldSession> app) : E2ETest(app), IClassFixture<SessionPage<SmallWorldSession>>
{
    /// <summary>A year the rich chat and the large group both span whole.</summary>
    private const int SliceYear = 2024;

    public static TheoryData<string> Subjects => WalkSubjects.WithYears;

    [E2ETheory]
    [MemberData(nameof(Subjects))]
    public async Task AYearsSlice_HoldsTheInvariantsOnEveryTab_AndEveryTabKeepsTheYear(string subject)
    {
        // Arrange
        var check = new PageCheck(App, $"period:{subject}");
        var walk = new TabWalk(Page, check);
        var year = SliceYear.ToString(CultureInfo.InvariantCulture);
        var route = WalkSubjects.StatisticsRoute(WalkSubjects.ChatOf(WalkSubjects.SmallWorld, subject));

        // Act
        await check.RunAsync(
            async () =>
            {
                await BlazorCircuit.OpenAsync(Page, $"{route}?period={year}");
                await Expect(Page.Locator(".period-filter__presets .ant-btn-primary")).ToHaveTextAsync(year);
                foreach (var tab in await walk.EveryTabAsync($"{subject} in {year}", withSwitches: false))
                {
                    if (!tab.Address.Contains($"period={year}", StringComparison.Ordinal))
                        check.Record(new Violation(Invariant.Address, $"{subject} in {year} › {tab.Name}", $"{tab.Address} lost the period"));
                }
            },
            () => walk.Where);

        // Assert
        check.AssertClean();
    }
}
