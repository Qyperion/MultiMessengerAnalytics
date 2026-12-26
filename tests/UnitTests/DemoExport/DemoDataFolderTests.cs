using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.Global;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.DemoExport;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.TestData.Generation;
using MultiMessengerAnalytics.TestData.Scenario;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.DemoExport;

public sealed class PreparedSmallWorld : IAsyncLifetime
{
    private readonly TemporaryDirectory _directory = TemporaryDirectory.Create(createDirectory: false);

    public string Folder => _directory.DirectoryPath;

    public PreparedDemo Demo { get; private set; } = null!;

    public async ValueTask InitializeAsync() =>
        Demo = await DemoDataFolder.PrepareAsync(Folder, WorldGenerator.Create(WorldGenerator.StandardSeed, languages: WorldLanguages.English));

    public ValueTask DisposeAsync()
    {
        _directory.Dispose();
        return ValueTask.CompletedTask;
    }
}

public class DemoDataFolderTests(PreparedSmallWorld small) : IClassFixture<PreparedSmallWorld>
{
    [Fact]
    public void ThePreparedFolder_HoldsOneAccount_PastItsFirstSetup_WithItsZoneFormatDayStartAndFullView()
    {
        // Arrange
        using var host = DataFolderHost.Over(small.Folder);
        using var circuit = host.CreateScope();
        var sessions = circuit.ServiceProvider.GetRequiredService<ISessionManager>();

        // Act
        var session = sessions.ListSessions().Should().ContainSingle().Subject;

        // Assert
        sessions.ListResumableSessions().Should().ContainSingle();
        session.IsPending.Should().BeFalse();
        session.AwaitsFirstSetup.Should().BeFalse();
        session.AccountName.Should().Be(WorldGenerator.Owner.FullName);
        session.Preferences[CustomClaimTypes.Timezone].Should().Be(TestTimeZones.Kyiv.Id);
        session.Preferences[CustomClaimTypes.RegionalFormat].Should().Be("en-US");
        StatisticsSettings.Parse(session.Preferences[CustomClaimTypes.StatisticsSettings]).DayStartHour.Should().Be(4);
        session.Preferences[CustomClaimTypes.UserSettings].Should().Be(UserSettings.Default.ToClaimValue());
    }

    [Fact]
    public async Task TheDesktopHost_FindsTheAccountSignedIn()
    {
        // Arrange
        await using var host = DataFolderHost.Over(small.Folder, isDesktop: true);

        // Act
        var token = await host.GetRequiredService<IAuthTokenStore>().GetToken();

        // Assert
        var signedIn = await new JsonWebTokenHandler().ValidateTokenAsync(token, host.GetRequiredService<TokenValidationParameters>());
        signedIn.Exception.Should().BeNull();
        signedIn.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(DialogKind.Private)]
    [InlineData(DialogKind.Group)]
    public async Task TheSummaries_AreCurrent_ForAVisitorWhoseBrowserIsInAnotherZone(DialogKind scope)
    {
        // Arrange
        using var host = DataFolderHost.Over(small.Folder);
        await using var circuit = host.CreateAsyncScope();
        var appState = await OpenAsync(circuit.ServiceProvider, browserZone: TestTimeZones.WholeHours(-5));

        // Act
        var stored = await circuit.ServiceProvider.GetRequiredService<IGlobalSummaryStore>().GetAll(scope, TestContext.Current.CancellationToken);

        // Assert
        stored.Count.Should().BePositive().And.Be(scope == DialogKind.Private ? small.Demo.GlobalPrivateChats : small.Demo.GlobalGroups);
        GlobalScopeCache.FreshnessOf(stored, scope, appState).HasStale.Should().BeFalse();
    }

    [Fact]
    public async Task AFolderWithSomethingInIt_IsRefused_AndLeftAsItWas()
    {
        // Arrange
        using var folder = TemporaryDirectory.Create();
        await File.WriteAllTextAsync(folder.GetFilePath("auth.db"), "someone's account", TestContext.Current.CancellationToken);

        // Act
        int exitCode = await Program.Main(["--data", folder.DirectoryPath, "--size", "Small"]);

        // Assert
        exitCode.Should().Be(2);
        Directory.EnumerateFileSystemEntries(folder.DirectoryPath).Should().ContainSingle();
        (await File.ReadAllTextAsync(folder.GetFilePath("auth.db"), TestContext.Current.CancellationToken)).Should().Be("someone's account");
    }

    [Fact]
    public async Task AnExportWrittenOverAFile_IsRefused_AndTheFileLeftAsItWas()
    {
        // Arrange
        using var folder = TemporaryDirectory.Create();
        await File.WriteAllTextAsync(folder.GetFilePath("result.json"), "someone's export", TestContext.Current.CancellationToken);

        // Act
        int exitCode = await Program.Main(["--out", folder.GetFilePath("result.json"), "--size", "Small"]);

        // Assert
        exitCode.Should().Be(2);
        (await File.ReadAllTextAsync(folder.GetFilePath("result.json"), TestContext.Current.CancellationToken)).Should().Be("someone's export");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task APreparationThatFails_LeavesNothingBehind(bool folderExisted)
    {
        // Arrange
        using var folder = TemporaryDirectory.Create(createDirectory: folderExisted);
        var worldNoExportCanBeMadeOf = new World(WorldGenerator.Owner, []);

        // Act
        var prepare = () => DemoDataFolder.PrepareAsync(folder.DirectoryPath, worldNoExportCanBeMadeOf);

        // Assert
        await prepare.Should().ThrowAsync<Exception>();
        Directory.Exists(folder.DirectoryPath).Should().Be(folderExisted);
        DemoDataFolder.IsFree(folder.DirectoryPath).Should().BeTrue();
    }

    private static async Task<ScopedAppState> OpenAsync(IServiceProvider circuit, TimeZoneInfo browserZone)
    {
        var sessions = circuit.GetRequiredService<ISessionManager>();
        var session = sessions.ListSessions().Single();
        await sessions.ActivateSession(session.SessionId, browserZone);
        var principal = circuit.GetRequiredService<IUserWrapper>().User!;
        var provider = await circuit.GetRequiredService<IDataProviderLocator>()
            .Locate(session.SessionId, session.ProviderName, cancellationToken: TestContext.Current.CancellationToken);
        var conversations = await provider.GetUserConversations(TestContext.Current.CancellationToken);

        var appState = circuit.GetRequiredService<ScopedAppState>();
        appState.UserPrincipal = principal;
        appState.StatisticsSettings = StatisticsSettings.Parse(principal.StatisticsSettingsJson);
        appState.Services.DataProvider = provider;
        appState.Services.CacheService = SessionScopedCacheService.Create(
            circuit.GetRequiredService<IServiceScopeFactory>(), principal, session.SessionId);
        appState.Dialogs = [.. conversations.Dialogs];
        appState.Chats = [.. conversations.Chats];
        return appState;
    }
}
