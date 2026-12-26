using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.TestData.Worlds;

namespace MultiMessengerAnalytics.E2ETests.Walk;

/// <summary>The account with more chats of each kind than a list's page holds, signed in once for the lists' tests.</summary>
public sealed class CrowdedListsSession : ExportSession
{
    protected override ExportSignIn SignIn => ExportSignIn.Telegram(CrowdedLists.Create());
}
