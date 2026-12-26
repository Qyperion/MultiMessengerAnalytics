using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.Utilities.Extensions;

public static class UserExtensions
{
    extension(IEnumerable<User> users)
    {
        /// <summary>A name-less but identified user is kept; only a user without an id is unattributable.</summary>
        public IReadOnlyList<string> ToAttributableUserIds() =>
            users
                .Select(user => user.Id)
                .Where(id => !string.IsNullOrEmpty(id))
                .Distinct(StringComparer.Ordinal)
                .ToList();

        public IReadOnlySet<string> ToAttributableUserIdSet() =>
            users
                .Select(user => user.Id)
                .Where(id => !string.IsNullOrEmpty(id))
                .ToHashSet(StringComparer.Ordinal);

        public IReadOnlyDictionary<string, User> ToUserById() =>
            users
                .Where(user => !string.IsNullOrEmpty(user.Id))
                .DistinctBy(user => user.Id, StringComparer.Ordinal)
                .ToDictionary(user => user.Id, StringComparer.Ordinal);
    }
}
