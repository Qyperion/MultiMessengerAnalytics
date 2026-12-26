using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends.Eras;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Trends.Eras;

public class PeltTests
{
    public static TheoryData<int, int, int, double> ShortSeries()
    {
        // Thirty steps cut into segments of two have half a million segmentations, so the longest series take longer ones.
        (int Steps, int MinSegment)[] shapes = [(12, 2), (12, 4), (21, 2), (21, 4), (30, 4), (30, 5)];
        var data = new TheoryData<int, int, int, double>();
        foreach (int seed in new[] { 1, 2, 3, 4, 5 })
            foreach (var (steps, minSegment) in shapes)
                foreach (double penalty in new[] { 0.5, 3, 12 })
                    data.Add(seed, steps, minSegment, penalty);
        return data;
    }

    [Theory]
    [MemberData(nameof(ShortSeries))]
    public void ChangePoints_FindTheSameCutsAndCostAsEverySegmentationWeighed(int seed, int steps, int minSegment, double penalty)
    {
        // Arrange
        var values = RandomSteps(seed, steps, measures: 2, missingShare: 0.15);

        // Act
        var changes = Pelt.ChangePoints(values, minSegment, penalty);

        // Assert: a missing value at a cut costs the same on either side of it, so a tie may hold several best cuts.
        var (best, bestCost) = Exhaustive(values, minSegment, penalty);
        TotalCost(values, changes, penalty).Should().BeApproximately(bestCost, 1e-9);
        best.Should().ContainSingle(cuts => cuts.SequenceEqual(changes));
    }

    [Fact]
    public void ChangePoints_KeepTheMinimumSegment_AtBothEnds()
    {
        // Arrange: a jump two steps after the start and two before the end, inside the minimum segment of four.
        double?[] measure = [0, 0, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9, 0, 0];

        // Act
        var changes = Pelt.ChangePoints([measure], minSegment: 4, penalty: 0.1);

        // Assert
        changes.Should().NotBeEmpty();
        changes.Should().OnlyContain(change => change >= 4 && change <= measure.Length - 4);
        changes.Zip(changes.Skip(1), (first, second) => second - first).Should().OnlyContain(length => length >= 4);
    }

    [Fact]
    public void ChangePoints_CostNothingForAMissingValue_AndKeepTheStep()
    {
        // Arrange
        double?[] whole = [1, 1, 1, 1, 1, 1, 1, 1, 8, 8, 8, 8, 8, 8, 8, 8];
        double?[] gapped = [1, null, 1, 1, null, 1, 1, 1, 8, 8, null, 8, 8, null, 8, 8];
        double?[] empty = [.. Enumerable.Repeat<double?>(null, whole.Length)];

        // Act
        var fromWhole = Pelt.ChangePoints([whole], minSegment: 4, penalty: 2);
        var fromGapped = Pelt.ChangePoints([gapped], minSegment: 4, penalty: 2);
        var withAnEmptyMeasure = Pelt.ChangePoints([whole, empty], minSegment: 4, penalty: 2);

        // Assert
        fromWhole.Should().Equal(8);
        fromGapped.Should().Equal(8);
        withAnEmptyMeasure.Should().Equal(8);
    }

    [Fact]
    public void ChangePoints_OfALevelSeries_AreNone()
    {
        // Arrange
        double?[] level = [.. Enumerable.Repeat<double?>(3, 40)];

        // Act & Assert
        Pelt.ChangePoints([level], minSegment: 4, penalty: 0.01).Should().BeEmpty();
    }

    [Fact]
    public void ChangePoints_UnderAHigherPenalty_AreASubsetOfThoseUnderALowerOne()
    {
        // Arrange: a staircase whose steps shrink, with a little noise on every step.
        var random = new Random(7);
        double[] levels = [0, 12, 18, 21, 22.5];
        double?[] staircase = [.. levels.SelectMany(level => Enumerable.Range(0, 12).Select(_ => (double?)(level + random.NextDouble() - 0.5)))];

        // Act
        var low = Pelt.ChangePoints([staircase], minSegment: 4, penalty: 2);
        var high = Pelt.ChangePoints([staircase], minSegment: 4, penalty: 60);

        // Assert
        low.Should().Equal(12, 24, 36, 48);
        high.Should().NotBeEmpty().And.HaveCountLessThan(low.Count);
        low.Should().Contain(high);
    }

    [Fact]
    public void BestCut_SplitsAStretchAtItsStep_AndRefusesOneTooShortToSplit()
    {
        // Arrange
        double?[] measure = [5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];

        // Act & Assert
        Pelt.BestCut([measure], first: 2, end: 18, minSegment: 4).Should().Be(10);
        Pelt.BestCut([measure], first: 2, end: 9, minSegment: 4).Should().BeNull();
    }

    private static double?[][] RandomSteps(int seed, int steps, int measures, double missingShare)
    {
        var random = new Random(seed);
        return
        [
            .. Enumerable.Range(0, measures).Select(_ =>
            {
                double level = random.Next(0, 6);
                return Enumerable.Range(0, steps)
                    .Select(_ =>
                    {
                        if (random.NextDouble() < 0.15)
                            level = random.Next(0, 6);
                        return random.NextDouble() < missingShare ? null : (double?)(level + random.NextDouble() - 0.5);
                    })
                    .ToArray();
            }),
        ];
    }

    // Weighs every way to cut the series into segments of at least the minimum, none skipped.
    private static (List<int[]> Best, double Cost) Exhaustive(double?[][] values, int minSegment, double penalty)
    {
        int steps = values[0].Length;
        var weighed = new List<(int[] Changes, double Cost)> { ([], TotalCost(values, [], penalty)) };

        void Extend(List<int> changes, int start)
        {
            for (int next = start + minSegment; next <= steps - minSegment; next++)
            {
                changes.Add(next);
                weighed.Add(([.. changes], TotalCost(values, changes, penalty)));
                Extend(changes, next);
                changes.RemoveAt(changes.Count - 1);
            }
        }

        Extend([], 0);
        double least = weighed.Min(item => item.Cost);
        return ([.. weighed.Where(item => item.Cost - least < 1e-9).Select(item => item.Changes)], least);
    }

    private static double TotalCost(double?[][] values, IReadOnlyList<int> changes, double penalty)
    {
        int[] bounds = [0, .. changes, values[0].Length];
        double cost = penalty * changes.Count;
        for (int segment = 0; segment < bounds.Length - 1; segment++)
        {
            foreach (var measure in values)
            {
                var known = measure[bounds[segment]..bounds[segment + 1]].OfType<double>().ToList();
                if (known.Count == 0)
                    continue;

                double mean = known.Average();
                cost += known.Sum(value => (value - mean) * (value - mean));
            }
        }

        return cost;
    }
}
