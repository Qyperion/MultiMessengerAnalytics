namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

public class LinkInfo(string url, string host)
{
    public string Url { get; } = url;
    public string Host { get; } = host;
    public DateTime MessageDate { get; set; }
    public string FromId { get; set; } = string.Empty;
}
