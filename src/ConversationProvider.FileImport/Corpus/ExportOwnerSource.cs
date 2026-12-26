namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;

/// <summary>How a corpus came by its owner: a later file may name an owner nothing has told yet, never one the user
/// said none of the authors is.</summary>
internal enum ExportOwnerSource
{
    // A stored value, like a protobuf member number: a value is never changed or taken again.

    /// <summary>A file told the owner, the user picked themself among authors a file calls by their profiles' names, or
    /// nothing has told the owner yet.</summary>
    Files = 0,

    /// <summary>The user picked themself among the authors of a file's groups that does not call them by their profiles'
    /// names: the name is the author's in that file, not necessarily the account's.</summary>
    Picked = 1,

    /// <summary>The user said none of the authors is theirs.</summary>
    Nobody = 2,
}
