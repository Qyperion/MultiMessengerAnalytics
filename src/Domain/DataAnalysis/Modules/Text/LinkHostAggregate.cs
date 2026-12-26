namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

public class LinkHostAggregate(string host, LinkInfo[] links)
{
    public string Host { get; } = host;
    public LinkInfo[] Links { get; } = links;
    public int LinksCount => Links.Length;
}
