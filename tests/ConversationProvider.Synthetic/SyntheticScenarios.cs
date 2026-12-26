using MultiMessengerAnalytics.TestData.Generation;
using MultiMessengerAnalytics.TestData.Scenario;
using MultiMessengerAnalytics.TestData.Worlds;

namespace MultiMessengerAnalytics.ConversationProvider.Synthetic;

/// <summary>The accounts of the made-up messenger, one per scenario, each signed in to with its own number. Each sign-in
/// is a session of its own, with its own world and counters, so scenarios never get in each other's way. The numbers
/// use a country code no country has.</summary>
public static class SyntheticScenarios
{
    /// <summary>The code every number is sent.</summary>
    public const string Code = "24680";

    /// <summary>The password of the accounts that ask for one.</summary>
    public const string Password = "lumen-test-password";

    public const string PasswordHint = "the test password";

    public const int FaultedPage = 2;

    public const int BreaksOfAPage = 2;

    public static TimeSpan SlowPageDelay { get; } = TimeSpan.FromMilliseconds(300);

    /// <summary>Longer than a reload of the page takes, so a page can be reloaded while its lists are on their way.</summary>
    public static TimeSpan SlowListDelay { get; } = TimeSpan.FromSeconds(3);

    /// <summary>A few seconds: loading sits it out.</summary>
    public static TimeSpan ThrottleWait { get; } = TimeSpan.FromSeconds(3);

    /// <summary>Longer than loading waits, so it gives up at once with a sentence for people.</summary>
    public static TimeSpan ListWait { get; } = TimeSpan.FromMinutes(10);

    /// <summary>A second click of the same moment finds the refresh still going, however slow the machine.</summary>
    public static TimeSpan RefreshDelay { get; } = TimeSpan.FromMilliseconds(500);

    /// <summary>The chat the failing scenarios fail.</summary>
    public static Person FailingChatPartner => WorldGenerator.FadedPartner;

    public static SyntheticScenario Normal { get; } = new("Normal", "+9990000001", SyntheticFault.None) { AccountId = 900_001 };

    public static SyntheticScenario Guarded { get; } = new("Guarded", "+9990000002", SyntheticFault.None) { AccountId = 900_002, AsksForPassword = true };

    public static SyntheticScenario Slow { get; } = new("Slow", "+9990000003", SyntheticFault.SlowPages) { AccountId = 900_003 };

    public static SyntheticScenario Throttled { get; } = new("Throttled", "+9990000004", SyntheticFault.ThrottledPage) { AccountId = 900_004 };

    public static SyntheticScenario Interrupted { get; } = new("Interrupted", "+9990000005", SyntheticFault.BrokenPage) { AccountId = 900_005 };

    public static SyntheticScenario ChatFailsFirst { get; } = new("Flaky", "+9990000006", SyntheticFault.ChatFailsFirst) { AccountId = 900_006 };

    public static SyntheticScenario ChatFailsAlways { get; } = new("Broken", "+9990000007", SyntheticFault.ChatFailsAlways) { AccountId = 900_007 };

    public static SyntheticScenario ListFailsFirst { get; } = new("Unlisted", "+9990000008", SyntheticFault.ListFailsFirst) { AccountId = 900_008 };

    public static SyntheticScenario OptionalFails { get; } = new("Faceless", "+9990000009", SyntheticFault.OptionalCallsFail) { AccountId = 900_009 };

    public static SyntheticScenario GrowsOnRefresh { get; } = new("Growing", "+9990000010", SyntheticFault.GrowsOnRefresh) { AccountId = 900_010 };

    public static SyntheticScenario UnexpectedFailure { get; } = new("Faulty", "+9990000011", SyntheticFault.UnexpectedListFailure) { AccountId = 900_011 };

    /// <summary>Named as the hand-counted world's owner is, so the owner reads the same as in that world's export.</summary>
    public static SyntheticScenario Golden { get; } = new("Quill", "+9990000012", SyntheticFault.None) { AccountId = 900_012, World = GoldenWorld.Create() };

    public static IReadOnlyList<SyntheticScenario> All { get; } =
    [
        Normal, Guarded, Slow, Throttled, Interrupted, ChatFailsFirst, ChatFailsAlways, ListFailsFirst, OptionalFails, GrowsOnRefresh,
        UnexpectedFailure, Golden,
    ];

    /// <summary>Null for a number no scenario has. Spaces, dashes and brackets do not count.</summary>
    public static SyntheticScenario? ByPhone(string? phone) =>
        phone is null ? null : All.FirstOrDefault(scenario => string.Equals(Digits(scenario.Phone), Digits(phone), StringComparison.Ordinal));

    private static string Digits(string phone) => string.Concat(phone.Where(char.IsAsciiDigit));
}
