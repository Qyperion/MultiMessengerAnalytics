using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

using System.Reflection;
using System.Text.RegularExpressions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis;

public class AnalysisExpressionsTests
{
    private const int LongestMessage = 65_536;

    private static readonly IReadOnlyList<(string Name, Regex Expression)> Expressions =
    [
        .. typeof(DialogAnalysisResult).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            .Where(method => method.IsDefined(typeof(GeneratedRegexAttribute)))
            .Select(method => ($"{method.DeclaringType?.Name}.{method.Name}", (Regex)method.Invoke(null, null)!)),
    ];

    /// <summary>A limit counts the clock, not the work: a thread the system stops for a second in the middle of a search
    /// would end the analysis of the whole chat.</summary>
    [Fact]
    public void NoExpressionOfTheAnalysis_HasATimeLimit()
    {
        // Act
        var limited = Expressions.Where(item => item.Expression.MatchTimeout != Regex.InfiniteMatchTimeout).Select(item => item.Name);

        // Assert
        Expressions.Should().NotBeEmpty();
        limited.Should().BeEmpty();
    }

    [Theory]
    [InlineData("a@", ".", "@")]
    [InlineData("a@", "a.", "@")]
    [InlineData("", "#", "")]
    [InlineData("", "a@bcd", "")]
    [InlineData(" :", ")", "x")]
    [InlineData("", "!?", "")]
    [InlineData("", "\U0001F469\u200D", "")]
    public void WithoutALimit_EveryExpression_EndsSoon_OnALongMessageMadeToSlowItDown(string start, string repeated, string end)
    {
        // Arrange
        var text = start + string.Concat(Enumerable.Repeat(repeated, LongestMessage / repeated.Length)) + end;

        // Act
        var search = () =>
        {
            foreach (var (_, expression) in Expressions)
                expression.Count(text);
        };

        // Assert — the square of the length would take over ten seconds.
        search.ExecutionTime().Should().BeLessThan(TimeSpan.FromSeconds(5));
    }
}
