namespace MultiMessengerAnalytics.Domain.Models;

public enum CallType
{
    None,
    AudioCall,
    VideoCall,

    /// <summary>A group call, audio or video, with the duration where the source keeps one; after a
    /// <see cref="GroupCallStart"/>, the end of that call.</summary>
    GroupCall,

    /// <summary>A group call whose end comes as a later message of its own (Telegram): the call is its starter's and
    /// lasts until that end.</summary>
    GroupCallStart,
}
