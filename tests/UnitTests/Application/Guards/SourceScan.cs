using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Text;
using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.UnitTests.Application.Guards;

/// <summary>Every .razor and .cs file of src/Application plus the Domain files whose labels reach the screen.</summary>
internal static partial class SourceScan
{
    private static readonly Lazy<IReadOnlyList<SourceFile>> Sources = new(LoadSources);

    public static IReadOnlyList<SourceFile> Repository => Sources.Value;

    public static SourceFile Sample(string applicationPath, params string[] lines) =>
        new("src/Application/" + applicationPath, lines);

    public static int LineIndexOf(string code, int position) => code.AsSpan(0, position).Count('\n');

    // The tag ends at the first ">" outside parentheses that is not the arrow of a lambda attribute.
    public static int OpeningTagEnd(string code, int from)
    {
        int depth = 0;
        for (int position = from; position < code.Length; position++)
        {
            switch (code[position])
            {
                case '(':
                    depth++;
                    break;
                case ')':
                    depth--;
                    break;
                case '>' when depth == 0 && code[position - 1] != '=':
                    return position + 1;
            }
        }

        return code.Length;
    }

    // The closer that brings the depth opened at "open" back to zero, or the end of the text when nothing does.
    public static int MatchingClose(string text, int open, char opener, char closer)
    {
        int depth = 0;
        for (int position = open; position < text.Length; position++)
        {
            if (text[position] == opener)
                depth++;
            else if (text[position] == closer && --depth == 0)
                return position;
        }

        return text.Length;
    }

    // A value written as a Razor expression is each of the string literals in it — the alternatives of a conditional, say.
    public static IEnumerable<string> LiteralTextsIn(string code, int open) =>
        StringLiteral().Matches(code[open..MatchingClose(code, open, '(', ')')]).Select(literal => LiteralText(literal.Value));

    public static string LiteralText(string literal) =>
        InterpolationHole().Replace(literal.TrimStart('$', '@')[1..^1], " ");

    public static string Fragment(string line)
    {
        var trimmed = line.Trim();
        return trimmed.Length <= 140 ? trimmed : trimmed[..140] + "…";
    }

    [GeneratedRegex("""(?:\$|@)?"(?:[^"\\\r\n]|\\.)*["]""")]
    public static partial Regex StringLiteral();

    [GeneratedRegex("""\{[^{}]*\}""")]
    private static partial Regex InterpolationHole();

    private static IReadOnlyList<SourceFile> LoadSources()
    {
        var root = RepositoryFiles.Root;
        var application = Path.Combine(root, "src", "Application");
        var applicationFiles = Directory.EnumerateFiles(application, "*", SearchOption.AllDirectories)
            .Where(path => path.EndsWith(".razor", StringComparison.Ordinal) || path.EndsWith(".cs", StringComparison.Ordinal))
            .Where(path => Path.GetRelativePath(application, path).Split(Path.DirectorySeparatorChar)[0] is not ("bin" or "obj"));
        var domainAnalysis = Path.Combine(root, "src", "Domain", "DataAnalysis");
        var domainFiles = Directory.EnumerateFiles(Path.Combine(domainAnalysis, "Channel"), "*.cs")
            .Prepend(Path.Combine(domainAnalysis, "StatisticsConstants.cs"));

        return applicationFiles.Concat(domainFiles)
            .Select(path => new SourceFile(
                Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/'),
                File.ReadAllLines(path)))
            .ToList();
    }

    // An opener inside a string literal (an odd number of quotes before it, as in "https://") is text, not a comment.
    public static string[] StripComments(string[] lines)
    {
        var code = new string[lines.Length];
        string? closer = null;
        for (int index = 0; index < lines.Length; index++)
        {
            var line = lines[index];
            var kept = new StringBuilder();
            int position = 0;
            while (position < line.Length)
            {
                if (closer is not null)
                {
                    int end = line.IndexOf(closer, position, StringComparison.Ordinal);
                    if (end < 0)
                        break;
                    position = end + closer.Length;
                    closer = null;
                    continue;
                }

                var (start, opener) = FirstCommentOpener(line, position);
                if (opener is null)
                {
                    kept.Append(line, position, line.Length - position);
                    break;
                }

                kept.Append(line, position, start - position);
                if (opener == "//")
                    break;
                closer = BlockCommentCloser(opener);
                position = start + opener.Length;
            }

            code[index] = kept.ToString();
        }

        return code;
    }

    private static (int Start, string? Opener) FirstCommentOpener(string line, int from)
    {
        (int Start, string? Opener) first = (-1, null);
        foreach (var opener in CommentOpeners)
        {
            for (int at = line.IndexOf(opener, from, StringComparison.Ordinal); at >= 0; at = line.IndexOf(opener, at + 1, StringComparison.Ordinal))
            {
                if (line.AsSpan(0, at).Count('"') % 2 != 0)
                    continue;
                if (first.Opener is null || at < first.Start)
                    first = (at, opener);
                break;
            }
        }

        return first;
    }

    private static readonly string[] CommentOpeners = ["//", "/*", "@*", "<!--"];

    private static string BlockCommentCloser(string opener) => opener switch
    {
        "/*" => "*/",
        "@*" => "*@",
        _ => "-->",
    };
}

internal sealed record SourceFile(string RelativePath, string[] Lines)
{
    public string[] Code { get; } = SourceScan.StripComments(Lines);

    public bool IsRazor => RelativePath.EndsWith(".razor", StringComparison.Ordinal);

    public bool IsCodeBehind => RelativePath.EndsWith(".razor.cs", StringComparison.Ordinal);

    /// <summary>The markup a code-behind belongs to; any other file stands for itself.</summary>
    public string ComponentPath => IsCodeBehind ? RelativePath[..^".cs".Length] : RelativePath;

    public bool IsApplication => RelativePath.StartsWith("src/Application/", StringComparison.Ordinal);
}

internal sealed record Violation(string File, int Line, string Fragment)
{
    public override string ToString() => $"{File}:{Line}: {Fragment}";
}
