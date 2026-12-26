using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Global;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class ChatTableOrderTests
{
    [Theory]
    [InlineData(false, new[] { "b", "d", "a", "c" })]
    [InlineData(true, new[] { "a", "d", "b", "c" })]
    public void AColumnWithDashes_PutsThemLast_WhicheverWayItIsSorted(bool descending, string[] expected)
    {
        // Arrange
        ChatRowVm[] rows = [Row("a", gini: 0.8), Row("b", gini: 0.2), Row("c"), Row("d", gini: 0.5)];

        // Act
        var sorted = ChatTableOrder.Sorted(rows, new ChatTableSort(nameof(ChatRowVm.GroupGini), descending));

        // Assert
        sorted.Select(row => row.ChatKey).Should().Equal(expected);
    }

    [Theory]
    [InlineData(false, new[] { "c", "a", "d", "b" })]
    [InlineData(true, new[] { "b", "a", "d", "c" })]
    public void AColumnWithoutDashes_SortsAsBefore_EqualValuesKeepingTheirOrder(bool descending, string[] expected)
    {
        // Arrange
        ChatRowVm[] rows = [Row("a", messages: 20), Row("b", messages: 30), Row("c", messages: 10), Row("d", messages: 20)];

        // Act
        var sorted = ChatTableOrder.Sorted(rows, new ChatTableSort(nameof(ChatRowVm.MessagesCount), descending));

        // Assert
        sorted.Select(row => row.ChatKey).Should().Equal(expected);
    }

    [Theory]
    [InlineData(false, new[] { "short", "long", "none", "unknown" })]
    [InlineData(true, new[] { "long", "short", "none", "unknown" })]
    public void CallTime_PutsAChatWithoutCalls_AndOneWhoseCallsKeptNoLength_Last(bool descending, string[] expected)
    {
        // Arrange
        ChatRowVm[] rows =
        [
            Row("none") with { CallsCount = 0, CallSeconds = 0 },
            Row("long") with { CallsCount = 2, CallSeconds = 600 },
            Row("unknown") with { CallsCount = 1, CallSeconds = null },
            Row("short") with { CallsCount = 1, CallSeconds = 60 },
        ];

        // Act
        var sorted = ChatTableOrder.Sorted(rows, new ChatTableSort(nameof(ChatRowVm.CallSeconds), descending));

        // Assert
        sorted.Select(row => row.ChatKey).Should().Equal(expected);
    }

    [Fact]
    public void ResponseTime_PutsADashLast_GoingUp()
    {
        // Arrange
        ChatRowVm[] rows =
        [
            Row("none"),
            Row("slow") with { MyTurnGapMedian = TimeSpan.FromMinutes(10) },
            Row("fast") with { MyTurnGapMedian = TimeSpan.FromSeconds(30) },
        ];

        // Act
        var sorted = ChatTableOrder.Sorted(rows, new ChatTableSort(nameof(ChatRowVm.MyTurnGapMedian), Descending: false));

        // Assert
        sorted.Select(row => row.ChatKey).Should().Equal("fast", "slow", "none");
    }

    [Fact]
    public void Unsorted_OrAnUnknownColumn_KeepsTheRowsOrder()
    {
        // Arrange
        ChatRowVm[] rows = [Row("a", messages: 1), Row("b", messages: 3), Row("c", messages: 2)];

        // Act & Assert
        ChatTableOrder.Sorted(rows, null).Select(row => row.ChatKey).Should().Equal("a", "b", "c");
        ChatTableOrder.Sorted(rows, new ChatTableSort("Nothing", Descending: true)).Select(row => row.ChatKey)
            .Should().Equal("a", "b", "c");
    }

    [Fact]
    public void ThePageAfterTheFirst_TakesTheSortedRowsThatFollow()
    {
        // Arrange
        var rows = Enumerable.Range(0, 20)
            .Select(index => Row(index.ToString("D2", CultureInfo.InvariantCulture), gini: index % 4 == 0 ? null : index))
            .ToList();
        var sort = new ChatTableSort(nameof(ChatRowVm.GroupGini), Descending: false);

        // Act
        var second = ChatTableOrder.Page(rows, sort, pageIndex: 2);

        // Assert
        second.Select(row => row.ChatKey).Should().Equal("00", "04", "08", "12", "16");
        ChatTableOrder.Page(rows, sort, pageIndex: 1).Should().HaveCount(ChatTableOrder.PageSize)
            .And.OnlyContain(row => row.GroupGini != null);
    }

    private static ChatRowVm Row(string key, int messages = 10, double? gini = null) => new()
    {
        ChatKey = key,
        DialogId = key,
        Name = key,
        MessagesCount = messages,
        GroupGini = gini,
    };
}
