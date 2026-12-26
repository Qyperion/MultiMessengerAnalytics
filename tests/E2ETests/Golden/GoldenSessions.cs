using MultiMessengerAnalytics.ConversationProvider.Synthetic;
using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.E2ETests.Walk;
using MultiMessengerAnalytics.TestData.Scenario;
using MultiMessengerAnalytics.TestData.Worlds;

namespace MultiMessengerAnalytics.E2ETests.Golden;

/// <summary>The hand-counted world signed in with its Telegram Desktop export.</summary>
public sealed class GoldenExportSession : ExportSession
{
    protected override ExportSignIn SignIn => ExportSignIn.Telegram(GoldenWorld.Create());
}

/// <summary>The hand-counted world as the made-up live messenger serves it.</summary>
public sealed class GoldenLiveSession : PhoneSession
{
    protected override SyntheticScenario Scenario => SyntheticScenarios.Golden;
}

/// <summary>The hand-counted world under an account of its own, whose settings the tests turn and put back while no
/// other class reads it.</summary>
public sealed class GoldenSettingsSession : ExportSession
{
    public static Person Owner { get; } = GoldenWorld.Owner with { Id = 7311 };

    protected override ExportSignIn SignIn => ExportSignIn.Telegram(GoldenWorld.Create(Owner));
}

/// <summary>The addresses of the hand-counted world's chats, the same in both sources.</summary>
internal static class GoldenChats
{
    private static readonly World World = GoldenWorld.Create();

    public static string LeoChat => Route(GoldenWorld.Leo.FullName);

    public static string Group => Route(GoldenWorld.GroupName);

    public static string Channel => Route(GoldenWorld.ChannelName);

    private static string Route(string name) => WalkSubjects.StatisticsRoute(WalkSubjects.ChatOf(World, name));
}
