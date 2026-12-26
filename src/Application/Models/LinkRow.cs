using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

namespace MultiMessengerAnalytics.Application.Models;

/// <param name="Index">The row's place among its host's links: a post may hold the same link twice.</param>
public sealed record LinkRow(int Index, DateTime MessageDate, string Sender, string Url)
{
    public static IReadOnlyList<LinkRow> Of(LinkHostAggregate host, IReadOnlyDictionary<string, string>? senderNames) =>
        [.. host.Links.Select((link, index) => new LinkRow(index, link.MessageDate, senderNames?.GetValueOrDefault(link.FromId) ?? string.Empty, link.Url))];
}
