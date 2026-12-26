using MultiMessengerAnalytics.TestData.Generation;
using MultiMessengerAnalytics.TestData.Scenario;

namespace MultiMessengerAnalytics.ConversationProvider.Synthetic;

/// <summary>How an account of the made-up messenger behaves: the phone number a sign-in gives picks it.</summary>
/// <param name="Name">Also the account owner's last name, so two accounts read apart on the sign-in page.</param>
public sealed record SyntheticScenario(string Name, string Phone, SyntheticFault Fault)
{
    public bool AsksForPassword { get; init; }

    /// <summary>The account's own id: a second sign-in with the same number is the same account.</summary>
    public required long AccountId { get; init; }

    /// <summary>What the account holds in place of <see cref="SyntheticWorld.Base"/>, which then gives no chat of the
    /// messenger itself.</summary>
    public World? World { get; init; }

    /// <summary>The world's owner under the account's id, name and number.</summary>
    public Person Owner => (World?.Owner ?? WorldGenerator.Owner) with { Id = AccountId, LastName = Name, Phone = Phone };
}

public enum SyntheticFault
{
    None,

    /// <summary>Every page of history comes after <see cref="SyntheticScenarios.SlowPageDelay"/>, and every read of the
    /// conversation list after <see cref="SyntheticScenarios.SlowListDelay"/>.</summary>
    SlowPages,

    /// <summary>The <see cref="SyntheticScenarios.FaultedPage"/>-th page of history the session reads asks once to wait
    /// <see cref="SyntheticScenarios.ThrottleWait"/>.</summary>
    ThrottledPage,

    /// <summary>The <see cref="SyntheticScenarios.FaultedPage"/>-th page of history the session reads breaks off
    /// <see cref="SyntheticScenarios.BreaksOfAPage"/> times before it answers.</summary>
    BrokenPage,

    /// <summary>The first read of <see cref="SyntheticScenarios.FailingChatPartner"/>'s history fails with an error no
    /// retry helps; the reads after it answer.</summary>
    ChatFailsFirst,

    /// <summary>Every read of <see cref="SyntheticScenarios.FailingChatPartner"/>'s history fails so.</summary>
    ChatFailsAlways,

    /// <summary>The first read of the conversation list asks to wait <see cref="SyntheticScenarios.ListWait"/>, longer
    /// than loading waits; the reads after it answer.</summary>
    ListFailsFirst,

    /// <summary>Photos, reactors and post counters fail every time.</summary>
    OptionalCallsFail,

    /// <summary>Every read of the conversation list after the first moves the world a step on
    /// (<see cref="SyntheticWorld.Grown"/>).</summary>
    GrowsOnRefresh,

    /// <summary>Every read of the conversation list fails with an error no provider puts into words.</summary>
    UnexpectedListFailure,
}
