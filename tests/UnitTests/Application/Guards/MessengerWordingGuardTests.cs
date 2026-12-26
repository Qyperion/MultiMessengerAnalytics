using AwesomeAssertions;

using System.Text.RegularExpressions;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.Application.Guards.SourceScan;

namespace MultiMessengerAnalytics.UnitTests.Application.Guards;

/// <summary>The pages serve the sessions of every provider, so their texts name no messenger: a sentence about one
/// reads false in a session of another. The name comes from the session's profile.</summary>
public partial class MessengerWordingGuardTests
{
    // A whole word that is neither a member nor an attribute: "Signals", "sentence.Signal.Kind", "TelegramApiLog" and
    // Signal="@signal" do not name a messenger.
    [GeneratedRegex(@"(?<![\w.])(?:Telegram|Instagram|WhatsApp|Facebook|Signal)(?![\w=(]|\.\w)")]
    private static partial Regex MessengerName();

    private const string RawStringQuotes = "\"\"\"";

    private sealed record Allowed(string File, string Reason) : IAllowed<Violation>
    {
        public bool Excuses(Violation violation) => violation.File == File;
    }

    private static readonly Allowlist<Allowed, Violation> Allowlist = new(
    [
        new("src/Application/Pages/About.razor", "The About page tells what the app reads from each messenger it knows."),
    ]);

    /// <summary>Markup is text wherever it is not an identifier; in C# only a string literal reaches the screen.</summary>
    private static IEnumerable<Violation> NamedMessengers(SourceFile file)
    {
        bool insideRawString = false;
        for (int index = 0; index < file.Code.Length; index++)
        {
            var line = file.Code[index];
            bool wholeLineIsText = file.IsRazor || insideRawString;
            if (!file.IsRazor && (line.Split(RawStringQuotes).Length - 1) % 2 != 0)
                insideRawString = !insideRawString;

            var texts = wholeLineIsText ? [line] : StringLiteral().Matches(line).Select(literal => literal.Value);
            if (texts.Any(text => MessengerName().IsMatch(text)))
                yield return new Violation(file.RelativePath, index + 1, Fragment(line));
        }
    }

    private static List<Violation> Violations() =>
        [.. Repository.Where(file => file.IsApplication).SelectMany(NamedMessengers)];

    [Fact]
    public void NoPageText_NamesAMessenger() =>
        Allowlist.Unexcused(Violations())
            .Should().BeEmpty("a page's text is read in the sessions of every provider: take the name from the profile");

    [Fact]
    public void EveryAllowlistEntry_StillNamesAMessenger() =>
        Allowlist.Stale(Violations())
            .Should().BeEmpty("an entry for a file that names no messenger any more is stale");

    [Theory]
    [InlineData("Pages/Probe.razor", "    what is new. Off: every opening downloads the whole history from Telegram again.")]
    [InlineData("Pages/Probe.razor", "<PageHeading Title=\"Telegram API requests\" />")]
    [InlineData("Pages/Probe.razor", "@if (Messenger == \"WhatsApp\")")]
    [InlineData("Pages/Probe.razor", "<b>Signal</b> keeps the names of those who left.")]
    [InlineData("Pages/Probe.razor.cs", "    protected const string Hint = \"Instagram doesn't report a member count\";")]
    [InlineData("Models/Probe.cs", "        : $\"No {kind} calls of Facebook Messenger match the filters.\";")]
    public void ANameInTextOrInAStringLiteral_IsFlagged(string path, string line) =>
        NamedMessengers(Sample(path, line)).Should().ContainSingle();

    [Theory]
    [InlineData("Pages/Probe.razor", "@inherits TelegramApiLogComponent")]
    [InlineData("Pages/Probe.razor", "<FaIcon Icon=\"@FaBrands.Telegram\" />")]
    [InlineData("Pages/Probe.razor", "<SentenceRows IconOf=\"@(sentence => IconOf(sentence.Signal.Kind))\" />")]
    [InlineData("Pages/Probe.razor", "<SignalCard Signal=\"@signal\" />")]
    [InlineData("Pages/Probe.razor", "<TabPane Tab=\"Signals\" />")]
    [InlineData("Pages/Probe.razor", "@page \"/diagnostics/telegram\"")]
    [InlineData("Models/Probe.cs", "public sealed record SignalSentence(ChatSignal Signal, IReadOnlyList<SentenceFragment> Fragments);")]
    [InlineData("Models/Probe.cs", "    public const string GitHub = \"https://github.com/Qyperion/TelegramStatistics\";")]
    [InlineData("Models/Probe.cs", "    public const string Log = AppRoutes.TelegramApiLog;")]
    [InlineData("Models/Probe.cs", "        => $\"{Signal.Chat.Name} went quiet\";")]
    [InlineData("Models/Probe.cs", "    // Telegram reports 0 for a group the account left.")]
    public void AnIdentifierARouteOrAComment_IsNot(string path, string line) =>
        NamedMessengers(Sample(path, line)).Should().BeEmpty();

    [Fact]
    public void ANameInsideARawString_IsFlagged()
    {
        // Arrange
        var file = Sample("Models/Probe.cs",
            "    private const string Note = \"\"\"",
            "        Asks Telegram who left each reaction.",
            "        \"\"\";",
            "    private Telegram.Client _client;");

        // Act & Assert
        NamedMessengers(file).Should().ContainSingle().Which.Line.Should().Be(2);
    }
}
