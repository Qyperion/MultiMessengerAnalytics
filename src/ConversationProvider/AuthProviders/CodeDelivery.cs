namespace MultiMessengerAnalytics.ConversationProvider.AuthProviders;

/// <param name="Channel">Null for a way of sending the provider has not described.</param>
public sealed record CodeDelivery(CodeChannel? Channel, int? CodeLength)
{
    /// <summary>The code is a word or a phrase rather than digits; it has no <see cref="CodeLength"/>.</summary>
    public bool CodeIsText { get; init; }

    /// <summary>Null when the provider offers no other way.</summary>
    public CodeChannel? ResendChannel { get; init; }

    /// <summary>Asking for the code again before this moment only repeats the wait.</summary>
    public DateTime ResendAvailableAtUtc { get; init; }
}
