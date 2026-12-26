using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Extensions;

public static class DialogAnalysisResultExtensions
{
    extension(DialogAnalysisResult statistics)
    {
        public bool IsBotDialog => statistics.DialogKind == DialogKind.Private && statistics.Users.Any(user => user.IsBot);

        /// <summary>A group shows its calls only if it has one, or an invite to one whose own line is not in the history.</summary>
        public bool HasCallViews => statistics.CanHoldCalls
            && (statistics.DialogKind != DialogKind.Group || statistics.HasAnyCalls || statistics.GroupCallInvites.InvitesCount > 0);

        /// <summary>A search finds the calls themselves, and an invite is none.</summary>
        public bool HasCallsToSearch => statistics.CanHoldCalls
            && (statistics.DialogKind != DialogKind.Group || statistics.HasAnyCalls);

        /// <summary>The types of calls the messages hold: the search offers no other.</summary>
        public IReadOnlyList<CallType> CallTypes
        {
            get
            {
                var calls = statistics.WholeDialogStatistics.CallStatistics;
                (CallType Type, int Count)[] counts =
                [
                    (CallType.AudioCall, calls.AudioCallsCount),
                    (CallType.VideoCall, calls.VideoCallsCount),
                    (CallType.GroupCall, calls.GroupCallsCount),
                ];
                return [.. counts.Where(entry => entry.Count > 0).Select(entry => entry.Type)];
            }
        }

        // A bot can't be called.
        private bool CanHoldCalls => statistics.Tells(SourceData.Calls) && !statistics.IsBotDialog;

        private bool HasAnyCalls =>
            statistics.WholeDialogStatistics.CallStatistics is { TotalCallsCount: > 0 } or { GroupCallsCount: > 0 };
    }
}
