using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;

using System.Text.RegularExpressions;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.Application.Guards.SourceScan;

namespace MultiMessengerAnalytics.UnitTests.Application.Guards;

/// <summary>A provider that cannot be asked for photos, reactors or post counters still has the methods, and answers
/// with nothing. So the compiler lets anyone call them: a file that does must ask the flag that says the answer means
/// something.</summary>
public class ProviderCapabilityGuardTests
{
    private sealed record Rule(string Flag, params string[] Methods)
    {
        private readonly Regex _call = new($@"\.(?:{string.Join('|', Methods)})\s*\(", RegexOptions.Compiled);

        private readonly Regex _asked = new($@"\b{Regex.Escape(Flag)}\b", RegexOptions.Compiled);

        public int FirstCall(SourceFile file) => Array.FindIndex(file.Code, _call.IsMatch);

        public bool IsAskedIn(SourceFile file) => file.Code.Any(_asked.IsMatch);
    }

    private static readonly Rule[] Rules =
    [
        new($"{nameof(ProviderCapabilities)}.{nameof(ProviderCapabilities.Photos)}",
            nameof(IDataProvider.GetPhoto), nameof(IDataProvider.GetChatPhoto), nameof(IDataProvider.GetChannelPhoto)),
        new($"{nameof(ProviderCapabilities)}.{nameof(ProviderCapabilities.ReactorLookup)}", nameof(IDataProvider.GetMessageReactors)),
        new($"{nameof(ProviderData)}.{nameof(ProviderData.PostCounters)}", nameof(IDataProvider.GetMessageCounters)),
        new($"{nameof(ProviderCapabilities)}.{nameof(ProviderCapabilities.StickerPictures)}",
            nameof(IDataProvider.GetStickerPreview), nameof(IDataProvider.GetStickerSetTitle)),
        new($"{nameof(ProviderCapabilities)}.{nameof(ProviderCapabilities.MediaPictures)}", nameof(IDataProvider.GetMediaPreview)),
        new($"{nameof(ProviderCapabilities)}.{nameof(ProviderCapabilities.AuthorLookup)}", nameof(IDataProvider.GetMessageAuthors)),
    ];

    private sealed record UnaskedCall(Rule Rule, Violation Violation)
    {
        public override string ToString() => $"{Violation} — ask {Rule.Flag}";
    }

    /// <param name="AskedIn">The file that asks the flag before the call is made.</param>
    private sealed record Allowed(string File, string AskedIn, string Reason) : IAllowed<UnaskedCall>
    {
        public bool Excuses(UnaskedCall call) => call.Violation.File == File;
    }

    private const string Steps = "src/Application/Workflows/Steps/";

    private const string ScoutingBase = Steps + "ConversationScoutingStep.cs";

    private const string OnlyBuildsTheCall = "The step only says how its photo is fetched; its base asks before it fetches one.";

    private static readonly Allowlist<Allowed, UnaskedCall> Allowlist = new(
    [
        new(Steps + "BatchDialogScoutingStep.cs", ScoutingBase, OnlyBuildsTheCall),
        new(Steps + "BatchGroupScoutingStep.cs", ScoutingBase, OnlyBuildsTheCall),
        new(Steps + "BatchChannelScoutingStep.cs", ScoutingBase, OnlyBuildsTheCall),
    ]);

    private static IEnumerable<UnaskedCall> UnaskedCalls(SourceFile file)
    {
        foreach (var rule in Rules)
        {
            if (rule.FirstCall(file) is var index and >= 0 && !rule.IsAskedIn(file))
                yield return new(rule, new Violation(file.RelativePath, index + 1, Fragment(file.Code[index])));
        }
    }

    private static List<UnaskedCall> Violations() =>
        [.. Repository.Where(file => file.IsApplication).SelectMany(UnaskedCalls)];

    [Fact]
    public void AFileCallingAnOptionalProviderMethod_AsksItsFlag() =>
        Allowlist.Unexcused(Violations())
            .Should().BeEmpty("a provider without the capability answers with nothing, which must not be read as an answer");

    [Fact]
    public void EveryAllowlistEntry_StillExcusesACall() =>
        Allowlist.Stale(Violations())
            .Should().BeEmpty("an entry for a file that no longer calls the method, or now asks, is stale");

    [Fact]
    public void EveryAllowlistEntry_NamesAFileThatAsks()
    {
        // Arrange
        var flagsOfFile = Violations().ToLookup(found => found.Violation.File, found => found.Rule);
        var sources = Repository.ToDictionary(file => file.RelativePath);

        // Act
        var unasked = Allowlist.Entries
            .Where(entry => !sources.TryGetValue(entry.AskedIn, out var asker) || flagsOfFile[entry.File].Any(rule => !rule.IsAskedIn(asker)))
            .Select(entry => $"{entry.File}: {entry.AskedIn} does not ask");

        // Assert
        unasked.Should().BeEmpty();
    }

    [Theory]
    [InlineData("            token => provider.GetPhoto(user, token),")]
    [InlineData("        new(chat.Id, (provider, token) => provider.GetChatPhoto(chat, token), chat.SetPhoto);")]
    [InlineData("        var bytes = await AppState.Services.DataProvider.GetChannelPhoto(channel);")]
    [InlineData("                token => provider.GetMessageReactors(Conversation.InputPeer, message.MessageId, token),")]
    [InlineData("        var counters = await provider.GetMessageCounters (peer, ids, token);")]
    [InlineData("        var bytes = await provider.GetStickerPreview(peer, messageId, token);")]
    [InlineData("        var title = await provider.GetStickerSetTitle(setId, accessHash, token);")]
    public void ACallWithoutItsFlag_IsFlagged(string line) =>
        UnaskedCalls(Sample("Workflows/Steps/ProbeStep.cs", line)).Should().ContainSingle()
            .Which.Violation.Line.Should().Be(1);

    [Theory]
    [InlineData("        if (!AppState.Services.Has(ProviderCapabilities.Photos))", "            token => provider.GetPhoto(user, token),")]
    [InlineData("            || !AppState.Services.Has(ProviderCapabilities.ReactorLookup)", "        provider.GetMessageReactors(peer, id, token);")]
    [InlineData("            || !AppState.Services.Tells(ProviderData.PostCounters))", "        await provider.GetMessageCounters(peer, ids, token);")]
    public void ACallInAFileThatAsksItsFlag_IsNot(string asking, string call) =>
        UnaskedCalls(Sample("Workflows/Steps/ProbeStep.cs", asking, call)).Should().BeEmpty();

    [Theory]
    [InlineData("        if (!AppState.Services.Has(ProviderCapabilities.ReactorLookup))", "            token => provider.GetPhoto(user, token),")]
    [InlineData("        // Asked upstream: ProviderCapabilities.Photos.", "            token => provider.GetPhoto(user, token),")]
    public void AnotherFlagOrAFlagInAComment_DoesNotExcuseACall(string asking, string call) =>
        UnaskedCalls(Sample("Workflows/Steps/ProbeStep.cs", asking, call)).Should().ContainSingle();

    [Theory]
    [InlineData("    // provider.GetPhoto(user, token) returns nothing for an export.")]
    [InlineData("        var photo = user.Photo ?? GetPhotoPlaceholder(user);")]
    [InlineData("    public Task<byte[]> GetPhoto(DtoUser user, CancellationToken cancellationToken = default) => Task.FromResult<byte[]>([]);")]
    public void ACommentOrAnotherMember_IsNoCall(string line) =>
        UnaskedCalls(Sample("Workflows/Steps/ProbeStep.cs", line)).Should().BeEmpty();
}
