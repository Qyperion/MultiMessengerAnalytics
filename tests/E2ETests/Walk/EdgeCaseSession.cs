using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.TestData.Worlds;

namespace MultiMessengerAnalytics.E2ETests.Walk;

/// <summary>The account holding every chat rendering tends to break on, signed in once for their walk.</summary>
public sealed class EdgeCaseSession : ExportSession
{
    protected override ExportSignIn SignIn => ExportSignIn.Telegram(EdgeCases.World());
}
