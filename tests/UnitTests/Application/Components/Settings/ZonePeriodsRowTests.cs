using AntDesign;

using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components.Settings;
using MultiMessengerAnalytics.Application.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Settings;

public class ZonePeriodsRowTests
{
    [Fact]
    public async Task PickingBothDays_KeepsThemAtMidnight_AndTellsTheOwner()
    {
        // Arrange
        var row = new TestRow();
        row.AddRow();

        // Act
        await row.PickDays(0, new DateTime(2023, 7, 10, 15, 30, 0), new DateTime(2023, 7, 24, 9, 0, 0));

        // Assert
        row.Rows[0].Days.Should().Equal(new DateTime(2023, 7, 10), new DateTime(2023, 7, 24));
        row.ChangedCount.Should().Be(1);
    }

    [Fact]
    public async Task PickingOneDay_ChangesNothingYet()
    {
        // Arrange
        var row = new TestRow();
        row.AddRow();

        // Act
        await row.PickDays(0, new DateTime(2023, 7, 10), null);

        // Assert
        row.Rows[0].Days.Should().BeNull();
        row.ChangedCount.Should().Be(0);
    }

    [Fact]
    public async Task PickingAZone_KeepsItsId_AndTellsTheOwner()
    {
        // Arrange
        var row = new TestRow();
        row.AddRow();

        // Act
        await row.PickZone(0, TimeZoneInfo.Utc.Id);

        // Assert
        row.Rows[0].TimeZoneId.Should().Be(TimeZoneInfo.Utc.Id);
        row.ChangedCount.Should().Be(1);
    }

    [Fact]
    public async Task AddingARow_IsNotAChangeToSave_AndRemovingOneIs()
    {
        // Arrange
        var row = new TestRow();

        // Act
        row.AddRow();
        var afterAdding = row.ChangedCount;
        await row.RemoveRow(0);

        // Assert
        afterAdding.Should().Be(0);
        row.Rows.Should().BeEmpty();
        row.ChangedCount.Should().Be(1);
    }

    private sealed class TestRow : ZonePeriodsRowComponent
    {
        public TestRow()
        {
            Choices = new ZonePeriodChoices([]);
            Changed = new EventCallback(null, (Action)(() => ChangedCount++));
        }

        public int ChangedCount { get; private set; }

        public IReadOnlyList<ZonePeriodChoice> Rows => Choices.Rows;

        public void AddRow() => Add();

        public Task RemoveRow(int index) => Remove(Choices.Rows[index]);

        public Task PickDays(int index, DateTime? first, DateTime? last) =>
            OnDaysPicked(Choices.Rows[index], new DateRangeChangedEventArgs<DateTime?[]> { Dates = [first, last] });

        public Task PickZone(int index, string timeZoneId) => OnZonePicked(Choices.Rows[index], timeZoneId);
    }
}
