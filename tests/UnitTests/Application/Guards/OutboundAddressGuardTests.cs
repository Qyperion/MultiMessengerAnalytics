using AwesomeAssertions;

using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Text.RegularExpressions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Guards;

/// <summary>The app talks to no host but the messenger's own, and to that only through the provider's client library.
/// What a page may load is held by the Content-Security-Policy; this holds the source: every address written into a
/// file of src is listed here with its reason, and no file reaches for a network client of its own.</summary>
public partial class OutboundAddressGuardTests
{
    private static readonly string[] ScannedExtensions =
        [".cs", ".razor", ".cshtml", ".html", ".js", ".css", ".json", ".csproj", ".props", ".targets"];

    private static readonly string[] BuildOutputs = ["bin", "obj"];

    // Libraries shipped as they come: what a browser may load on their word is the policy's to stop.
    private const string VendoredAssets = "src/Application/wwwroot/lib/";

    private const string SvgNamespace = "A namespace name, never requested.";

    private sealed record Address(string File, int Line, string Value)
    {
        public override string ToString() => $"{File}:{Line}: {Value}";
    }

    private sealed record Allowed(string File, string AddressStart, string Reason) : IAllowed<Address>
    {
        public bool Excuses(Address address) =>
            address.File == File && address.Value.StartsWith(AddressStart, StringComparison.Ordinal);
    }

    private static readonly Allowlist<Allowed, Address> Allowlist = new(
    [
        new("src/Application/Navigation/ExternalSites.cs", "https://github.com/Qyperion/", "A link the user opens: the project's page."),
        new("src/Application/Navigation/ExternalSites.cs", "https://github.com/twitter/twemoji", "A link the user opens: the art of the flag font, whose license asks for credit."),
        new("src/Application/Navigation/ExternalSites.cs", "https://creativecommons.org/licenses/by/4.0/", "A link the user opens: the flag art's license, which asks for a link to it."),
        new("src/Application/Navigation/ExternalSites.cs", "https://my.telegram.org", "A link the user opens: where an API ID is made."),
        new("src/Application/Pages/Settings.razor", "https://www.youtube.com/embed/", "The easter egg's video, in a dialog that opens only once it is found."),
        new("src/Hosting/Extensions/ContentSecurityPolicyExtensions.cs", "https://www.youtube.com", "The one frame source the policy lets through, for the easter egg."),
        new("src/Application/Services/AvatarGenerator.cs", "http://www.w3.org/2000/svg", SvgNamespace),
        new("src/Application/wwwroot/js/partial-periods.js", "http://www.w3.org/2000/svg", SvgNamespace),
        new("src/ConversationProvider.WhatsApp/Mapping/WhatsAppTokens.cs", @"https://maps\.google\.com/", "A pattern that recognizes a shared location in a file's text."),
    ]);

    private static readonly Lazy<IReadOnlyList<(string File, string[] Lines)>> Sources = new(() =>
    [
        .. FilesUnder(RepositoryFiles.PathOf("src"))
            .Select(path => (File: Path.GetRelativePath(RepositoryFiles.Root, path).Replace(Path.DirectorySeparatorChar, '/'), Path: path))
            .Where(source => !source.File.StartsWith(VendoredAssets, StringComparison.Ordinal))
            .Select(source => (source.File, File.ReadAllLines(source.Path))),
    ]);

    [Fact]
    public void EveryAddressInTheSource_IsListedWithItsReason() =>
        Allowlist.Unexcused(RepositoryAddresses())
            .Should().BeEmpty("an address in the source is either a host the app may reach or a link the user opens, and each is a decision");

    [Fact]
    public void EveryAllowlistEntry_StillExcusesAnAddress() =>
        Allowlist.Stale(RepositoryAddresses())
            .Should().BeEmpty("an entry for an address the file no longer holds is stale");

    [Fact]
    public void NoSourceFile_ReachesForANetworkClient()
    {
        // Act
        var clients = Sources.Value.SelectMany(source => NetworkClientsIn(source.File, source.Lines)).ToList();

        // Assert
        clients.Should().BeEmpty("the only way out of the app is the client library of the messenger's provider");
    }

    [Fact]
    public void Scan_FindsAnAddressWithOrWithoutAScheme_AndSkipsTheMachineItself()
    {
        // Arrange
        string[] lines =
        [
            "public const string Docs = \"https://example.com/docs\";",
            "\"applicationUrl\": \"https://localhost:5002;http://127.0.0.1:5003\"",
            "<img src=\"//cdn.example.com/a.png\" />",
            ".logo { background: url(//cdn.example.com/logo.svg); }",
        ];

        // Act
        var addresses = AddressesIn("src/Sample.razor", lines).ToList();

        // Assert
        addresses.Select(address => (address.Line, address.Value)).Should().Equal(
            (1, "https://example.com/docs"),
            (3, "src=\"//cdn.example.com/a.png"),
            (4, "url(//cdn.example.com/logo.svg);"));
    }

    [Fact]
    public void Scan_FindsANetworkClient_OutsideComments()
    {
        // Arrange
        string[] lines =
        [
            "// HttpClient would be the obvious way to fetch it.",
            "private readonly HttpClient _client = new();",
            "private readonly HttpClientish _other = new();",
        ];

        // Act
        var clients = NetworkClientsIn("src/Sample.cs", lines).ToList();

        // Assert
        clients.Should().ContainSingle().Which.Line.Should().Be(2);
    }

    private static List<Address> RepositoryAddresses() =>
        [.. Sources.Value.SelectMany(source => AddressesIn(source.File, source.Lines))];

    private static IEnumerable<Address> AddressesIn(string file, string[] lines) =>
        lines.SelectMany((line, index) => AddressWithScheme().Matches(line)
            .Concat(AddressWithoutScheme().Matches(line))
            .Select(match => match.Value)
            .Where(address => !OwnMachine().IsMatch(address))
            .Select(address => new Address(file, index + 1, address)));

    private static IEnumerable<Violation> NetworkClientsIn(string file, string[] lines) =>
        file.EndsWith(".cs", StringComparison.Ordinal) || file.EndsWith(".razor", StringComparison.Ordinal)
            ? SourceScan.StripComments(lines)
                .Select((line, index) => (Line: line, Index: index))
                .Where(line => NetworkClient().IsMatch(line.Line))
                .Select(line => new Violation(file, line.Index + 1, SourceScan.Fragment(lines[line.Index])))
            : [];

    private static IEnumerable<string> FilesUnder(string directory)
    {
        foreach (var file in Directory.EnumerateFiles(directory))
        {
            if (ScannedExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
                yield return file;
        }

        foreach (var child in Directory.EnumerateDirectories(directory))
        {
            if (BuildOutputs.Contains(Path.GetFileName(child), StringComparer.OrdinalIgnoreCase))
                continue;

            foreach (var file in FilesUnder(child))
                yield return file;
        }
    }

    [GeneratedRegex("""\b(?:https?|wss?|ftp)://[^\s"'<>`;,]+""", RegexOptions.IgnoreCase)]
    private static partial Regex AddressWithScheme();

    [GeneratedRegex("""(?:\b(?:src|href)\s*=\s*["']|\burl\(\s*["']?)//[^\s"'<>`]+""", RegexOptions.IgnoreCase)]
    private static partial Regex AddressWithoutScheme();

    [GeneratedRegex(@"^\w+://(?:localhost|127\.0\.0\.1|\[::1\])(?:[:/]|$)", RegexOptions.IgnoreCase)]
    private static partial Regex OwnMachine();

    [GeneratedRegex(@"\b(?:HttpClient|IHttpClientFactory|AddHttpClient|HttpMessageInvoker|WebClient|WebRequest|TcpClient|UdpClient|ClientWebSocket|SmtpClient)\b")]
    private static partial Regex NetworkClient();
}
