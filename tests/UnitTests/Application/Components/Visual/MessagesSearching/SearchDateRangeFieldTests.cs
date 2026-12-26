using AntDesign;

using AwesomeAssertions;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.AspNetCore.Components.Web;

using MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;
using MultiMessengerAnalytics.Application.Models.MessagesSearching;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Visual.MessagesSearching;

public class SearchDateRangeFieldTests
{
    private static readonly DateTime Start = new(2023, 1, 17);
    private static readonly DateTime End = new(2023, 2, 10);

    [Fact]
    public void OnChange_HandsThePickersArrayToTheOptions()
    {
        // Arrange — after a reset the options hold no range, and the picker fills an array of its own.
        var options = new TextSearchOptions();
        var field = FieldProbe.For(options);
        var picked = new DateTime?[] { new DateTime(2018, 3, 1), new DateTime(2018, 7, 31) };

        // Act
        field.Change(picked);

        // Assert
        options.DateRange.Should().BeSameAs(picked);
        options.ToTextMessagesSearchOptions().LastDay.Should().Be(new DateOnly(2018, 7, 31));
    }

    [Fact]
    public void Picker_TakesATypedDate_WhenFocusLeavesIt()
    {
        // Arrange — by default the picker keeps a date typed without Enter only while its calendar stays open.
        var field = FieldProbe.For(new TextSearchOptions());

        // Act
        var parameters = field.PickerParameters;

        // Assert
        parameters.Should().Contain(nameof(RangePicker<DateTime?[]>.ChangeOnClose), true);
    }

    [Fact]
    public async Task ClosingTheCalendar_PutsBackAStartNobodyTyped_AfterEnterInEnd()
    {
        // Arrange — Enter after a date typed into End hands the range over and moves focus to Start, where nothing is chosen.
        var options = new TextSearchOptions();
        var field = FieldProbe.For(options);
        field.Change([Start, new DateTime(2023, 4, 15)]);
        await field.FocusAHalf();
        await field.TypeIntoAHalf();
        field.Change([Start, End]);
        await field.FocusAHalf();

        // Act — closing the calendar clears the half in focus.
        await field.PickerClears(0);

        // Assert
        options.DateRange.Should().Equal(Start, End);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task ClosingTheCalendar_PutsBackADateNobodyTyped_AfterClicksBetweenHalves(int halfInFocus)
    {
        // Arrange — the calendar opens on one half, and a click moves focus to the other one.
        var options = new TextSearchOptions();
        var field = FieldProbe.For(options);
        field.Change([Start, End]);
        await field.FocusAHalf();
        await field.FocusAHalf();

        // Act
        await field.PickerClears(halfInFocus);

        // Assert
        options.DateRange.Should().Equal(Start, End);
    }

    [Fact]
    public async Task AHalfThePersonTypedOver_StaysCleared()
    {
        // Arrange — the person erases Start: leaving the field clears it, and closing the calendar clears it once more.
        var options = new TextSearchOptions();
        var field = FieldProbe.For(options);
        field.Change([Start, End]);
        await field.FocusAHalf();
        await field.TypeIntoAHalf();

        // Act
        await field.PickerClears(0);
        await field.PickerClears(0);

        // Assert
        options.DateRange.Should().Equal(null, End);
    }

    [Fact]
    public async Task ClearingBothDates_LeavesTheRangeEmpty()
    {
        // Arrange
        var options = new TextSearchOptions();
        var field = FieldProbe.For(options);
        field.Change([Start, End]);
        await field.FocusAHalf();

        // Act
        await field.PickerClearsBoth();

        // Assert
        options.DateRange.Should().Equal([null, null]);
    }

    private sealed class FieldProbe : SearchDateRangeField
    {
        private readonly Dictionary<string, object> wrapper;
        private readonly Dictionary<string, object> picker;

        private FieldProbe(BaseSearchOptions options)
        {
            SearchOptions = options;
            var fieldTree = new RenderTreeBuilder();
            BuildRenderTree(fieldTree);

            var formItemContent = (RenderFragment)AttributesOfFirstComponent(fieldTree)[nameof(FormItem.ChildContent)];
            var contentTree = new RenderTreeBuilder();
            formItemContent(contentTree);
            wrapper = AttributesOfFirstElement(contentTree);
            picker = AttributesOfFirstComponent(contentTree);
        }

        public IReadOnlyDictionary<string, object> PickerParameters => picker;

        public static FieldProbe For(BaseSearchOptions options) => new(options);

        public void Change(DateTime?[] dates) =>
            OnDateRangeChanged(new DateRangeChangedEventArgs<DateTime?[]> { Dates = dates });

        public Task FocusAHalf() => ((EventCallback)wrapper["onfocusin"]).InvokeAsync(new FocusEventArgs());

        public Task TypeIntoAHalf() => ((EventCallback)wrapper["oninput"]).InvokeAsync(new ChangeEventArgs());

        public Task PickerClears(int half)
        {
            SearchOptions.DateRange![half] = null;
            return Cleared();
        }

        // The picker hands an emptied range over before it reports the clear.
        public Task PickerClearsBoth()
        {
            var range = SearchOptions.DateRange!;
            range[0] = range[1] = null;
            Change(range);
            return Cleared();
        }

        private Task Cleared() => ((EventCallback)picker[nameof(RangePicker<DateTime?[]>.OnClear)]).InvokeAsync();

#pragma warning disable BL0006 // Without a browser, the render tree is the only place the picker's parameters can be read.
        private static Dictionary<string, object> AttributesOfFirstComponent(RenderTreeBuilder tree) =>
            AttributesOfFirst(tree, RenderTreeFrameType.Component);

        private static Dictionary<string, object> AttributesOfFirstElement(RenderTreeBuilder tree) =>
            AttributesOfFirst(tree, RenderTreeFrameType.Element);

        private static Dictionary<string, object> AttributesOfFirst(RenderTreeBuilder tree, RenderTreeFrameType frameType)
        {
            var frames = tree.GetFrames();
            return frames.Array
                .Take(frames.Count)
                .SkipWhile(frame => frame.FrameType != frameType)
                .Skip(1)
                .TakeWhile(frame => frame.FrameType == RenderTreeFrameType.Attribute)
                .ToDictionary(frame => frame.AttributeName, frame => frame.AttributeValue);
        }
#pragma warning restore BL0006
    }
}
