using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;

namespace MultiMessengerAnalytics.E2ETests.Walk.Providers;

public sealed class SignalSession : ExportSession
{
    protected override ExportSignIn SignIn => ProviderSubjects.Signal.SignIn;
}
