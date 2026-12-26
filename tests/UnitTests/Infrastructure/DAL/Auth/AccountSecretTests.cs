using AwesomeAssertions;

using MultiMessengerAnalytics.Infrastructure.DAL.Auth;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.DAL.Auth;

public class AccountSecretTests
{
    private const string Secret = "a key — ключ";

    [Fact]
    public void ASecret_ReadsBackForWhoeverStoredIt()
    {
        // Act
        var isRead = AccountSecret.TryRead(AccountSecret.Protect(Secret), out var secret);

        // Assert
        isRead.Should().BeTrue();
        secret.Should().Be(Secret);
    }

    [Fact]
    public void OnWindows_TheStoredText_DoesNotGiveTheSecretAway()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Other systems have no store tied to the user.");

        // Act
        var stored = AccountSecret.Protect(Secret);

        // Assert
        stored.Should().StartWith("dpapi:").And.NotContain(Secret);
        Convert.FromBase64String(stored["dpapi:".Length..]).AsSpan().IndexOf(System.Text.Encoding.UTF8.GetBytes(Secret)).Should().Be(-1);
    }

    [Theory]
    [InlineData("dpapi:AQAAANCMnd8B")]
    [InlineData("dpapi:not base64")]
    [InlineData("dpapi:")]
    public void ASecretOfAnotherAccountOrComputer_IsNotRead(string stored)
    {
        // Act
        var isRead = AccountSecret.TryRead(stored, out var secret);

        // Assert
        isRead.Should().BeFalse();
        secret.Should().BeNull();
    }

    [Fact]
    public void ASecretStoredWithoutProtection_IsReadAsItIs()
    {
        // Act
        var isRead = AccountSecret.TryRead(Secret, out var secret);

        // Assert
        isRead.Should().BeTrue();
        secret.Should().Be(Secret);
    }
}
