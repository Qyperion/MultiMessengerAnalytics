using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;

namespace MultiMessengerAnalytics.E2ETests.Walk;

/// <summary>The account of the generated world the walks go through, signed in once for them.</summary>
public sealed class SmallWorldSession : ExportSession
{
    protected override ExportSignIn SignIn => ExportSignIn.Telegram(WalkSubjects.SmallWorld);
}
