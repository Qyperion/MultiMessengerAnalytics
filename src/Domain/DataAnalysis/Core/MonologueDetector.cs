using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

/// <summary>The single implementation of the "monologue" rule.</summary>
internal static class MonologueDetector
{
    public static IReadOnlyList<MessageRun> DetectRuns(IReadOnlyList<Message> orderedMessages)
    {
        var runs = new List<MessageRun>();

        int runStart = -1;
        int runEnd = -1;
        int runLength = 0;
        string? runUserId = null;

        for (int i = 0; i < orderedMessages.Count; i++)
        {
            if (!orderedMessages[i].IsAuthored)
                continue;

            var userId = orderedMessages[i].FromId;

            if (string.Equals(userId, runUserId, StringComparison.Ordinal))
            {
                runLength++;
                runEnd = i;
            }
            else
            {
                // runLength > 0 means a run is open, so runUserId is set.
                if (runLength > 0)
                    runs.Add(new MessageRun(runStart, runEnd, runLength, runUserId!));

                runUserId = userId;
                runStart = i;
                runEnd = i;
                runLength = 1;
            }
        }

        if (runLength > 0)
            runs.Add(new MessageRun(runStart, runEnd, runLength, runUserId!));

        return runs;
    }

    public static bool[] BuildInMonologueFlags(
        IReadOnlyList<Message> orderedMessages, IReadOnlyList<MessageRun> runs, int minLength)
    {
        var flags = new bool[orderedMessages.Count];

        foreach (var run in runs)
        {
            if (run.Length < minLength)
                continue;

            for (int k = run.StartIndex; k <= run.EndIndex; k++)
            {
                if (string.Equals(orderedMessages[k].FromId, run.UserId, StringComparison.Ordinal))
                    flags[k] = true;
            }
        }

        return flags;
    }
}
