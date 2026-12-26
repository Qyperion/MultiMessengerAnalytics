using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Visual;
using MultiMessengerAnalytics.Application.Models;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Visual;

public class MemberMatrixTests
{
    [Fact]
    public void MaxValue_IgnoresDiagonals_AndTakesTheLargestCell()
    {
        // Arrange & Act
        var model = Build(
            [Diagonal, Cell(10), Cell(4)],
            [Cell(4), Diagonal, Cell(7)],
            [Cell(10), Cell(7), Diagonal]);

        // Assert
        model.HasRows.Should().BeTrue();
        model.MaxValue.Should().Be(10);
    }

    [Fact]
    public void MaxValue_IsZero_WhenEveryCellIsZeroOrDiagonal()
    {
        // Arrange & Act
        var model = Build(
            [Diagonal, Cell(0)],
            [Cell(0), Diagonal]);

        // Assert
        model.MaxValue.Should().Be(0);
    }

    [Fact]
    public void CellStyle_ShadesPositiveCells_RampingWithValue()
    {
        // Arrange & Act
        var matrix = new TestMatrix(Build(
            [Diagonal, Cell(10)],
            [Cell(4), Diagonal]));

        // alpha = 0.08 + 0.5 × value/max

        // Assert
        matrix.StyleOf(Cell(10)).Should().Be("background-color: rgba(24, 144, 255, 0.58)");
        matrix.StyleOf(Cell(4)).Should().Be("background-color: rgba(24, 144, 255, 0.28)");
    }

    [Fact]
    public void CellStyle_LeavesDiagonalZeroAndEmptyMatrixCellsUnshaded()
    {
        // Arrange & Act
        var matrix = new TestMatrix(Build(
            [Diagonal, Cell(10)],
            [Cell(0), Diagonal]));

        // Assert
        matrix.StyleOf(Diagonal).Should().BeNull("a dash is not a magnitude");
        matrix.StyleOf(Cell(0)).Should().BeNull("an absent interaction is not shaded");

        var empty = new TestMatrix(new MemberMatrixModel([], [], []));
        empty.StyleOf(Cell(5)).Should().BeNull("with no MaxValue there is nothing to scale against");
    }

    [Fact]
    public void ColumnClass_MarksOnlyTheHoveredColumn()
    {
        // Arrange & Act
        var matrix = new TestMatrix(Build([Diagonal, Cell(1), Cell(2)]));

        // Assert
        matrix.ColumnClassOf(1).Should().BeNull("nothing is hovered yet");

        matrix.Hover(1);
        matrix.ColumnClassOf(1).Should().Be("col-hover");
        matrix.ColumnClassOf(0).Should().BeNull();
        matrix.ColumnClassOf(2).Should().BeNull();

        matrix.Hover(null);
        matrix.ColumnClassOf(1).Should().BeNull("leaving the matrix clears the column highlight");
    }

    private static MatrixCell Diagonal => MatrixCell.Diagonal;
    private static MatrixCell Cell(double value) => new(value, value.ToString(CultureInfo.InvariantCulture));

    private static MemberMatrixModel Build(params IReadOnlyList<MatrixCell>[] rows)
    {
        var ids = Enumerable.Range(0, rows.Length).Select(i => $"u{i}").ToList();
        var names = ids.Select(id => id.ToUpperInvariant()).ToList();
        var matrixRows = rows.Select((cells, i) => new MemberMatrixRow(ids[i], names[i], cells)).ToList();
        return new MemberMatrixModel(ids, names, matrixRows);
    }

    private sealed class TestMatrix : MemberMatrixComponent
    {
        public TestMatrix(MemberMatrixModel model) => Model = model;

        public string? StyleOf(MatrixCell cell) => CellStyle(cell);
        public string? ColumnClassOf(int columnIndex) => ColumnClass(columnIndex);
        public void Hover(int? column) => HoveredColumn = column;
    }
}
