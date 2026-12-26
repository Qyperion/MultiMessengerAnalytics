using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.MessagesSearching;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.MessagesSearching;

public class MessagesSearchOptionsTests
{
    [Fact]
    public void ToTextMessagesSearchOptions_MapsEveryFilledField()
    {
        // Arrange
        var options = new TextSearchOptions
        {
            DateRange = [new DateTime(2026, 1, 1), new DateTime(2026, 1, 31)],
            FromUsersIds = ["user-1", "user-2"],
            Text = "hello",
            UseRegularExpressions = true,
            IgnoreCase = false,
            MinMessageLength = 5,
            MaxMessageLength = 50,
            ContainMediaTypes = [MediaType.Photo],
        };

        // Act
        var result = options.ToTextMessagesSearchOptions();

        // Assert
        result.FirstDay.Should().Be(new DateOnly(2026, 1, 1));
        result.LastDay.Should().Be(new DateOnly(2026, 1, 31));
        result.FromUsersIds.Should().Equal("user-1", "user-2");
        result.Text.Should().Be("hello");
        result.UseRegularExpressions.Should().BeTrue();
        result.IgnoreCase.Should().BeFalse();
        result.MinMessageLength.Should().Be(5);
        result.MaxMessageLength.Should().Be(50);
        result.ContainMediaTypes.Should().Equal(MediaType.Photo);
    }

    [Fact]
    public void ToTextMessagesSearchOptions_LeavesEmptyFieldsUnfiltered()
    {
        // Arrange — a fresh form; a blank text is no text filter either.
        var options = new TextSearchOptions { Text = "   " };

        // Act
        var result = options.ToTextMessagesSearchOptions();

        // Assert
        result.FirstDay.Should().BeNull();
        result.LastDay.Should().BeNull();
        result.FromUsersIds.Should().BeNullOrEmpty();
        result.Text.Should().BeNull();
        result.MinMessageLength.Should().BeNull();
        result.MaxMessageLength.Should().BeNull();
        result.ContainMediaTypes.Should().BeNullOrEmpty();
    }

    [Fact]
    public void ToDomainOptions_ReadsTheDaysThePickerWroteIntoItsArray()
    {
        // Arrange — the range picker fills the array it was bound to without assigning a new one.
        var range = new DateTime?[] { null, null };
        var options = new MediaSearchOptions { DateRange = range };
        range[0] = new DateTime(2018, 3, 1);
        range[1] = new DateTime(2018, 7, 31);

        // Act
        var result = options.ToMediaMessagesSearchOptions();

        // Assert
        result.FirstDay.Should().Be(new DateOnly(2018, 3, 1));
        result.LastDay.Should().Be(new DateOnly(2018, 7, 31));
    }

    [Fact]
    public void ToDomainOptions_LeavesAHalfSetRangeUnfiltered_OnTheEmptySide()
    {
        // Arrange
        var options = new CallSearchOptions { DateRange = [null, new DateTime(2018, 7, 31)] };

        // Act
        var result = options.ToCallMessagesSearchOptions();

        // Assert
        result.FirstDay.Should().BeNull();
        result.LastDay.Should().Be(new DateOnly(2018, 7, 31));
    }

    [Fact]
    public void ToMediaMessagesSearchOptions_MapsTheSizesThatAreSet()
    {
        // Arrange
        var options = new MediaSearchOptions
        {
            MinMediaSize = 0.3,
            ContainMediaTypes = [MediaType.Audio, MediaType.Video],
        };

        // Act
        var result = options.ToMediaMessagesSearchOptions();

        // Assert
        result.MinMediaSize.Should().Be(314_573);
        result.MaxMediaSize.Should().BeNull();
        result.ContainMediaTypes.Should().Equal(MediaType.Audio, MediaType.Video);
    }

    [Fact]
    public void ToCallMessagesSearchOptions_ParsesSelectedCallTypesAndMapsDurationFilters()
    {
        // Arrange
        var options = new CallSearchOptions
        {
            MaxCallDuration = 90,
            SelectedCallTypes = [nameof(CallType.AudioCall), "not-a-call-type", nameof(CallType.VideoCall)],
        };

        // Act
        var result = options.ToCallMessagesSearchOptions();

        // Assert
        result.MinCallDuration.Should().BeNull();
        result.MaxCallDuration.Should().Be(90 * 60);
        result.ContainCallTypes.Should().Equal(CallType.AudioCall, CallType.VideoCall);
    }

    [Fact]
    public void CallSearchOptions_StartWithNoTypeOrOutcomeFilter()
    {
        // Act
        var result = new CallSearchOptions().ToCallMessagesSearchOptions();

        // Assert
        result.ContainCallTypes.Should().BeEmpty();
        result.ContainOutcomes.Should().BeEmpty();
    }

    [Fact]
    public void DateRange_IsValidWhenEmptyOrComplete_NotHalfSet()
    {
        // Arrange
        var attribute = new DateRangeAttribute();

        // Act & Assert
        attribute.IsValid(null).Should().BeTrue();
        attribute.IsValid(new DateTime?[] { null, null }).Should().BeTrue();
        attribute.IsValid(new DateTime?[] { new DateTime(2026, 1, 1), new DateTime(2026, 1, 31) }).Should().BeTrue();
        attribute.IsValid(new DateTime?[] { new DateTime(2026, 1, 1), null }).Should().BeFalse();
    }
}
