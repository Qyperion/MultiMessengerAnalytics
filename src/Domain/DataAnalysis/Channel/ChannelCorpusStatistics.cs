using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Channel;

/// <summary>The dialog modules a channel's pages read, over all its posts. A person's <see cref="UserMessagesStatistics"/>
/// also holds languages, writing style, replies and calls, which take most of its time and are shown nowhere for a
/// channel.</summary>
/// <param name="WordsStatistics">Without the channel's signature.</param>
/// <param name="MediaStatistics">Without the signature's links.</param>
public sealed record ChannelCorpusStatistics(
    CountStatistics CountStatistics,
    WordsStatistics WordsStatistics,
    MediaStatistics MediaStatistics,
    DateStatistics DateStatistics);
