using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Application.Models.Global;

/// <param name="RatioValue">The number <paramref name="Ratio"/> prints; null where that is a dash.</param>
/// <param name="ProfileLabel">The row's name in the profile chart where <paramref name="Title"/> does not fit it.</param>
/// <param name="ProfileNote">Said after that name in brackets.</param>
public sealed record MeVsPartnersRow(
    string Key, string Title, string Me, string Others, string Ratio, string Across, string? Hint = null,
    double? RatioValue = null, string? ProfileLabel = null, string? ProfileNote = null);

/// <summary>Both sides pool every chat of the scope and divide afterwards; medians do not merge, so the response and
/// restart rows read the typical chat. Nothing is loaded or stored.</summary>
public sealed class GlobalMeVsPartnersView
{
    private const string NotComparable = Placeholder.Missing;

    private const double Percent = 100;
    private const double PerMessage = 1;
    private const double PerHundred = 100;
    private const double PerThousand = 1_000;
    private const int LanguagesShown = 2;

    private sealed record Verbs(string Higher, string Lower);

    private static readonly Verbs Longer = new("Longer", "Shorter");
    private static readonly Verbs More = new("More", "Fewer");
    private static readonly Verbs Slower = new("Slower", "Faster");

    private readonly GlobalAnalysisResult _result;
    private readonly bool _isGroup;
    private readonly bool _countsCalls;
    private readonly IReadOnlyList<ChatComparisonRow> _ranked;
    private readonly List<MeVsPartnersRow> _rows = [];

    /// <param name="configuration">Today's settings, whose thresholds the row titles name; the summaries of an older run may
    /// have been built with others, which the page's banner says.</param>
    public GlobalMeVsPartnersView(GlobalAnalysisResult result, DialogKind scope, StatisticsConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(configuration);

        _result = result;
        _isGroup = scope == DialogKind.Group;
        _countsCalls = ChatSummary.CountsCalls(scope) && result.Tells(SourceData.Calls);
        _ranked = AverageMember.ComparedChats(result);

        Title = _isGroup ? "Me vs other members" : "Me vs my partners";
        OthersTitle = GlobalScopeNames.Others(scope);
        AcrossTitle = _isGroup ? "Across my groups" : "Across my chats";
        Caption = BuildCaption(result.Options.MinMessagesPerChat);
        Rows = Build(configuration);
    }

    public string Title { get; }
    public string OthersTitle { get; }
    public string AcrossTitle { get; }

    public string Caption { get; }

    public string RatioHint => ParticipantRatio.Hint(GlobalScopeNames.Me, OthersTitle);

    public string AcrossHint =>
        $"The typical {ChatWord} weighs every {ChatWord} the same; the {GlobalScopeNames.Me} and {OthersTitle} columns add " +
        $"up all the messages, except in rows marked “{TypicalChat}”, so a few big {ChatsWord} can pull them away from it.";

    public IReadOnlyList<MeVsPartnersRow> Rows { get; }

    /// <summary>The rows that have a "×", in the table's order, as bars toward the side that does more. The bar's
    /// tooltip repeats the table's text, so the card's "×" rule holds in the chart too.</summary>
    public AsymmetryProfile Profile => new(
        GlobalScopeNames.Me,
        OthersTitle,
        [
            .. Rows
                .Where(row => row.RatioValue is not null)
                .Select(row => new AsymmetryRow(
                    row.ProfileLabel ?? row.Title, row.ProfileNote, row.Me, row.Others, row.RatioValue ?? 1, row.Ratio)),
        ]);

    private string ChatWord => _isGroup ? "group" : "chat";
    private string ChatsWord => _isGroup ? "groups" : "chats";
    private string TypicalChat => $"typical {ChatWord}";

    private string BuildCaption(int floor)
    {
        string rates = _isGroup
            ? "Rates are per message, so one side compares fairly with a whole group; in Messages and Initiatives “×” weighs me against the average other member."
            : "Rates are per message, so one side compares fairly with a hundred partners.";
        string underFloor = floor > 0 ? $" under {NumberFormat.Quantity(floor, "message")} or" : "";
        return $"{rates} {AcrossTitle} — the {ChatsWord} that differ in the same direction, and the typical (median) {ChatWord}; " +
            $"{ChatsWord}{underFloor} where a side wrote nothing are left out.";
    }

    private List<MeVsPartnersRow> Build(StatisticsConfiguration configuration)
    {
        AddMessages();
        Rate("avgLength", "Average message length", side => side.CharsCount, Text, PerMessage, Chars, Longer);
        Rate("wordsPerMessage", "Average words per message", side => side.WordsCount, Text, PerMessage, NumberFormat.Average, More);
        Rate("long", $"Long messages ({ThresholdFormat.LongFrom(configuration)})",
            side => side.LongMessagesCount, Text, Percent, NumberFormat.PercentValue, More);
        Rate("micro", $"Micro messages ({ThresholdFormat.MicroUnder(configuration)})",
            side => side.MicroMessagesCount, Text, Percent, NumberFormat.PercentValue, More);
        Rate("media", $"Media per {NumberFormat.Integer(PerHundred)} messages",
            side => side.TotalMediaCount, Messages, PerHundred, NumberFormat.Average, More);
        if (_result.MediaTypes.Contains(MediaType.VoiceMsg))
            Rate("voice", $"Voice messages per {NumberFormat.Integer(PerThousand)} messages",
                side => side.VoiceMessagesCount, Messages, PerThousand, NumberFormat.Average, More);
        if (_result.MediaTypes.Contains(MediaType.VideoMsg))
            Rate("videoNotes", $"Video messages (circles) per {NumberFormat.Integer(PerThousand)} messages",
                side => side.VideoMessagesCount, Messages, PerThousand, NumberFormat.Average, More);

        if (_countsCalls)
            AddCalls();

        if (_result.Tells(SourceData.Forwards))
            Rate("forwarded", "Forwarded", side => side.ForwardedMessagesCount, Messages, Percent, NumberFormat.PercentValue, More);

        AddResponse();
        AddRestarts(configuration.InitiativeGapThreshold);
        if (_result.Tells(SourceData.Edits))
            Rate("edited", "Edited", side => side.EditedMessagesCount, Messages, Percent, NumberFormat.PercentValue, More);

        Rate("questions", "Questions", side => side.QuestionsCount, Text, Percent, NumberFormat.PercentValue, More);
        Rate("emoji", $"Emoji per {NumberFormat.Integer(PerHundred)} text messages",
            side => side.EmojiCounts.Values.Sum(), Text, PerHundred, NumberFormat.Average, More);
        if (_result.Tells(SourceData.Reactions))
            Rate("reactions", $"Reactions received per {NumberFormat.Integer(PerHundred)} messages",
                side => side.ReactionsReceivedCount, Messages, PerHundred, NumberFormat.Average, More);
        AddPeakHour();
        AddLanguageMix();
        return _rows;
    }

    private static int Text(ChatSummaryTotals side) => side.TextMessagesCount;

    private static int Messages(ChatSummaryTotals side) => side.MessagesCount;

    private static string Chars(double value) => $"{NumberFormat.Average(value)} chars";

    private void Rate(
        string key, string title, Func<ChatSummaryTotals, double> count, Func<ChatSummaryTotals, int> per, double scale,
        Func<double, string> format, Verbs verbs)
    {
        double? RateOf(ChatSummaryTotals side) => per(side) > 0 ? count(side) / per(side) * scale : null;

        var me = RateOf(_result.Me);
        var others = RateOf(_result.Partners);

        var chats = new List<(double Me, double Others)>();
        foreach (var row in _ranked)
            if (RateOf(row.Summary.Owner) is { } mine && RateOf(row.Summary.Others) is { } theirs)
                chats.Add((mine, theirs));

        var ratio = Ratio(me, others);
        _rows.Add(new MeVsPartnersRow(
            key, title, Format(me, format), Format(others, format), ratio.Text,
            InPooledDirection(chats, me, others, verbs, ChatsWord, format), RatioValue: ratio.Value));
    }

    private void AddMessages()
    {
        int me = _result.Me.MessagesCount;
        int others = _result.Partners.MessagesCount;

        var chats = WithOtherMembers(_ranked);
        var shares = chats.Select(row => new MemberShare(Members(row), MyMessagesShare(row))).ToList();

        Times ratio;
        string across;
        if (_isGroup)
        {
            var (mine, otherMember) = AverageMember.Sums(chats, side => side.MessagesCount);
            ratio = Ratio(mine, otherMember);
            across = AgainstAverageMember(shares, above: mine >= otherMember);
        }
        else
        {
            ratio = Ratio(me, others);
            bool isMore = me >= others;
            across = shares.Count > 0
                ? $"{(isMore ? "More" : "Fewer")} in {NumberFormat.Integer(CountOnSideOfEvenShare(shares, isMore))} of {NumberFormat.Integer(shares.Count)} chats · typical share {NumberFormat.PercentValue(shares.Median(share => share.Mine))}"
                : NotComparable;
        }

        _rows.Add(new MeVsPartnersRow(
            "messages", "Messages", CountAndShare(me, me + others), CountAndShare(others, me + others), ratio.Text, across,
            RatioValue: ratio.Value));
    }

    private static double MyMessagesShare(ChatComparisonRow row) =>
        Percent * row.Summary.Owner.MessagesCount / (row.Summary.Owner.MessagesCount + row.Summary.Others.MessagesCount);

    private void AddCalls()
    {
        int me = _result.Me.CallsCount;
        int others = _result.Partners.CallsCount;
        var chats = _ranked
            .Where(row => row.Summary.Owner.CallsCount + row.Summary.Others.CallsCount > 0)
            .Select(row => ((double)row.Summary.Owner.CallsCount, (double)row.Summary.Others.CallsCount))
            .ToList();

        var ratio = Ratio(me, others);
        _rows.Add(new MeVsPartnersRow(
            "calls", "Calls started", CountAndShare(me, me + others), CountAndShare(others, me + others), ratio.Text,
            InPooledDirection(chats, me, others, More, "chats with calls", typicalFormat: null),
            "A side's calls are the ones it started.", ratio.Value));
    }

    private void AddResponse()
    {
        var chats = new List<(double Me, double Others)>();
        foreach (var row in _ranked)
            if (row.Summary.OwnerTurnGapMedian is { } mine && row.Summary.OthersTurnGapMedian is { } theirs)
                chats.Add((mine.TotalSeconds, theirs.TotalSeconds));

        double? me = chats.Count > 0 ? chats.Median(chat => chat.Me) : null;
        double? others = chats.Count > 0 ? chats.Median(chat => chat.Others) : null;

        string FormatGap(double? seconds) =>
            (seconds is { } known ? TimeSpan.FromSeconds(known) : (TimeSpan?)null).FormatTurnGap(_result.Tells(SourceData.Seconds));
        string mineText = FormatGap(me);
        string othersText = FormatGap(others);
        var ratio = ParticipantRatio.IsBelowItsUnit(mineText) || ParticipantRatio.IsBelowItsUnit(othersText)
            ? Times.None
            : Ratio(me, others);
        _rows.Add(new MeVsPartnersRow(
            "response", $"Median response ({TypicalChat})", mineText, othersText, ratio.Text,
            InPooledDirection(chats, me, others, Slower, ChatsWord, typicalFormat: null),
            $"How long each side takes to answer the other — Response (me / them) on the Chats tab. Medians do not add up across {ChatsWord}, so both sides read the {TypicalChat}.",
            ratio.Value, "Median response", $"{TypicalChat}, {AsymmetryMetrics.SlowerNote}"));
    }

    private void AddRestarts(TimeSpan initiativeGap)
    {
        var shares = new List<MemberShare>();
        foreach (var row in WithOtherMembers(_ranked))
            if (row.Summary.OwnerInitiativeSharePercentage is { } mine)
                shares.Add(new MemberShare(Members(row), mine));

        double? me = shares.Count > 0 ? shares.Median(share => share.Mine) : null;
        double? perOtherMember = shares.Count > 0
            ? shares.Median(share => (Percent - share.Mine) / (share.Members - 1))
            : null;

        var ratio = Ratio(me, perOtherMember);
        string others = Format(perOtherMember, NumberFormat.PercentValue);
        string across;
        if (_isGroup)
        {
            others = perOtherMember is null ? others : $"{others} per member";
            across = AgainstAverageMember(shares, above: me >= perOtherMember);
        }
        else
        {
            bool isMore = me >= perOtherMember;
            across = shares.Count > 0
                ? $"{(isMore ? "More often" : "Less often")} in {NumberFormat.Integer(CountOnSideOfEvenShare(shares, isMore))} of {NumberFormat.Integer(shares.Count)} chats"
                : NotComparable;
        }

        _rows.Add(new MeVsPartnersRow(
            "restarts", $"Initiatives after {NumberFormat.Integer(initiativeGap.TotalHours)} h silence ({TypicalChat})",
            Format(me, NumberFormat.PercentValue), others, ratio.Text, across,
            $"Who writes first after the silence — My initiative on the Chats tab, read for the {TypicalChat}.", ratio.Value));
    }

    private void AddPeakHour()
    {
        var me = PeakHour(_result.Me);
        var others = PeakHour(_result.Partners);

        int same = _ranked.Count(row => PeakHour(row.Summary.Owner) == PeakHour(row.Summary.Others));
        string across = _ranked.Count > 0
            ? $"Same peak hour in {NumberFormat.Integer(same)} of {NumberFormat.Integer(_ranked.Count)} {ChatsWord}"
            : NotComparable;

        _rows.Add(new MeVsPartnersRow(
            "peakHour", "Peak hour",
            me is { } myHour ? HourRange.Of(myHour) : NotComparable,
            others is { } theirHour ? HourRange.Of(theirHour) : NotComparable,
            NotComparable, across));
    }

    private static int? PeakHour(ChatSummaryTotals side)
    {
        int hour = BusiestBin.Of(side.HourCounts);
        return side.HourCounts[hour] > 0 ? hour : null;
    }

    private void AddLanguageMix() =>
        _rows.Add(new MeVsPartnersRow(
            "languages", "Language mix",
            LanguageMix(summary => summary.Owner), LanguageMix(summary => summary.Others), NotComparable, NotComparable));

    private string LanguageMix(Func<ChatSummary, ChatSummarySide> sideOf)
    {
        var shown = GlobalLanguages.Listed(_result.ChatRows.Select(row => sideOf(row.Summary)))
            .Take(LanguagesShown)
            .Select(language => $"{language.Language} {NumberFormat.PercentValue(language.Share)}")
            .ToList();
        return shown.Count > 0 ? string.Join(" · ", shown) : NotComparable;
    }

    private static string InPooledDirection(
        IReadOnlyList<(double Me, double Others)> chats, double? me, double? others, Verbs verbs, string chatsWord,
        Func<double, string>? typicalFormat)
    {
        if (chats.Count == 0 || me is not { } mine || others is not { } theirs)
            return NotComparable;

        bool isHigher = mine >= theirs;
        int differing = chats.Count(chat => isHigher ? chat.Me > chat.Others : chat.Me < chat.Others);
        var across = $"{(isHigher ? verbs.Higher : verbs.Lower)} in {NumberFormat.Integer(differing)} of {NumberFormat.Integer(chats.Count)} {chatsWord}";
        if (typicalFormat is null)
            return across;

        double typicalMe = chats.Median(chat => chat.Me);
        double typicalOthers = chats.Median(chat => chat.Others);
        return typicalMe == 0 && typicalOthers == 0
            ? across
            : $"{across} · typical {typicalFormat(typicalMe)} vs {typicalFormat(typicalOthers)}";
    }

    /// <param name="Mine">The owner's share, 0..100.</param>
    private sealed record MemberShare(int Members, double Mine);

    // The side counted is the one the row's own two values stand on, so "0.70×" never sits beside "More in…"; a value of
    // zero has no "×" but still a side.
    private static int CountOnSideOfEvenShare(IEnumerable<MemberShare> shares, bool above) =>
        shares.Count(share => above ? share.Mine > Percent / share.Members : share.Mine < Percent / share.Members);

    private static string AgainstAverageMember(IReadOnlyList<MemberShare> shares, bool above)
    {
        if (shares.Count == 0)
            return NotComparable;

        return $"{(above ? "Above" : "Below")} the per-member average in " +
            $"{NumberFormat.Integer(CountOnSideOfEvenShare(shares, above))} of {NumberFormat.Integer(shares.Count)} groups";
    }

    private static List<ChatComparisonRow> WithOtherMembers(IEnumerable<ChatComparisonRow> rows) =>
        [.. rows.Where(row => Members(row) > 1)];

    private static int Members(ChatComparisonRow row) => AverageMember.MembersOf(row);

    private static string CountAndShare(int count, int total) =>
        total > 0
            ? $"{NumberFormat.Integer(count)} · {NumberFormat.PercentValue(Percent * count / total)}"
            : NumberFormat.Integer(count);

    private static string Format(double? value, Func<double, string> format) =>
        value is { } number ? format(number) : NotComparable;

    /// <summary>A deliberate third "×" rule: "—" for a zero or missing side as in Compare chats, but always two
    /// decimals. A response time under its unit has no "×" either.</summary>
    private static Times Ratio(double? me, double? others) =>
        me is { } numerator && others is { } denominator && numerator != 0 && denominator != 0
            ? new(NumberFormat.Times(numerator, denominator), numerator / denominator)
            : Times.None;

    private readonly record struct Times(string Text, double? Value)
    {
        public static readonly Times None = new(NotComparable, null);
    }
}
