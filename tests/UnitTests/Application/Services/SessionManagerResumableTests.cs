using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.Application.Services.SessionManagerFixture;

namespace MultiMessengerAnalytics.UnitTests.Application.Services;

public class SessionManagerResumableTests
{
    [Fact]
    public void SelectResumable_CollapsesSameAccountSessions_ToTheMostRecentlyUsed()
    {
        // Arrange
        var older = Session("web", "Остап", new DateTime(2026, 7, 10, 11, 0, 0, DateTimeKind.Utc));
        var newer = Session("desktop", "Остап", new DateTime(2026, 7, 13, 1, 53, 0, DateTimeKind.Utc));

        // Act
        var resumable = SessionManager.SelectResumable([older, newer]);

        // Assert
        resumable.Should().ContainSingle().Which.SessionId.Should().Be("desktop");
    }

    [Fact]
    public void SelectResumable_KeepsDistinctAccounts_MostRecentFirst_AndDropsPending()
    {
        // Arrange
        var telegram = Session("a", "Остап", new DateTime(2026, 7, 10, 0, 0, 0, DateTimeKind.Utc));
        var signal = Session("b", "Остап", new DateTime(2026, 7, 12, 0, 0, 0, DateTimeKind.Utc), provider: "Signal export");
        var pending = Session("c", "Остап", new DateTime(2026, 7, 14, 0, 0, 0, DateTimeKind.Utc), isPending: true);

        // Act
        var resumable = SessionManager.SelectResumable([telegram, signal, pending]);

        // Assert
        resumable.Select(session => session.SessionId).Should().Equal("b", "a");
    }

    [Fact]
    public void SelectResumable_KeepsSameNamedAccountsWithDifferentNumbersApart()
    {
        // Arrange
        var personal = Session("personal", "Остап", new DateTime(2026, 7, 10, 0, 0, 0, DateTimeKind.Utc), phone: "380111111111");
        var work = Session("work", "Остап", new DateTime(2026, 7, 12, 0, 0, 0, DateTimeKind.Utc), phone: "380222222222");

        // Act
        var resumable = SessionManager.SelectResumable([personal, work]);

        // Assert
        resumable.Select(session => session.SessionId).Should().Equal("work", "personal");
    }

    [Fact]
    public void SelectResumable_KeepsImportsThatCountNoOneAsTheOwnerApart_ThoughTheyShareAName()
    {
        // Arrange
        var first = Session("first", "Telegram export", new DateTime(2026, 7, 10, 0, 0, 0, DateTimeKind.Utc), provider: FileProvider, phone: string.Empty);
        // The session store hands an empty number back as null.
        var second = Session("second", "Telegram export", new DateTime(2026, 7, 12, 0, 0, 0, DateTimeKind.Utc), provider: FileProvider, phone: null!);

        // Act
        var resumable = SessionManager.SelectResumable([first, second]);

        // Assert
        resumable.Select(session => session.SessionId).Should().Equal("second", "first");
    }

    [Fact]
    public void SelectResumable_TellsNamelessSessionsApart_ByTheirIdFallbackLabel()
    {
        // Arrange & Act
        var first = new SessionInfo { SessionId = "11111111-aaaa", ProviderName = "Telegram", Phone = "1", LastUsedAt = DateTime.UtcNow };
        var second = new SessionInfo { SessionId = "22222222-bbbb", ProviderName = "Telegram", Phone = "2", LastUsedAt = DateTime.UtcNow };

        // Assert
        SessionManager.SelectResumable([first, second]).Should().HaveCount(2);
    }

    [Fact]
    public void SelectResumable_KeepsAccountsWithDifferentIdsApart_ThoughTheyShareANameAndHaveNoNumber()
    {
        // Arrange
        var first = OfAccount("first", "1001", "Остап", new DateTime(2026, 7, 10, 0, 0, 0, DateTimeKind.Utc));
        var second = OfAccount("second", "1002", "Остап", new DateTime(2026, 7, 12, 0, 0, 0, DateTimeKind.Utc));

        // Act
        var resumable = SessionManager.SelectResumable([first, second]);

        // Assert
        resumable.Select(session => session.SessionId).Should().Equal("second", "first");
    }

    [Fact]
    public void SelectResumable_CollapsesAnAccountById_AfterItWasRenamed()
    {
        // Arrange
        var older = OfAccount("older", "1001", "Остап", new DateTime(2026, 7, 10, 0, 0, 0, DateTimeKind.Utc));
        var newer = OfAccount("newer", "1001", "Остап Вишня", new DateTime(2026, 7, 12, 0, 0, 0, DateTimeKind.Utc));

        // Act
        var resumable = SessionManager.SelectResumable([older, newer]);

        // Assert
        resumable.Should().ContainSingle().Which.SessionId.Should().Be("newer");
    }

    [Fact]
    public void SelectResumable_KeepsTwoAccountsOfOneIdApart_AndTheSessionsOfEachTogether()
    {
        // Arrange
        var first = OfAccount("first", "1001", "Остап", new DateTime(2026, 7, 10, 0, 0, 0, DateTimeKind.Utc));
        var namesake = OfAccount("namesake", "1001", "Остап", new DateTime(2026, 7, 12, 0, 0, 0, DateTimeKind.Utc));
        var namesakeAgain = OfAccount("namesake-again", "1001", "Остап", new DateTime(2026, 7, 13, 0, 0, 0, DateTimeKind.Utc));
        namesake.NamesakeKey = namesakeAgain.NamesakeKey = "namesake";

        // Act
        var resumable = SessionManager.SelectResumable([first, namesake, namesakeAgain]);

        // Assert
        resumable.Select(session => session.SessionId).Should().Equal("namesake-again", "first");
    }

    [Fact]
    public void SelectResumable_KeepsTheSameIdOfDifferentProvidersApart()
    {
        // Arrange
        var telegram = OfAccount("telegram", "1001", "Остап", new DateTime(2026, 7, 10, 0, 0, 0, DateTimeKind.Utc));
        var export = OfAccount("export", "1001", "Остап", new DateTime(2026, 7, 12, 0, 0, 0, DateTimeKind.Utc), provider: FileProvider);

        // Act
        var resumable = SessionManager.SelectResumable([telegram, export]);

        // Assert
        resumable.Select(session => session.SessionId).Should().Equal("export", "telegram");
    }

    [Fact]
    public void SelectResumable_NeverMatchesAnAccountId_WithASessionIdThatReadsTheSame()
    {
        // Arrange
        var known = OfAccount("known", "7f3a", "Остап", new DateTime(2026, 7, 10, 0, 0, 0, DateTimeKind.Utc));
        var ownerless = Session("7f3a", "Telegram export", new DateTime(2026, 7, 12, 0, 0, 0, DateTimeKind.Utc), phone: string.Empty);

        // Act
        var resumable = SessionManager.SelectResumable([known, ownerless]);

        // Assert
        resumable.Select(session => session.SessionId).Should().Equal("7f3a", "known");
    }

    private static SessionInfo OfAccount(string id, string accountId, string account, DateTime lastUsedAt, string provider = "Telegram")
    {
        var session = Session(id, account, lastUsedAt, provider, phone: string.Empty);
        session.AccountId = accountId;
        return session;
    }
}
