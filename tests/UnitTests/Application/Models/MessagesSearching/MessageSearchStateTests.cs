using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Models.MessagesSearching;
using MultiMessengerAnalytics.Domain.MessagesSearching.Models;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.MessagesSearching;

public class MessageSearchStateTests
{
    private const int PageSize = 10;
    private static readonly DateTime Start = new(2023, 1, 17, 10, 0, 0);

    private static readonly Message[] Messages =
    [
        new() { MessageId = "1", Date = Start, Text = "hit one" },
        new() { MessageId = "2", Date = Start.AddMinutes(1), Text = "hit two" },
        new() { MessageId = "3", Date = Start.AddMinutes(2), Media = new Media { Type = MediaType.Photo } },
    ];

    [Fact]
    public void SelectedMediaTypes_FilterBothForms_SkippingNamesThatAreNoMediaType()
    {
        // Arrange
        var state = NewState();

        // Act
        state.SelectedMediaTypes = [nameof(MediaType.Photo), "Hologram", nameof(MediaType.Video)];

        // Assert
        state.TextSearchOptions.ContainMediaTypes.Should().Equal(MediaType.Photo, MediaType.Video);
        state.MediaSearchOptions.ContainMediaTypes.Should().Equal(MediaType.Photo, MediaType.Video);
    }

    [Fact]
    public void ResetFor_TheAnalysisAlreadySearched_KeepsTheSearch()
    {
        // Arrange
        var state = NewState();
        var analysis = new object();
        state.ResetFor(analysis);
        state.TextSearchOptions.Text = "hit";
        state.RunText(Messages, ToView);

        // Act
        var startedOver = state.ResetFor(analysis);

        // Assert
        startedOver.Should().BeFalse();
        state.TextSearchOptions.Text.Should().Be("hit");
        state.TextResults.Total.Should().Be(2);
    }

    [Fact]
    public void ResetFor_AnotherAnalysis_StartsOver()
    {
        // Arrange
        var state = NewState();
        state.ResetFor(new object());
        state.TextSearchOptions.Text = "hit";
        state.RunText(Messages, ToView);
        state.ShowTextContext(state.TextResults.Page[0]);
        state.SelectedMediaTypes = [nameof(MediaType.Photo)];

        // Act
        var startedOver = state.ResetFor(new object());

        // Assert
        startedOver.Should().BeTrue();
        state.TextSearchOptions.Text.Should().BeEmpty();
        state.SelectedMediaTypes.Should().BeEmpty();
        state.TextResults.Performed.Should().BeFalse();
        state.ContextPanel.Target.Should().BeNull();
    }

    [Fact]
    public void ResetText_ClearsTheTextSearchAndThePickedTypes_AndKeepsTheMediaHits()
    {
        // Arrange
        var state = NewState();
        state.RunMedia(Messages, ToView);
        state.TextSearchOptions.Text = "hit";
        state.SelectedMediaTypes = [nameof(MediaType.Photo)];
        state.RunText(Messages, ToView);

        // Act
        state.ResetText();

        // Assert
        state.TextSearchOptions.Text.Should().BeEmpty();
        state.TextResults.Performed.Should().BeFalse();
        state.MediaSearchOptions.ContainMediaTypes.Should().BeEmpty();
        state.MediaResults.Total.Should().Be(1);
    }

    [Fact]
    public void RunText_AnInvalidRegex_ClearsTheResults_AndSaysWhatIsWrong()
    {
        // Arrange
        var state = NewState();
        state.TextSearchOptions.Text = "hit";
        state.RunText(Messages, ToView);
        state.TextSearchOptions.Text = "(hit";
        state.TextSearchOptions.UseRegularExpressions = true;

        // Act
        var problem = state.RunText(Messages, ToView);

        // Assert
        problem.Should().NotBeNull();
        state.TextResults.Performed.Should().BeFalse();
    }

    [Fact]
    public void RunText_ClosesThePanelOverThePreviousHits()
    {
        // Arrange
        var state = NewState();
        state.TextSearchOptions.Text = "hit";
        state.RunText(Messages, ToView);
        state.ShowTextContext(state.TextResults.Page[0]);

        // Act
        var problem = state.RunText(Messages, ToView);

        // Assert
        problem.Should().BeNull();
        state.ContextPanel.Target.Should().BeNull();
        state.TextResults.Total.Should().Be(2);
    }

    [Fact]
    public void RunText_RemembersTheDaysItRanOver_ThoughThePickerChangesAfter()
    {
        // Arrange
        var state = NewState();
        state.TextSearchOptions.DateRange = [new DateTime(2023, 1, 1), new DateTime(2023, 1, 31)];
        state.RunText(Messages, ToView);

        // Act
        state.TextSearchOptions.DateRange = null;

        // Assert
        state.TextResults.Days.Should().Be(new SearchedDays(new DateOnly(2023, 1, 1), new DateOnly(2023, 1, 31)));
    }

    [Fact]
    public void RunTextWithin_PutsTheDaysIntoTheForm_AndKeepsTheRestOfTheSearch()
    {
        // Arrange
        var state = NewState();
        Message[] messages = [.. Messages, new() { MessageId = "4", Date = Start.AddMonths(1), Text = "hit three" }];
        state.TextSearchOptions.Text = "hit";
        state.RunText(messages, ToView);
        var january = new SearchedDays(new DateOnly(2023, 1, 1), new DateOnly(2023, 1, 31));

        // Act
        var problem = state.RunTextWithin(january, messages, ToView);

        // Assert
        problem.Should().BeNull();
        state.TextSearchOptions.DateRange.Should().Equal(new DateTime(2023, 1, 1), new DateTime(2023, 1, 31));
        state.TextSearchOptions.Text.Should().Be("hit");
        state.TextResults.Hits.Select(hit => hit.Source.MessageId).Should().Equal("1", "2");
        state.TextResults.Days.Should().Be(january);
    }

    [Fact]
    public void TextDateRangeRevision_GrowsOnlyWhenTheDaysComeFromOutsideTheForm()
    {
        // Arrange
        var state = NewState();
        var january = new SearchedDays(new DateOnly(2023, 1, 1), new DateOnly(2023, 1, 31));

        // Act
        state.RunText(Messages, ToView);
        var afterSearch = state.TextDateRangeRevision;
        state.RunTextWithin(january, Messages, ToView);
        var afterMonth = state.TextDateRangeRevision;
        state.ResetText();
        state.RunText(Messages, ToView);

        // Assert
        afterSearch.Should().Be(0);
        afterMonth.Should().Be(1);
        state.TextDateRangeRevision.Should().Be(1);
    }

    private static MessageSearchState NewState() => new(PageSize, message => message.Source.MessageId);

    private static MessageViewModel ToView(MessageWithHighlightings hit) => new(hit.Message, null, hit.TextSegments);
}
