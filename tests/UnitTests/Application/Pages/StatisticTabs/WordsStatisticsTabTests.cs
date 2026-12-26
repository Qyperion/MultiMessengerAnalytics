using AwesomeAssertions;

using BlazorECharts.Options;
using BlazorECharts.WordCloud;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;
using System.Reflection;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class WordsStatisticsTabTests
{
    private const BindingFlags MemberFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    [Fact]
    public async Task EveryVocabularyBlock_FollowsTheSelectedMember()
    {
        // Arrange
        string grin = char.ConvertFromUtf32(0x1F600);
        string party = char.ConvertFromUtf32(0x1F389);
        var stats = PrivateDialog($"завтра {grin} !!! #alpha", $"привет {party} ??? #omega");
        var tab = TestCircuit.Inject(new WordsStatisticsTabComponent());
        await DriveAsync(tab, stats);
        CloudWords(tab).Should().Contain("привет");

        // Act
        SetMember(tab, "SelectedUser", "1");

        // Assert
        CloudWords(tab).Should().Contain("завтра").And.NotContain("привет");
        MostUsedWords(tab).Should().Contain("завтра").And.NotContain("привет");
        GetMember<IReadOnlyList<SymbolElement>>(tab, "TopChars").Select(symbol => symbol.Symbol)
            .Should().Contain("!").And.NotContain("?");
        GetMember<IReadOnlyList<EmojiElement>>(tab, "TopEmojis").Select(emoji => emoji.Emoji).Should().Equal(grin);
        GetMember<IReadOnlyList<HashtagElement>>(tab, "TopHashtags").Select(hashtag => hashtag.Hashtag).Should().Equal("alpha");
    }

    [Fact]
    public async Task WordCloud_FiltersShortWordsBeforeTakingTheRankedLimit()
    {
        // Arrange
        var stats = PrivateDialog("zebra ox ox ox amber", "zebra amber bronze cedar");
        var tab = TestCircuit.Inject(new WordsStatisticsTabComponent());
        var settings = GetMember<WordCloudSettings>(tab, "CloudSettings");
        settings.MinWordLength = 3;
        settings.DisplayedWordsCount = 2;

        // Act
        await DriveAsync(tab, stats);

        // Assert
        CloudWords(tab).Should().Equal("amber", "zebra");
    }

    [Fact]
    public async Task WordCloud_FollowsAToolbarChange()
    {
        // Arrange
        var stats = PrivateDialog("zebra amber amber", "zebra bronze cedar");
        var tab = TestCircuit.Inject(new WordsStatisticsTabComponent());
        await DriveAsync(tab, stats);
        CloudWords(tab).Should().Contain("amber");

        // Act
        GetMember<WordCloudSettings>(tab, "CloudSettings").MinWordLength = 6;

        // Assert
        CloudWords(tab).Should().Equal("bronze");
    }

    [Fact]
    public async Task MemberWithoutText_GetsOneLineInsteadOfTheBlocks()
    {
        // Arrange
        var messages = Enumerable.Range(0, 6)
            .Select(i => new Message
            {
                FromId = i % 2 == 0 ? "1" : "2",
                Text = i % 2 == 0 ? "завтра" : null,
                MessageId = i.ToString(CultureInfo.InvariantCulture),
                Date = new DateTime(2021, 1, 1).AddDays(i),
            })
            .ToList();
        var stats = Analyses.PrivateChat("d", "d", messages, MessagesBuilder.Authors());
        var tab = TestCircuit.Inject(new WordsStatisticsTabComponent());
        await DriveAsync(tab, stats);

        // Act
        SetMember(tab, "SelectedUser", "2");

        // Assert
        GetMember<bool>(tab, "SelectedScopeHasText").Should().BeFalse();
        GetMember<string>(tab, "NoTextLine").Should().Be("Ddd Ccc wrote no text messages in this chat.");
        SetMember(tab, "SelectedUser", "1");
        GetMember<bool>(tab, "SelectedScopeHasText").Should().BeTrue();
    }

    [Fact]
    public async Task WordRankings_LeaveCommonWordsOut_ByDefault()
    {
        // Arrange
        var stats = CommonWordsDialog();
        var tab = TestCircuit.Inject(new WordsStatisticsTabComponent());

        // Act
        await DriveAsync(tab, stats);

        // Assert
        CloudWords(tab).Should().BeEquivalentTo("завтра", "привет");
        MostUsedWords(tab).Should().BeEquivalentTo("завтра", "привет");
        stats.UsersStatistics.SelectMany(user => user.WordsStatistics.WordsCounts).Select(word => word.Word)
            .Should().Contain(["чтобы", "2024", "5"]);
    }

    [Fact]
    public async Task WordRankings_KeepCommonWords_WhenTheUserShowsThem()
    {
        // Arrange
        var stats = CommonWordsDialog();
        var appState = new ScopedAppState { Settings = UserSettings.ShowCommonWords };
        var tab = TestCircuit.Inject(new WordsStatisticsTabComponent(), appState);

        // Act
        await DriveAsync(tab, stats);

        // Assert
        CloudWords(tab).Should().BeEquivalentTo("завтра", "привет", "чтобы", "это", "2024");
        MostUsedWords(tab).Should().Contain(["2024", "5"]);
    }

    private static DialogAnalysisResult CommonWordsDialog() => PrivateDialog("чтобы завтра 2024", "это привет 5");

    private static DialogAnalysisResult PrivateDialog(string firstUserText, string secondUserText)
    {
        var messages = Enumerable.Range(0, 10)
            .Select(i => new Message
            {
                FromId = i % 2 == 0 ? "1" : "2",
                Text = i % 2 == 0 ? firstUserText : secondUserText,
                MessageId = i.ToString(CultureInfo.InvariantCulture),
                Date = new DateTime(2021, 1, 1).AddDays(i),
            })
            .ToList();
        return Analyses.PrivateChat("d", "d", messages, MessagesBuilder.Authors());
    }

    private static IEnumerable<string> CloudWords(WordsStatisticsTabComponent tab)
    {
        var option = (ChartOptions)typeof(WordsStatisticsTabComponent)
            .GetProperty("WordCloudOption", MemberFlags)!.GetValue(tab)!;
        var cloud = (WordCloudSeriesOption)option.Series!.Value.Items.Single();
        return (cloud.Data ?? []).Select(word => word.Name).OfType<string>();
    }

    private static IEnumerable<string> MostUsedWords(WordsStatisticsTabComponent tab) =>
        ((List<Dictionary<int, WordElement>>)typeof(WordsStatisticsTabComponent)
            .GetProperty("WordStatRows", MemberFlags)!.GetValue(tab)!)
        .SelectMany(row => row.Values)
        .Select(word => word.Word);

    private static T GetMember<T>(WordsStatisticsTabComponent tab, string name) =>
        (T)typeof(WordsStatisticsTabComponent).GetProperty(name, MemberFlags)!.GetValue(tab)!;

    private static void SetMember(WordsStatisticsTabComponent tab, string name, object value) =>
        typeof(WordsStatisticsTabComponent).GetProperty(name, MemberFlags)!.SetValue(tab, value);

    private static async Task DriveAsync(StatisticsTabBase tab, DialogAnalysisResult stats)
    {
        typeof(StatisticsTabBase).GetProperty(nameof(StatisticsTabBase.Statistics))!.SetValue(tab, stats);
        typeof(ComponentBase).GetMethod("OnParametersSet", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(tab, null);
        await (Task)typeof(ComponentBase)
            .GetMethod("OnParametersSetAsync", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(tab, null)!;
    }
}
