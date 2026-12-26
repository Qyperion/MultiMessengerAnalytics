using MultiMessengerAnalytics.Domain.DataAnalysis.Global.Signals;

namespace MultiMessengerAnalytics.Application.Models.Global;

public sealed record SignalSentence(ChatSignal Signal, IReadOnlyList<SentenceFragment> Fragments) : Sentence(Fragments);
