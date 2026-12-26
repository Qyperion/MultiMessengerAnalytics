using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using MultiMessengerAnalytics.ConversationProvider.TelegramExport;
using MultiMessengerAnalytics.Hosting.Services;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;
using MultiMessengerAnalytics.UnitTests.DemoExport;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Security.Claims;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Hosting.Services;

public class DemoAccountTests(PreparedSmallWorld small) : IClassFixture<PreparedSmallWorld>
{
    [Fact]
    public async Task APreparedFolder_GivesEveryVisitorTheTokenOfItsAccount_WithTheAccountsOwnSettings()
    {
        // Arrange
        await using var host = DataFolderHost.Over(small.Folder, isDemo: true);
        var session = host.GetRequiredService<ISessionStore>().List().Single();
        var account = host.GetRequiredService<DemoAccount>();

        // Act
        await account.StartingAsync(TestContext.Current.CancellationToken);
        var token = await account.GetToken();

        // Assert
        var claims = host.GetRequiredService<IJwtService>().DecodeJwt(token!).Claims.ToDictionary(claim => claim.Type, claim => claim.Value);
        claims[ClaimTypes.Sid].Should().Be(session.SessionId);
        claims[CustomClaimTypes.Timezone].Should().Be(TestTimeZones.Kyiv.Id);
        claims[CustomClaimTypes.RegionalFormat].Should().Be("en-US");
        host.GetRequiredService<ISessionStore>().List().Single().LastUsedAt.Should().Be(session.LastUsedAt);
    }

    [Fact]
    public async Task ASignOutAndANewSignIn_LeaveTheTokenAsItWas()
    {
        // Arrange
        await using var host = DataFolderHost.Over(small.Folder, isDemo: true);
        var account = host.GetRequiredService<DemoAccount>();
        await account.StartingAsync(TestContext.Current.CancellationToken);
        var token = await account.GetToken();

        // Act
        await account.StoreToken("another");
        await account.ClearToken();

        // Assert
        (await account.GetToken()).Should().Be(token);
    }

    [Fact]
    public async Task AnEmptyFolder_StopsTheStart_WithTheCommandThatPreparesOne() =>
        (await RefusalOverAsync()).Message.Should()
            .Contain("holds none").And.Contain("dotnet run --project tests/DemoExport -- --data").And.Contain("Storage__RootDirectory");

    [Fact]
    public async Task AFolderOfTwoAccounts_StopsTheStart() =>
        (await RefusalOverAsync(Account("1"), Account("2"))).Message.Should().Contain("holds 2");

    [Fact]
    public async Task AnAccountBeforeItsFirstSetup_StopsTheStart_ForItsDialogWouldOpenToEveryVisitor()
    {
        // Arrange
        var account = Account("1");
        account.AwaitsFirstSetup = true;

        // Act & Assert
        (await RefusalOverAsync(account)).Message.Should().Contain("first setup");
    }

    [Fact]
    public async Task AnAccountWhoseChatsAreNotThere_StopsTheStart()
    {
        // Act
        var refusal = await RefusalOverAsync(Account("1"));

        // Assert
        refusal.Message.Should().Contain("does not open");
        refusal.InnerException.Should().NotBeNull();
    }

    private static SessionInfo Account(string id) => new()
    {
        SessionId = Guid.NewGuid().ToString(),
        ProviderName = TelegramExportConversationProviderInfo.Name,
        DecryptionKey = Guid.NewGuid().ToString(),
        AccountId = id,
        AccountName = $"Account {id}",
    };

    private static async Task<InvalidOperationException> RefusalOverAsync(params SessionInfo[] accounts)
    {
        using var directory = TemporaryDirectory.Create();
        await using (var app = DataFolderHost.Over(directory.DirectoryPath))
        {
            foreach (var account in accounts)
                app.GetRequiredService<ISessionStore>().Upsert(account);
        }

        await using var host = DataFolderHost.Over(directory.DirectoryPath, isDemo: true);
        var start = () => host.GetRequiredService<DemoAccount>().StartingAsync(TestContext.Current.CancellationToken);
        var refusal = (await start.Should().ThrowAsync<InvalidOperationException>()).Which;
        refusal.Message.Should().Contain(directory.DirectoryPath);
        (await host.GetRequiredService<DemoAccount>().GetToken()).Should().BeNull();
        return refusal;
    }
}
