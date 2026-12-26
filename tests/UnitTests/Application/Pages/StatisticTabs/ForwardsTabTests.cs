using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class ForwardsTabTests
{
    [Fact]
    public void ContentMix_NamesTypesInThePlural_AndWearsEachTypesMediaColor_BusiestFirst()
    {
        // Arrange
        var stats = Forwarded(MediaType.Photo, MediaType.None, MediaType.WebLink, MediaType.None, MediaType.Photo, MediaType.None);

        // Act
        var tab = new ForwardsTab(stats);

        // Assert
        tab.Slices.Select(slice => (slice.Name, slice.Value)).Should().Equal(("Text", 3), ("Photos", 2), ("Link previews", 1));
        tab.Colors.Should().Equal(
            MediaTypeColors.Of(MediaType.None), MediaTypeColors.Of(MediaType.Photo), MediaTypeColors.Of(MediaType.WebLink));
    }

    [Fact]
    public void Kpis_ShareIsOfAllTheChatsMessages_AndMedianAgeComesFromTheDatedForwards()
    {
        // Arrange
        var stats = Chat(
            Own(), Own(), Own(), Own(), Own(), Own(),
            Dated(TimeSpan.FromHours(2)), Dated(TimeSpan.FromHours(4)));

        // Act
        var tab = new ForwardsTab(stats);

        // Assert
        tab.Share.Should().Be(NumberFormat.Percent(0.25));
        tab.Age.Should().Be("3h");
    }

    [Fact]
    public void MedianAge_IsLeftOut_WhenNoForwardCarriesAnOriginalDate()
    {
        // Arrange
        var stats = Forwarded(MediaType.None, MediaType.Photo);

        // Act
        var tab = new ForwardsTab(stats);

        // Assert
        tab.Age.Should().BeNull();
    }

    [Fact]
    public void Note_SaysTheOriginalDatesAreMissing_OnlyWhenTheProviderCannotTellThem()
    {
        // Arrange
        var stats = Forwarded(MediaType.None, MediaType.Photo);

        // Act
        var live = new ForwardsTab(stats, ProviderSets.AllData);
        var export = new ForwardsTab(stats, ProviderData.Forwards | ProviderData.ForwardSources);
        var markOnly = new ForwardsTab(stats, ProviderData.Forwards);

        // Assert
        live.DatesNote.Should().BeNull();
        export.DatesNote.Should().Be(ProviderSets.NoteFor(ProviderData.ForwardDates));
        markOnly.DatesNote.Should().Be(ProviderSets.NoteFor(ProviderData.ForwardSources | ProviderData.ForwardDates));
        markOnly.TellsSources.Should().BeFalse();
    }

    [Fact]
    public void SourceTreemap_HasATilePerRowOfTheSourcesTable()
    {
        // Arrange
        var stats = Chat(FromSource("News"), FromSource("News"), FromSource("Blog"), FromSource("Feed"));

        // Act
        var tab = new ForwardsTab(stats);

        // Assert
        tab.Tiles.Should().Equal(tab.Rows.Select(row => new TreemapTile(row.Name, row.Count)));
        tab.Tiles.Select(tile => tile.Name).Should().Equal("News", "Blog", "Feed");
    }

    [Fact]
    public void ForwardsByMember_LeaveTheShareOfTheFoldedRestBlank()
    {
        // Arrange — two more people forwarded than the table names, each one message of two.
        int forwarders = GroupPresentationContext.DefaultTopK + 2;
        var users = Enumerable.Range(1, forwarders).Select(index => new User { Id = $"u{index}", FirstName = $"Member {index}" }).ToList();
        var messages = users.SelectMany((user, index) => new[]
        {
            new Message { MessageId = $"{index}-own", FromId = user.Id, Date = Start.AddMinutes(index), Text = "hi" },
            new Message { MessageId = $"{index}-forward", FromId = user.Id, Date = Start.AddHours(1).AddMinutes(index), Text = "look", IsForwarded = true },
        }).ToList();

        // Act
        var breakdown = new ForwardsTab(
            new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group), ProviderSets.AllData).ByMember;

        // Assert
        breakdown.NamedRows.Should().OnlyContain(row => row.Cells[1] == NumberFormat.Percent(0.5));
        breakdown.Rows.Single(row => row.IsOthers).Cells.Should().Equal("2", BreakdownColumn.BlankCell);
    }

    private static Message FromSource(string name) => new()
    {
        Text = "look",
        IsForwarded = true,
        ForwardInfo = new ForwardInfo { SourceName = name, OriginalDate = Start },
    };

    private static readonly DateTime Start = new(2024, 1, 1, 9, 0, 0, DateTimeKind.Utc);

    private static DialogAnalysisResult Forwarded(params MediaType[] types) =>
        Chat([.. types.Select(type => new Message { Text = "look", IsForwarded = true, Media = new Media { Type = type } })]);

    private static Message Own() => new() { Text = "hi" };

    private static Message Dated(TimeSpan age) => new()
    {
        Text = "look",
        IsForwarded = true,
        ForwardInfo = new ForwardInfo { SourceName = "News", OriginalDate = Start.AddDays(1) - age },
    };

    private static DialogAnalysisResult Chat(params Message[] messages)
    {
        var users = new List<User> { new() { Id = "a", FirstName = "A" }, new() { Id = "b", FirstName = "B" } };
        for (int index = 0; index < messages.Length; index++)
        {
            messages[index].MessageId = (index + 1).ToString(CultureInfo.InvariantCulture);
            messages[index].FromId = index % 2 == 0 ? "a" : "b";
            messages[index].Date = messages[index].ForwardInfo is null ? Start.AddMinutes(index) : Start.AddDays(1);
        }

        return new DialogAnalysisResult("p", "Private", [.. messages], users, new StatisticsConfiguration(), DialogKind.Private);
    }

    private sealed class ForwardsTab : ForwardsTabComponent
    {
        public ForwardsTab(DialogAnalysisResult stats, ProviderData? data = null)
        {
            Statistics = stats;
            if (data is not { } provided)
                return;

            Statistics = stats.ToldOnly(provided);
            AppState = ProviderAppState.Telling(provided);
        }

        public string? DatesNote => ForwardsNote;

        public bool TellsSources => TellsForwardSources;

        public IReadOnlyList<ForwardContentViewModel> Slices => ContentMixViewModels;

        public IReadOnlyList<string> Colors => ContentMixOptions.Colors;

        public string Share => ForwardedShareOfMessages;

        public string? Age => MedianAge;

        public GroupBreakdown ByMember => ForwardsBreakdown;

        public IReadOnlyList<TreemapTile> Tiles => SourceTiles;

        public IReadOnlyList<ForwardSourceRow> Rows => VisibleSources;
    }
}
