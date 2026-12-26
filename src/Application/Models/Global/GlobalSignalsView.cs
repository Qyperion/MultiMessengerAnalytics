using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global.Signals;

namespace MultiMessengerAnalytics.Application.Models.Global;

public sealed record SignalSection(ChatSignalKind Kind, IReadOnlyList<SignalSentence> Sentences);

public sealed class GlobalSignalsView
{
    private readonly IReadOnlySet<string> _nonHumanChatKeys;
    private readonly IReadOnlySet<string> _newMessagesChatKeys;

    /// <param name="chatListDay">On the day boundary; null while the list loads.</param>
    /// <param name="chatListCanChange">False when the provider's list is fixed, as an import is: the summaries were taken
    /// from it, so it never misses their messages.</param>
    public GlobalSignalsView(
        GlobalAnalysisResult result,
        DateTime? chatListDay,
        IReadOnlySet<string>? nonHumanChatKeys = null,
        IReadOnlySet<string>? newMessagesChatKeys = null,
        bool chatListCanChange = true)
    {
        ArgumentNullException.ThrowIfNull(result);

        _nonHumanChatKeys = nonHumanChatKeys ?? new HashSet<string>();
        _newMessagesChatKeys = newMessagesChatKeys ?? new HashSet<string>();

        AsOf = ChatSignals.AnchorDay(result);
        ChatListDay = chatListDay;
        IsChatListBehind = chatListCanChange && AsOf is { } anchor && (chatListDay is not { } listDay || listDay < anchor);

        var detected = ChatSignals.Detect(result, IsNonHuman, HasNewMessages)
            .Where(signal => !IsChatListBehind || !ReadsSilence(signal.Kind));
        var chatNames = new GlobalChatNames(result);
        Signals = [.. detected
            .Select(signal => SignalWriter.Write(signal, chatNames))
            .OrderBy(sentence => sentence.Signal.Kind)
            .ThenByDescending(sentence => sentence.Signal.Strength)];
        Sections = [.. Signals
            .GroupBy(sentence => sentence.Signal.Kind)
            .Select(group => new SignalSection(group.Key, [.. group]))];
    }

    /// <summary>The scope's last active day, which every signal is judged against.</summary>
    public DateTime? AsOf { get; }

    public IReadOnlyList<SignalSentence> Signals { get; }

    public bool HasSignals => Signals.Count > 0;

    public IReadOnlyList<SignalSection> Sections { get; }

    public DateTime? ChatListDay { get; }

    /// <summary>While set, quiet and cooling are left out: they would read missing messages as silence.</summary>
    public bool IsChatListBehind { get; }

    public string? ChatListNote => IsChatListBehind ? SignalWriter.ChatListNote(ChatListDay) : null;

    private static bool ReadsSilence(ChatSignalKind kind) => kind is ChatSignalKind.Quiet or ChatSignalKind.Cooling;

    private bool HasNewMessages(ChatSummary summary) => _newMessagesChatKeys.Contains(GlobalPresentationContext.ChatKey(summary));

    private bool IsNonHuman(ChatSummary summary) => _nonHumanChatKeys.Contains(GlobalPresentationContext.ChatKey(summary));
}
