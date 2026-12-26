using AwesomeAssertions;

using LiteDB;

using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Auth;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.DAL.Auth;

public class LiteDbSessionStoreTests
{
    // Marked as protected, but by no one this test runs as.
    private const string OthersSecret = "dpapi:AQAAANCMnd8B";

    [Fact]
    public void Upsert_ThenGetAcrossReopen_KeepsThePreferencesTheFirstSetupFlagAndTheAccountId()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        var writeStore = new LiteDbSessionStore(database.Open());
        writeStore.Upsert(new SessionInfo
        {
            SessionId = "s1",
            ProviderName = "Telegram",
            AccountName = "Остап",
            AccountId = TestPeople.OwnerId,
            Preferences = new Dictionary<string, string>
            {
                [CustomClaimTypes.UserSettings] = "4",
                [CustomClaimTypes.RegionalFormat] = "uk-UA",
            },
            AwaitsFirstSetup = true,
            PhotoSrc = "data:image/jpeg;base64,AAAA",
            DataEndsAt = new DateTime(2026, 11, 16, 9, 30, 0, DateTimeKind.Utc),
        });

        // Act
        var readStore = new LiteDbSessionStore(database.Open());
        var session = readStore.Get("s1")!;

        // Assert
        session.Preferences.Should().BeEquivalentTo(new Dictionary<string, string>
        {
            [CustomClaimTypes.UserSettings] = "4",
            [CustomClaimTypes.RegionalFormat] = "uk-UA",
        });
        session.AwaitsFirstSetup.Should().BeTrue();
        session.PhotoSrc.Should().Be("data:image/jpeg;base64,AAAA");
        session.AccountId.Should().Be(TestPeople.OwnerId);
        session.DataEndsAt!.Value.ToUniversalTime().Should().Be(new DateTime(2026, 11, 16, 9, 30, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void AnAccountWithoutANameOrANumber_ReadsBackWithEmptyOnes_NotNull()
    {
        // Arrange — an import that counts no author as the user's has neither.
        using var database = TemporaryLiteDatabase.Create();
        new LiteDbSessionStore(database.Open()).Upsert(new SessionInfo { SessionId = "s1", ProviderName = "Telegram export" });

        // Act
        var session = new LiteDbSessionStore(database.Open()).List().Single();

        // Assert
        session.Phone.Should().BeEmpty();
        session.AccountName.Should().BeEmpty();
    }

    [Fact]
    public void Upsert_WritesTheDocumentAuthDbHasAlwaysHeld()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        var store = new LiteDbSessionStore(database.Open());

        // Act
        store.Upsert(new SessionInfo
        {
            SessionId = "s1",
            ProviderName = "Telegram export",
            DecryptionKey = "key",
            CreatedAt = new DateTime(2026, 11, 1, 8, 0, 0, DateTimeKind.Utc),
            LastUsedAt = new DateTime(2026, 11, 2, 9, 0, 0, DateTimeKind.Utc),
            Preferences = new Dictionary<string, string> { [CustomClaimTypes.Timezone] = "Europe/Kyiv" },
        });
        var document = database.Open().GetCollection("sessions").FindById("s1");
        AccountSecret.TryRead(document["DecryptionKey"].AsString, out var key).Should().BeTrue();
        document["DecryptionKey"] = key;

        // Assert
        JsonSerializer.Serialize(document).Should().Be(
            """{"_id":"s1","ProviderName":"Telegram export","DecryptionKey":"key","AccountName":null,"Phone":null,"CreatedAt":"""
            + """{"$date":"2026-11-01T08:00:00.0000000Z"},"LastUsedAt":{"$date":"2026-11-02T09:00:00.0000000Z"},"IsPending":"""
            + """false,"Preferences":{"Timezone":"Europe/Kyiv"},"AwaitsFirstSetup":false}""");
    }

    [Fact]
    public void ADocumentAuthDbHolds_ReadsBackWhole()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        database.Open().GetCollection("sessions").Insert(new BsonDocument
        {
            ["_id"] = "s1",
            ["ProviderName"] = "Telegram",
            ["DecryptionKey"] = "key",
            ["AccountName"] = BsonValue.Null,
            ["Phone"] = "+380",
            ["AccountId"] = TestPeople.OwnerId,
            ["CreatedAt"] = new DateTime(2026, 11, 1, 8, 0, 0, DateTimeKind.Utc),
            ["LastUsedAt"] = new DateTime(2026, 11, 2, 9, 0, 0, DateTimeKind.Utc),
            ["IsPending"] = true,
            ["Preferences"] = new BsonDocument { [CustomClaimTypes.Timezone] = "Europe/Kyiv" },
            ["AwaitsFirstSetup"] = true,
            ["PhotoSrc"] = "data:image/png;base64,AAAA",
            ["DataEndsAt"] = new DateTime(2026, 11, 3, 10, 0, 0, DateTimeKind.Utc),
        });

        // Act
        var session = new LiteDbSessionStore(database.Open()).Get("s1")!;

        // Assert
        session.Should().BeEquivalentTo(new SessionInfo
        {
            SessionId = "s1",
            ProviderName = "Telegram",
            DecryptionKey = "key",
            AccountName = string.Empty,
            Phone = "+380",
            AccountId = TestPeople.OwnerId,
            CreatedAt = new DateTime(2026, 11, 1, 8, 0, 0, DateTimeKind.Utc),
            LastUsedAt = new DateTime(2026, 11, 2, 9, 0, 0, DateTimeKind.Utc),
            IsPending = true,
            Preferences = new Dictionary<string, string> { [CustomClaimTypes.Timezone] = "Europe/Kyiv" },
            AwaitsFirstSetup = true,
            PhotoSrc = "data:image/png;base64,AAAA",
            DataEndsAt = new DateTime(2026, 11, 3, 10, 0, 0, DateTimeKind.Utc),
        }, options => options
            .Using<DateTime>(context => context.Subject.ToUniversalTime().Should().Be(context.Expectation)).WhenTypeIs<DateTime>()
            .Using<DateTime?>(context => context.Subject?.ToUniversalTime().Should().Be(context.Expectation)).WhenTypeIs<DateTime?>());
    }

    [Fact]
    public void ASessionWhoseKeyAnotherWindowsAccountStored_StaysListed_AndASaveKeepsItsStoredKey()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        var documents = database.Open().GetCollection("sessions");
        documents.Insert(new BsonDocument { ["_id"] = "s1", ["ProviderName"] = "Telegram", ["DecryptionKey"] = OthersSecret });
        var store = new LiteDbSessionStore(database.Open());

        // Act
        var session = store.List().Single();
        session.AccountName = "Остап";
        store.Upsert(session);

        // Assert
        session.IsKeyLost.Should().BeTrue();
        store.Get("s1")!.IsKeyLost.Should().BeTrue();
        documents.FindById("s1")["DecryptionKey"].AsString.Should().Be(OthersSecret);
    }

    [Fact]
    public void ASessionGivenANewKey_IsReadWithIt()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        database.Open().GetCollection("sessions").Insert(new BsonDocument { ["_id"] = "s1", ["DecryptionKey"] = OthersSecret });
        var store = new LiteDbSessionStore(database.Open());
        var session = store.Get("s1")!;

        // Act
        session.DecryptionKey = "new-key";
        session.IsKeyLost = false;
        store.Upsert(session);

        // Assert
        store.Get("s1").Should().BeEquivalentTo(new { DecryptionKey = "new-key", IsKeyLost = false });
    }

    [Fact]
    public void Upsert_ThenGetAcrossReopen_KeepsAPendingSignInPending()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        new LiteDbSessionStore(database.Open()).Upsert(new SessionInfo { SessionId = "s1", ProviderName = "Telegram", IsPending = true });

        // Act
        var session = new LiteDbSessionStore(database.Open()).Get("s1")!;

        // Assert
        session.IsPending.Should().BeTrue();
    }
}
