using ProtoBuf;

namespace MultiMessengerAnalytics.ConversationProvider.Models.Utility;

/// <summary>Votes are a snapshot as of the fetch.</summary>
[ProtoContract(SkipConstructor = true)]
public class DtoPoll
{
    [ProtoMember(1)] public string? Question { get; set; }
    [ProtoMember(2)] public bool IsClosed { get; set; }
    [ProtoMember(3)] public bool IsQuiz { get; set; }
    [ProtoMember(4)] public bool IsMultipleChoice { get; set; }

    /// <summary>Null when the source gave no results.</summary>
    [ProtoMember(5)] public int? TotalVoters { get; set; }

    [ProtoMember(6)] public List<DtoPollOption>? Options { get; set; } = [];
}

[ProtoContract(SkipConstructor = true)]
public class DtoPollOption
{
    [ProtoMember(1)] public string? Text { get; set; }

    /// <summary>Null when the source gave no results, or keeps this from the account.</summary>
    [ProtoMember(2)] public int? Voters { get; set; }

    /// <summary>The account owner voted for it.</summary>
    [ProtoMember(3)] public bool IsChosen { get; set; }
}
