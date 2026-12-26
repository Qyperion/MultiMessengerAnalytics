using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TabMatrix;

/// <summary>A problem the matrix lets pass in the combinations it names, with one sentence of why.</summary>
/// <param name="Tab">A pattern of the tab's path; it matches the path rendered outside a statistics page as well.</param>
/// <param name="Problem">A pattern of the problem's wording.</param>
internal sealed record TabMatrixException(string[] Shapes, string[] Sources, string Tab, string Problem, string Reason)
{
    public bool Excuses(TabProblem problem) =>
        Shapes.Contains(problem.Shape) && Sources.Contains(problem.Source)
        && Regex.IsMatch(problem.Tab, $"^(?:{Tab})(?: \\(no cascades\\))?$", RegexOptions.None, TimeSpan.FromSeconds(1))
        && Regex.IsMatch(problem.Problem, Problem, RegexOptions.None, TimeSpan.FromSeconds(1));

    public IEnumerable<(string Shape, string Source)> Combinations => Shapes.SelectMany(shape => Sources.Select(source => (shape, source)));
}

/// <summary>Every problem the matrix lets pass; an entry that stops firing fails its page's matrix.</summary>
internal static class TabMatrixExceptions
{
    public static IReadOnlyList<TabMatrixException> All { get; } = [];

    public static IEnumerable<TabProblem> Unexcused(IEnumerable<TabProblem> problems) =>
        problems.Where(problem => !All.Any(exception => exception.Excuses(problem)));

    public static IEnumerable<TabMatrixException> Of(IEnumerable<string> shapes) => All.Where(exception => exception.Shapes.Intersect(shapes).Any());
}
