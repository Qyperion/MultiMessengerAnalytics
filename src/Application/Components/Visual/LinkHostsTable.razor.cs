using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class LinkHostsTableComponent : ComponentBase
{
    private readonly Dictionary<LinkHostAggregate, IReadOnlyList<LinkRow>> _linksByHost = [];
    private IReadOnlyList<LinkHostAggregate>? _shownHosts;
    private IReadOnlyDictionary<string, string>? _shownSenderNames;

    [Parameter, EditorRequired]
    public IReadOnlyList<LinkHostAggregate> Hosts { get; set; } = [];

    [Parameter]
    public IReadOnlyDictionary<string, string>? SenderNames { get; set; }

    protected bool ShowsSender => SenderNames is not null;

    protected override void OnParametersSet()
    {
        if (ReferenceEquals(Hosts, _shownHosts) && ReferenceEquals(SenderNames, _shownSenderNames))
            return;

        _linksByHost.Clear();
        _shownHosts = Hosts;
        _shownSenderNames = SenderNames;
    }

    protected IReadOnlyList<LinkRow> LinksOf(LinkHostAggregate host)
    {
        if (!_linksByHost.TryGetValue(host, out var links))
            _linksByHost[host] = links = LinkRow.Of(host, SenderNames);

        return links;
    }
}
