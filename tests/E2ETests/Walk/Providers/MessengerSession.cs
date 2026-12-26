using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;

namespace MultiMessengerAnalytics.E2ETests.Walk.Providers;

public sealed class MessengerSession : ExportSession
{
    protected override ExportSignIn SignIn => ProviderSubjects.Messenger.SignIn;
}
