using System.Globalization;

namespace MultiMessengerAnalytics.Infrastructure.Auth.Models;

public static class UserSettingsExtensions
{
    extension(UserSettings settings)
    {
        public string ToClaimValue() => ((uint)settings).ToString(CultureInfo.InvariantCulture);

        public bool Caches(UserSettings store) => settings.HasFlag(UserSettings.EnableCaching) && settings.HasFlag(store);

        public UserSettings With(UserSettings flag, bool on) => on ? settings | flag : settings & ~flag;
    }
}
