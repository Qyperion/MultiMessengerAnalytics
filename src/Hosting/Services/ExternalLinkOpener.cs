using MultiMessengerAnalytics.Application.Services;

namespace MultiMessengerAnalytics.Hosting.Services;

public class ExternalLinkOpener : IExternalLinkOpener
{
    public virtual bool OpensInSystemBrowser => false;

    public virtual Task OpenAsync(string url) =>
        throw new NotSupportedException("A browser page opens an external link in a new tab itself.");
}
