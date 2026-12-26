using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class SavedAccountTests
{
    private static readonly TimeZoneInfo UtcPlusThree = TestTimeZones.WholeHours(3);

    private static readonly DateTime NowUtc = new(2026, 10, 28, 10, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("2026-10-28T08:00:00Z", "last used today")]
    [InlineData("2026-10-27T21:30:00Z", "last used today")]
    [InlineData("2026-10-27T20:30:00Z", "last used yesterday")]
    [InlineData("2026-10-20T12:00:00Z", "last used 20.10.2026")]
    public void LastUsed_CountsDaysInTheGivenZone_AndNamesAnOlderDayInTheRegionalFormat(string lastUsedUtc, string expected)
    {
        // Arrange
        var lastUsed = DateTime.Parse(lastUsedUtc, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal);

        // Act
        var text = SavedAccount.LastUsed(lastUsed, NowUtc, new ZoneTimeline(UtcPlusThree), CultureInfo.GetCultureInfo("uk-UA"));

        // Assert
        text.Should().Be(expected);
    }

    [Fact]
    public void LastUsed_ReadsALocalTimeAsTheSameMoment()
    {
        // Arrange
        var lastUsed = new DateTime(2026, 10, 27, 20, 30, 0, DateTimeKind.Utc).ToLocalTime();

        // Act
        var text = SavedAccount.LastUsed(lastUsed, NowUtc, new ZoneTimeline(UtcPlusThree), CultureInfo.InvariantCulture);

        // Assert
        text.Should().Be("last used yesterday");
    }

    [Fact]
    public void Of_DescribesTheAccountInItsOwnZoneAndFormat()
    {
        // Arrange
        var session = new SessionInfo
        {
            SessionId = "s1",
            ProviderName = "Telegram",
            AccountName = "Арина Тополя Тестова",
            Phone = "380001234515",
            LastUsedAt = new DateTime(2026, 10, 20, 12, 0, 0, DateTimeKind.Utc),
            Preferences = new Dictionary<string, string>
            {
                [CustomClaimTypes.Timezone] = TimeZoneClaim.ValueOf(UtcPlusThree),
                [CustomClaimTypes.RegionalFormat] = "en-US",
            },
            PhotoSrc = "data:image/jpeg;base64,AAAA",
        };

        // Act
        var account = SavedAccount.Of(session, NowUtc);

        // Assert
        account.Should().Be(new SavedAccount(
            "s1", "Арина Тополя Тестова", "Telegram · +380 •• ••• •• 15 · last used 10/20/2026", "data:image/jpeg;base64,AAAA")
        {
            ProviderName = "Telegram",
        });
    }

    [Fact]
    public void Of_AnImport_IsTagged_AndSaysWhereItsMessagesEndInsteadOfNamingTheProvider()
    {
        // Arrange
        var session = new SessionInfo
        {
            SessionId = "s2",
            ProviderName = "Telegram export",
            AccountName = "Арина Тополя",
            Phone = "380001234515",
            LastUsedAt = new DateTime(2026, 10, 28, 8, 0, 0, DateTimeKind.Utc),
            DataEndsAt = new DateTime(2026, 10, 15, 22, 30, 0, DateTimeKind.Utc),
            Preferences = new Dictionary<string, string>
            {
                [CustomClaimTypes.Timezone] = TimeZoneClaim.ValueOf(UtcPlusThree),
                [CustomClaimTypes.RegionalFormat] = "uk-UA",
            },
        };

        // Act
        var account = SavedAccount.Of(session, NowUtc, isImport: true);

        // Assert
        account.Should().Be(new SavedAccount(
            "s2", "Арина Тополя", "+380 •• ••• •• 15 · messages up to 16.10.2026 · last used today", null, IsImport: true)
        {
            ProviderName = "Telegram export",
        });
    }

    [Theory]
    [InlineData("Арина Тополя", "arina.topolia", "@arina.topolia · last used today", "Instagram export · @arina.topolia")]
    [InlineData("Арина Тополя", null, "last used today", "Instagram export")]
    [InlineData("Арина Верба", "arina.topolia", "last used today", "Instagram export")]
    public void AnImport_IsToldByItsUsername_OnlyBesideAnotherOfTheSameName(string otherName, string? userName, string details, string label)
    {
        // Arrange
        static SessionInfo Import(string id, string name, string provider = "Instagram export") =>
            new() { SessionId = id, ProviderName = provider, AccountName = name, LastUsedAt = NowUtc };
        var session = Import("s1", "Арина Тополя");
        session.UserName = userName;
        SessionInfo[] saved = [session, Import("s2", otherName), Import("s3", "Арина Тополя", provider: "Messenger export")];
        var hasNamesake = SavedAccount.HasNamesake(session, saved);

        // Act & Assert
        SavedAccount.Of(session, NowUtc, isImport: true, hasNamesake: hasNamesake).Details.Should().Be(details);
        SavedAccount.ImportLabel(session, hasNamesake).Should().Be(label);
    }

    [Fact]
    public void Of_AnImportThatWouldNotOpen_SaysWhyInPlaceOfWhenItWasLastUsed_AndOffersToImportAgain()
    {
        // Arrange
        var session = new SessionInfo
        {
            SessionId = "s2",
            ProviderName = "Signal export",
            AccountName = "Taras Synth",
            LastUsedAt = new DateTime(2026, 10, 28, 8, 0, 0, DateTimeKind.Utc),
            DataEndsAt = new DateTime(2023, 2, 9, 12, 0, 0, DateTimeKind.Utc),
            Preferences = new Dictionary<string, string>
            {
                [CustomClaimTypes.Timezone] = TimeZoneClaim.ValueOf(UtcPlusThree),
                [CustomClaimTypes.RegionalFormat] = "uk-UA",
            },
        };

        // Act
        var account = SavedAccount.Of(session, NowUtc, isImport: true, notOpened: true);

        // Assert
        account.Details.Should().Be("Its chats can no longer be read here · messages up to 09.02.2023");
        account.GoText.Should().Be("Import again →");
        account.Hint.Should().Be("Import the export again to bring its chats back to this account.");
    }

    [Fact]
    public void Of_ASignInThatWouldNotOpen_SaysWhy_AndOffersToSignInAgain()
    {
        // Arrange
        var session = new SessionInfo
        {
            SessionId = "s1",
            ProviderName = "Telegram",
            AccountName = "Арина Тополя",
            Phone = "380001234515",
            LastUsedAt = new DateTime(2026, 10, 20, 12, 0, 0, DateTimeKind.Utc),
        };

        // Act
        var account = SavedAccount.Of(session, NowUtc, notOpened: true);

        // Assert
        account.Details.Should().Be("Its sign-in no longer works here · Telegram · +380 •• ••• •• 15");
        account.GoText.Should().Be("Sign in again →");
        account.Hint.Should().Be("Sign in again to come back to this account.");
    }

    [Fact]
    public void Of_AnAccountThatOpens_GoesOnWithoutAHint()
    {
        // Act
        var account = SavedAccount.Of(new SessionInfo { SessionId = "s1", ProviderName = "Telegram" }, NowUtc);

        // Assert
        account.NotOpened.Should().BeFalse();
        account.GoText.Should().Be("Continue →");
        account.Hint.Should().BeNull();
    }

    [Fact]
    public void Of_AnAccountWhoseConnectionDropped_ContinuesAsUsual_AndSaysWhatHappened()
    {
        // Arrange
        var session = new SessionInfo
        {
            SessionId = "s1",
            ProviderName = "Telegram",
            Phone = "380001234515",
            LastUsedAt = NowUtc,
        };

        // Act
        var account = SavedAccount.Of(session, NowUtc, connectionDropped: true);

        // Assert
        account.Details.Should().Be("Telegram · +380 •• ••• •• 15 · last used today");
        account.GoText.Should().Be("Continue →");
        account.Hint.Should().Be(
            "The connection dropped while this account was opening. Check your internet connection, then continue.");
    }

    [Fact]
    public void ImportLabel_SaysItIsAnExportAndWhereItsMessagesEnd_InTheAccountsZoneAndFormat()
    {
        // Arrange
        var session = new SessionInfo
        {
            SessionId = "s2",
            ProviderName = "Telegram export",
            DataEndsAt = new DateTime(2026, 10, 15, 22, 30, 0, DateTimeKind.Utc),
            Preferences = new Dictionary<string, string>
            {
                [CustomClaimTypes.Timezone] = TimeZoneClaim.ValueOf(UtcPlusThree),
                [CustomClaimTypes.RegionalFormat] = "uk-UA",
            },
        };

        // Act & Assert
        SavedAccount.ImportLabel(session).Should().Be("Telegram export · messages up to 16.10.2026");
    }

    [Fact]
    public void ImportLabel_WhenTheDataEndsOnADayOfAZonePeriod_DatesItInThePeriodsZone()
    {
        // Arrange — 22:30 UTC is the next day three hours east and still the same one in UTC.
        var session = new SessionInfo
        {
            SessionId = "s3",
            ProviderName = "Telegram export",
            DataEndsAt = new DateTime(2026, 10, 15, 22, 30, 0, DateTimeKind.Utc),
            Preferences = new Dictionary<string, string>
            {
                [CustomClaimTypes.Timezone] = TimeZoneClaim.ValueOf(UtcPlusThree),
                [CustomClaimTypes.ZonePeriods] = "2026-10-01..2026-10-31=UTC",
                [CustomClaimTypes.RegionalFormat] = "uk-UA",
            },
        };

        // Act & Assert
        SavedAccount.ImportLabel(session).Should().Be("Telegram export · messages up to 15.10.2026");
    }

    [Fact]
    public void ImportLabel_WithoutAnEndDate_SaysOnlyThatItIsAnExport()
    {
        // Arrange
        var session = new SessionInfo { SessionId = "s3", ProviderName = "Telegram export" };

        // Act & Assert
        SavedAccount.ImportLabel(session).Should().Be("Telegram export");
    }

    [Fact]
    public void Of_AnImportWithoutMessages_IsTaggedWithoutADate()
    {
        // Arrange
        var session = new SessionInfo
        {
            SessionId = "s3",
            ProviderName = "Telegram export",
            AccountName = "Арсеній",
            LastUsedAt = new DateTime(2026, 10, 28, 8, 0, 0, DateTimeKind.Utc),
            Preferences = new Dictionary<string, string> { [CustomClaimTypes.Timezone] = TimeZoneClaim.ValueOf(UtcPlusThree) },
        };

        // Act
        var account = SavedAccount.Of(session, NowUtc, isImport: true);

        // Assert
        account.Details.Should().Be("last used today");
        account.IsImport.Should().BeTrue();
    }

    [Fact]
    public void Of_LeavesOutAHiddenNumber_AndAMissingPhoto()
    {
        // Arrange
        var session = new SessionInfo
        {
            SessionId = "s1",
            ProviderName = "Telegram",
            AccountName = "Остап",
            LastUsedAt = NowUtc,
            Preferences = new Dictionary<string, string> { [CustomClaimTypes.Timezone] = TimeZoneClaim.ValueOf(UtcPlusThree) },
            PhotoSrc = "",
        };

        // Act
        var account = SavedAccount.Of(session, NowUtc);

        // Assert
        account.Details.Should().Be("Telegram · last used today");
        account.PhotoSrc.Should().BeNull();
    }
}
