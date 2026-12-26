using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Visual;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class PeriodMemberColorsTests
{
    [Fact]
    public void UserColorMapKeeping_GivesEveryMemberTheirHistoryColor()
    {
        // Arrange
        var (history, historyColors) = BuildGroupHistory(userCount: 14);
        var vivid = VividMembers(historyColors).Take(4).ToList();
        var period = SliceOf(history, vivid.AsEnumerable().Reverse());

        // Act
        var periodColors = new GroupPresentationContext(period).UserColorMapKeeping(historyColors);

        // Assert
        foreach (var memberId in vivid)
            periodColors[memberId].Should().Be(historyColors[memberId]);
    }

    [Fact]
    public void UserColorMapKeeping_GivesAMemberFoldedInTheHistory_AColorNoMemberOfThePeriodHolds()
    {
        // Arrange
        var (history, historyColors) = BuildGroupHistory(userCount: 14);
        var folded = historyColors.First(entry => entry.Value == UserColorsPalette.Others).Key;
        var vivid = VividMembers(historyColors).Take(3).ToList();
        var period = SliceOf(history, [folded, .. vivid]);

        // Act
        var periodColors = new GroupPresentationContext(period).UserColorMapKeeping(historyColors);

        // Assert
        periodColors[folded].Should().NotBe(UserColorsPalette.Others);
        vivid.Select(memberId => historyColors[memberId]).Should().NotContain(periodColors[folded]);
        periodColors.Values.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void UserColorMapKeeping_LeavesWhoIsAbsentFromThePeriodTheirHistoryColor_UnlessItWasLent()
    {
        // Arrange
        var (history, historyColors) = BuildGroupHistory(userCount: 14);
        var folded = historyColors.First(entry => entry.Value == UserColorsPalette.Others).Key;
        var vivid = VividMembers(historyColors).ToList();
        var period = SliceOf(history, [folded, .. vivid.Take(3)]);

        // Act
        var periodColors = new GroupPresentationContext(period).UserColorMapKeeping(historyColors);

        // Assert
        var lentBy = vivid.Single(memberId => historyColors[memberId] == periodColors[folded]);
        UserColorsPalette.MemberColor(periodColors, lentBy).Should().Be(UserColorsPalette.Others);
        foreach (var memberId in vivid.Skip(3).Where(memberId => memberId != lentBy))
            periodColors[memberId].Should().Be(historyColors[memberId]);
    }

    [Fact]
    public void UserColorMapKeeping_InAPrivatePeriodWithOneAuthor_KeepsTheirHistoryColor()
    {
        // Arrange
        var (messages, users) = CharacterizationDialog.Build();
        var history = Analyses.PrivateChat("p", "Private", messages, users);
        var historyColors = new GroupPresentationContext(history).UserColorMap;
        var period = Analyses.PrivateChat("p", "Private",
            messages.Where(message => message.FromId == CharacterizationDialog.BobId).ToList(), users);

        // Act
        var periodColors = new GroupPresentationContext(period).UserColorMapKeeping(historyColors);

        // Assert
        periodColors[CharacterizationDialog.BobId].Should().Be(UserColorsPalette.Secondary);
    }

    [Fact]
    public void Tab_AdoptsThePageColors_OnlyForTheAnalysisTheyWereBuiltFor()
    {
        // Arrange
        var (history, _) = BuildGroupHistory(userCount: 6);
        var pageMap = history.Users.ToDictionary(user => user.Id, _ => "#123456");
        var colors = new MemberColors(history, pageMap);
        var (pairMessages, pairUsers) = GroupConversation.Build(2);
        var pair = Analyses.PrivateChat("pair", "Pair", pairMessages, pairUsers);

        // Act
        var onPage = new ColorProbe(history, colors).Colors;
        var nested = new ColorProbe(pair, colors).Colors;

        // Assert
        onPage.Should().BeSameAs(pageMap);
        nested.Values.Should().NotContain("#123456");
    }

    [Fact]
    public void Legend_DrawsThePageColors()
    {
        // Arrange
        var (history, historyColors) = BuildGroupHistory(userCount: 14);
        var vivid = VividMembers(historyColors).Take(4).ToList();
        var period = SliceOf(history, vivid.AsEnumerable().Reverse());
        var periodColors = new GroupPresentationContext(period).UserColorMapKeeping(historyColors);

        // Act
        var (chips, _, _) = MemberColorLegendComponent.BuildLegend(period, periodColors);

        // Assert
        chips.Select(chip => chip.Color).Should().BeEquivalentTo(vivid.Select(memberId => historyColors[memberId]));
    }

    private static (DialogAnalysisResult History, IReadOnlyDictionary<string, string> Colors) BuildGroupHistory(int userCount)
    {
        var history = Analyses.Group(userCount);
        return (history, new GroupPresentationContext(history).UserColorMap);
    }

    private static IEnumerable<string> VividMembers(IReadOnlyDictionary<string, string> colors) =>
        colors.Where(entry => entry.Value != UserColorsPalette.Others).Select(entry => entry.Key).Order(StringComparer.Ordinal);

    // The earlier a member is given, the more they write, so the period's busiest-first order is the given order.
    private static DialogAnalysisResult SliceOf(DialogAnalysisResult history, IEnumerable<string> memberIds)
    {
        var messages = new List<Message>();
        var date = new DateTime(2024, 1, 1, 9, 0, 0);
        var count = 20;
        foreach (var memberId in memberIds.Reverse())
        {
            for (var i = 0; i < count; i++)
            {
                date = date.AddMinutes(7);
                messages.Add(new Message { MessageId = $"{memberId}-{i}", FromId = memberId, Date = date, Text = "hello there" });
            }

            count += 5;
        }

        return new DialogAnalysisResult("g", "Group", messages, history.Users, new StatisticsConfiguration(), DialogKind.Group);
    }

    private sealed class ColorProbe : StatisticsTabBase
    {
        public ColorProbe(DialogAnalysisResult statistics, MemberColors pageColors)
        {
            Statistics = statistics;
            PageMemberColors = pageColors;
        }

        public IReadOnlyDictionary<string, string> Colors => GetUserColorMap();
    }
}
