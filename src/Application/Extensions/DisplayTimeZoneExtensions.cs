using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

namespace MultiMessengerAnalytics.Application.Extensions;

/// <summary>The one projection of the provider's UTC instants onto the user's zones: the Settings zone, and on the days
/// of a period the zone of that period.</summary>
public static class DisplayTimeZoneExtensions
{
    extension(DateTime timestamp)
    {
        /// <summary>An Unspecified instant counts as UTC (provider convention); the result is an Unspecified wall-clock
        /// value.</summary>
        public DateTime ToZone(TimeZoneInfo timeZone) => TimeZoneInfo.ConvertTimeFromUtc(timestamp.AsUtc(), timeZone);

        /// <summary>Into the zone the timeline gives the instant itself.</summary>
        /// <inheritdoc cref="ToZone(TimeZoneInfo)"/>
        public DateTime ToZone(ZoneTimeline zones)
        {
            var utc = timestamp.AsUtc();
            return TimeZoneInfo.ConvertTimeFromUtc(utc, zones.ZoneAt(utc));
        }

        private DateTime AsUtc() => timestamp.Kind == DateTimeKind.Local
            ? timestamp.ToUniversalTime()
            : DateTime.SpecifyKind(timestamp, DateTimeKind.Utc);
    }

    extension(ScopedAppState? appState)
    {
        /// <summary>The Settings zone alone: what a file without zones is read in. A moment is shown through
        /// <see cref="ZoneTimeline"/>.</summary>
        public TimeZoneInfo DefaultTimeZone => appState?.UserPrincipal?.Timezone ?? TimeZoneInfo.Utc;

        public ZoneTimeline ZoneTimeline => appState?.UserPrincipal?.ZoneTimeline ?? ZoneTimeline.Utc;

        public DateTime ToDisplayTime(DateTime timestamp) => timestamp.ToZone(appState.ZoneTimeline);

        public DateTime? ToDisplayTime(DateTime? timestamp) => timestamp is { } instant ? appState.ToDisplayTime(instant) : null;

        public string? ListDay(DateTime? utc) => DateFormat.Day(appState.ToDisplayTime(utc));
    }
}
