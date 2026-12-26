using AwesomeAssertions;

using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.Auth.Models;

public class UserSettingsExtensionsTests
{
    [Theory]
    [InlineData(UserSettings.EnableCaching | UserSettings.CacheMessages, true)]
    [InlineData(UserSettings.CacheMessages, false)]
    [InlineData(UserSettings.EnableCaching | UserSettings.CachePhotos, false)]
    [InlineData(UserSettings.None, false)]
    public void Caches_NeedsCachingAsAWholeAndTheStoresOwnSwitch(UserSettings settings, bool expected)
    {
        // Act & Assert
        settings.Caches(UserSettings.CacheMessages).Should().Be(expected);
    }

    [Theory]
    [InlineData(UserSettings.CachePhotos, true, UserSettings.CachePhotos | UserSettings.CacheMessages)]
    [InlineData(UserSettings.CachePhotos | UserSettings.CacheMessages, true, UserSettings.CachePhotos | UserSettings.CacheMessages)]
    [InlineData(UserSettings.CachePhotos | UserSettings.CacheMessages, false, UserSettings.CachePhotos)]
    [InlineData(UserSettings.CachePhotos, false, UserSettings.CachePhotos)]
    public void With_TurnsOnlyTheGivenFlagOnOrOff(UserSettings settings, bool on, UserSettings expected)
    {
        // Act & Assert
        settings.With(UserSettings.CacheMessages, on).Should().Be(expected);
    }
}
