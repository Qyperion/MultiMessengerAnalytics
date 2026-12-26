using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Utilities;

/// <summary>
/// Display only: a name-less account's <see cref="User.FullName"/> keeps its raw id as a distinct key, and only the
/// display writes it "No name · id".
/// </summary>
public static class MemberDisplayName
{
    public const string NoName = User.NoName;

    public static string Of(User user) => Of(user.FullName, user.Id);

    public static string Of(DtoUser user) => OfProviderName(user.FullName, user.Id);

    public static string OfScope(UserMessagesStatistics scope) =>
        scope.User is { } user ? Of(user) : ChartStatistics.AllSeriesName;

    /// <summary>Idempotent: a name already written "No name · {id}" stays as it is.</summary>
    public static string Of(string name, string? id) =>
        !string.IsNullOrEmpty(id) && name == id ? User.NamelessDisplayName(id) : name;

    /// <summary>The provider leaves a name-less name empty; <see cref="User.FullName"/> holds the id.</summary>
    public static string OfProviderName(string? name, string id) => Of(name is { Length: > 0 } ? name : id, id);

    public static string OfResult(string? name, string userId) =>
        Of(string.IsNullOrWhiteSpace(name) ? userId : name, userId);

    public static string FromMap(IReadOnlyDictionary<string, string> nameById, string userId) =>
        nameById.TryGetValue(userId, out var name) && !string.IsNullOrWhiteSpace(name) ? name : Placeholder.Missing;

    extension(ConversationDescriptor conversation)
    {
        public string? DisplayTitle => conversation.Recipient is { } partner ? Of(partner) : conversation.Title;
    }

    public static string? NamelessIdOf(string name, string? id) =>
        !string.IsNullOrEmpty(id) && (name == id || name == User.NamelessDisplayName(id)) ? id : null;
}
