using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;

namespace MultiMessengerAnalytics.E2ETests.Walk.Providers;

public sealed class WhatsAppSession : ExportSession
{
    protected override ExportSignIn SignIn => ProviderSubjects.WhatsApp.SignIn;
}
