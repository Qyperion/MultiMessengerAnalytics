using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;

public sealed class VoiceMessageAnalysis
{
    public int VoiceMessagesCount { get; private set; }
    public int VideoMessagesCount { get; private set; }
    public int TotalVoiceAndVideoMessagesCount { get; private set; }

    public ByteSize VoiceMessagesTotalSize { get; private set; }
    public ByteSize VideoMessagesTotalSize { get; private set; }

    public double VoiceAndVideoPercentage { get; private set; }

    /// <summary>Null without a voice message, as is the video one without a video message.</summary>
    public ByteSize? AverageVoiceMessageSize { get; private set; }
    public ByteSize? AverageVideoMessageSize { get; private set; }

    /// <summary>Known durations only; see <see cref="DurationCoveragePercentage"/>.</summary>
    public TimeSpan VoiceMessagesTotalDuration { get; private set; }
    public TimeSpan VideoMessagesTotalDuration { get; private set; }
    public TimeSpan TotalDuration { get; private set; }

    public TimeSpan AverageVoiceMessageDuration { get; private set; }
    public TimeSpan AverageVideoMessageDuration { get; private set; }

    /// <summary>0–100; below 100 the durations undercount real talk time (a source may carry none). Null without a voice
    /// or video message.</summary>
    public double? DurationCoveragePercentage { get; private set; }

    public VoiceMessageAnalysis(MessagesCache cache)
    {
        CalculateStats(cache.AllMessages);
    }

    private void CalculateStats(IReadOnlyCollection<Message> messages)
    {
        var voiceMessages = new List<Message>();
        var videoMessages = new List<Message>();
        foreach (var message in messages)
        {
            if (message.Media.Type == MediaType.VoiceMsg)
                voiceMessages.Add(message);
            else if (message.Media.Type == MediaType.VideoMsg)
                videoMessages.Add(message);
        }

        VoiceMessagesCount = voiceMessages.Count;
        VideoMessagesCount = videoMessages.Count;
        TotalVoiceAndVideoMessagesCount = VoiceMessagesCount + VideoMessagesCount;

        VoiceMessagesTotalSize = voiceMessages.Sum(m => m.Media.Size.Bytes);
        VideoMessagesTotalSize = videoMessages.Sum(m => m.Media.Size.Bytes);

        VoiceAndVideoPercentage = PercentageShares.Of(TotalVoiceAndVideoMessagesCount, messages.Count);

        AverageVoiceMessageSize = VoiceMessagesCount > 0
            ? VoiceMessagesTotalSize / VoiceMessagesCount
            : null;

        AverageVideoMessageSize = VideoMessagesCount > 0
            ? VideoMessagesTotalSize / VideoMessagesCount
            : null;

        CalculateDurations(voiceMessages, videoMessages);
    }

    private void CalculateDurations(List<Message> voiceMessages, List<Message> videoMessages)
    {
        var timedVoiceDurations = voiceMessages
            .Select(m => m.Media.DurationSeconds)
            .Where(seconds => seconds > 0)
            .ToList();

        var timedVideoDurations = videoMessages
            .Select(m => m.Media.DurationSeconds)
            .Where(seconds => seconds > 0)
            .ToList();

        VoiceMessagesTotalDuration = TimeSpan.FromSeconds(timedVoiceDurations.Sum());
        VideoMessagesTotalDuration = TimeSpan.FromSeconds(timedVideoDurations.Sum());
        TotalDuration = VoiceMessagesTotalDuration + VideoMessagesTotalDuration;

        AverageVoiceMessageDuration = timedVoiceDurations.Count > 0
            ? VoiceMessagesTotalDuration / timedVoiceDurations.Count
            : TimeSpan.Zero;

        AverageVideoMessageDuration = timedVideoDurations.Count > 0
            ? VideoMessagesTotalDuration / timedVideoDurations.Count
            : TimeSpan.Zero;

        DurationCoveragePercentage = TotalVoiceAndVideoMessagesCount > 0
            ? PercentageShares.Of(timedVoiceDurations.Count + timedVideoDurations.Count, TotalVoiceAndVideoMessagesCount)
            : null;
    }
}
