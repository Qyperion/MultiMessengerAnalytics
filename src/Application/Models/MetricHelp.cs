using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends.Eras;

using static MultiMessengerAnalytics.Domain.DataAnalysis.StatisticsConstants;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>Every <see cref="MetricKey"/> has exactly one entry, in glossary order.</summary>
public static class MetricHelp
{
    public static IReadOnlyList<MetricHelpEntry> Entries { get; } =
    [
        new(MetricKey.DayStart, GlossarySection.Chats, "Day",
            "The day a message counts toward wherever days are counted.",
            context =>
            {
                var start = DayStart(context);
                var day = context.Configuration.DayBoundary == DayBoundary.Midnight
                    ? "A day is a calendar day, midnight to midnight."
                    : $"A day starts at {start}, not at midnight: a message sent before {start} counts toward the day before.";
                return day + " Streaks, silences, active days, the biggest day and the calendar count days this way; " +
                    "hours, weekdays and months stay on the clock.";
            },
            "Time → Date statistics · Highlights · Year Wrapped · Global statistics",
            new(DayStart, AppRoutes.DayStartSetting)),

        new(MetricKey.Session, GlossarySection.Chats, "Session",
            "One conversation, from its first message until a long pause.",
            context => $"A new session starts after a pause of at least {SessionPause(context)}: the message after such " +
                "a pause starts a conversation rather than answering one.",
            "Conversations → Sessions · Text → Questions · Key takeaways",
            new(SessionPause, AppRoutes.StatisticsSettings)),

        new(MetricKey.KillerReviver, GlossarySection.Chats, "Killer / reviver",
            "Who ends conversations and who brings them back.",
            context => $"Killer — who sent the last message before a pause of at least {SessionPause(context)}; " +
                "reviver — who wrote first after it. Net = revivals − kills.",
            "Conversations → Killers & revivers",
            new(SessionPause, AppRoutes.StatisticsSettings)),

        new(MetricKey.Initiative, GlossarySection.Chats, "Initiative",
            "Who writes first after a long silence.",
            context => "Share of “initiatives” — the chat's first message plus the first message after each silence " +
                $"of at least {InitiativeGap(context)}.",
            "Conversations → Initiative · Trends → Relationship",
            new(InitiativeGap, AppRoutes.StatisticsSettings)),

        new(MetricKey.BalanceScore, GlossarySection.Chats, "Balance score",
            "How evenly the two sides share the messages.",
            _ => "100% — both sides send an equal share of messages, 0% — one side sends everything.",
            "Conversations → Balance · Trends → Relationship · Global → Chats · Global → Relationships → Leagues"),

        new(MetricKey.EvenYear, GlossarySection.Chats, "Most / least even year",
            "The years whose messages were spread most and least evenly.",
            _ => "The calendar years with the highest and the lowest balance score among the years with at least " +
                $"{NumberFormat.Integer(Reciprocity.MinMessagesPerComparedYear)} messages.",
            "Conversations → Balance"),

        new(MetricKey.Synchrony, GlossarySection.Chats, "Synchrony",
            "How much both people are active at the same hours of the day.",
            _ => "Each person's messages are spread over the 24 hours of the day as shares that add up to 100%; the " +
                "score adds up, hour by hour, the smaller of the two shares.",
            "Conversations → Synchrony · Year Wrapped"),

        new(MetricKey.VocabularyRichness, GlossarySection.Chats, "Vocabulary richness",
            "How varied someone's words are, however much they wrote.",
            _ => $"The share of distinct words in every run of {NumberFormat.Integer(Vocabulary.RichnessWindowWords)} words " +
                "in a row, averaged over all their messages (range 0–1). Higher means a more varied vocabulary with less " +
                "repetition. Unlike unique ÷ total words it does not fall as the text grows, so someone who writes a lot " +
                $"and someone who writes little compare fairly; fewer than {NumberFormat.Integer(Vocabulary.RichnessWindowWords)} " +
                "words have no value.",
            "Overview · Text → Style fingerprint · Global → Chats · Global → Relationships → Style & language")
        {
            Hint = _ => $"The average share of distinct words in every run of {NumberFormat.Integer(Vocabulary.RichnessWindowWords)} " +
                "words in a row (0–1), so someone who writes a lot and someone who writes little compare fairly; fewer than " +
                $"{NumberFormat.Integer(Vocabulary.RichnessWindowWords)} words have no value.",
        },

        new(MetricKey.VocabularyRichnessOverTime, GlossarySection.Chats, "Vocabulary richness over time",
            "How varied the words of a period are, whatever its size.",
            _ => $"The share of distinct words in every run of {NumberFormat.Integer(Vocabulary.RichnessWindowWords)} words " +
                "in a row, averaged over the period (range 0–1). Unlike unique ÷ total words it does not fall as the text " +
                "grows, so a quiet month and a busy one compare fairly; a period with fewer than " +
                $"{NumberFormat.Integer(Vocabulary.RichnessWindowWords)} words has no value.",
            "Trends → Style & content")
        {
            Hint = _ => $"The average share of distinct words in every run of {NumberFormat.Integer(Vocabulary.RichnessWindowWords)} " +
                "words in a row (0–1), so a quiet month and a busy one compare fairly; a period with fewer than " +
                $"{NumberFormat.Integer(Vocabulary.RichnessWindowWords)} words has no value.",
        },

        new(MetricKey.DistinctWords, GlossarySection.Chats, "Distinct words",
            "How many different words were used.",
            _ => "Number of distinct words used (word types). Higher = a broader, less repetitive vocabulary.",
            "Overview · Global → Aggregates → Counts"),

        new(MetricKey.Lines, GlossarySection.Chats, "Lines",
            "How many lines of text were written.",
            _ => "Lines of text: a message with one line break has two lines; a message without text has none, and so " +
                "does a forwarded one.",
            "Overview · Global → Aggregates → Counts"),

        new(MetricKey.AverageMessageLength, GlossarySection.Chats, "Average message length",
            "How long a person's messages are.",
            _ => "Characters ÷ text messages; messages without text are not counted.",
            "Overview · Members → Profile · Text → Style fingerprint"),

        new(MetricKey.TextSmiley, GlossarySection.Chats, "Text smiley",
            "A smiley typed with characters rather than picked as an emoji.",
            _ => "A smiley such as :) or xD standing as a word of its own, or a run of brackets — ) or ((( — at the start " +
                "of a message, after a space, a letter, “?” or “!”. A bracket that closes one opened earlier in the " +
                "message, or that follows a digit, is not a smiley, and the characters of a link are not read. A share — " +
                $"a person's or a year's — needs {NumberFormat.Integer(TextHabits.MinTextMessagesForShare)} text messages under it.",
            "Text → Words")
        {
            Hint = _ => "A smiley such as :) or xD standing as a word of its own, or a run of brackets such as ) or (((. " +
                $"A share needs {NumberFormat.Integer(TextHabits.MinTextMessagesForShare)} text messages under it.",
        },

        new(MetricKey.EffectiveEmojiNumber, GlossarySection.Chats, "Effective number of emoji",
            "How varied someone's emoji are: many used evenly, or a few favorites.",
            _ => "How many emoji there would be if each were used equally often — the exponent of the Shannon entropy of " +
                "the emoji in someone's text. Ten emoji used evenly give 10; ten of which one takes nine uses in ten give " +
                $"under 2. Counted from {NumberFormat.Integer(EmojiVariety.MinUses)} emoji; reactions are not counted.",
            "Text → Words")
        {
            Hint = _ => "How many emoji there would be if each were used equally often: ten used evenly give 10, ten with " +
                $"one taking nine uses in ten give under 2. Counted from {NumberFormat.Integer(EmojiVariety.MinUses)} emoji; " +
                "reactions are not counted.",
        },

        new(MetricKey.WritingEffort, GlossarySection.Chats, "Writing effort (0–1)",
            "Short replies or long, written-out messages.",
            context => $"{EffortWeight(Count.EffortMeanLengthWeight, "Half")} comes from the average message length (full from " +
                $"{NumberFormat.Integer(Count.EffortNormalizationDivisor)} chars up), " +
                $"{EffortWeight(Count.EffortLongShareWeight, "half")} from the share of long " +
                $"({LongFrom(context)}) messages: 0 — short replies only, 1 — long messages throughout.",
            "Overview",
            new(LongFrom, AppRoutes.StatisticsSettings)),

        new(MetricKey.MicroMessage, GlossarySection.Chats, "Micro message",
            "A reply of a word or two.",
            context => $"A text message shorter than {Quantity(context.Configuration.MicroMessageMaxLength, "character")}.",
            "Overview · Trends → Style & content · Global → Aggregates → Counts",
            new(MicroUnder, AppRoutes.StatisticsSettings)),

        new(MetricKey.LongMessage, GlossarySection.Chats, "Long message",
            "A written-out message.",
            context => $"A text message of {Quantity(context.Configuration.LongMessageMinLength, "character")} or more.",
            "Overview · Trends → Style & content · Global → Aggregates → Counts",
            new(LongFrom, AppRoutes.StatisticsSettings)),

        new(MetricKey.Monologue, GlossarySection.Chats, "Monologue",
            "One person writing on before anyone else writes.",
            context => "A run of consecutive messages from the same person before anyone else writes, counted from " +
                $"{Quantity(context.Configuration.MonologueMinLength, "message")}.",
            "Conversations → Monologues · Highlights",
            new(context => Quantity(context.Configuration.MonologueMinLength, "message"), AppRoutes.StatisticsSettings)),

        new(MetricKey.FollowUp, GlossarySection.Chats, "Follow-up",
            "Writing again the same day while nobody has answered yet.",
            _ => $"A message someone sends {ThresholdFormat.Duration(FollowUps.MinGap)} or more after their own last one on " +
                "the same day (the day starts at the chat's day boundary), with nobody else writing in between.",
            "Conversations → Follow-ups · Highlights",
            new(DayStart, AppRoutes.DayStartSetting)),

        new(MetricKey.MostFollowUpsInTurn, GlossarySection.Chats, "Most follow-ups in one turn",
            "The longest string of follow-ups before anybody answered.",
            _ => "The most follow-ups one person sent in a single turn — messages each " +
                $"{ThresholdFormat.Duration(FollowUps.MinGap)} or more after their own last one on the same day, before anybody " +
                "else wrote.",
            "Conversations → Follow-ups · Highlights"),

        new(MetricKey.WroteAgainAfterSilence, GlossarySection.Chats, "Wrote again after a silence",
            "Writing again days later while nobody has answered.",
            _ => $"Someone wrote again after {NumberFormat.Quantity(FollowUps.SilenceMinDays, "day")} or more without a " +
                "message since their own last one, with nobody else writing in between.",
            "Conversations → Follow-ups"),

        new(MetricKey.RapidFire, GlossarySection.Chats, "Rapid-fire messages",
            "One thought split into a burst of short messages fired off seconds apart.",
            context => "A burst is at least " +
                $"{NumberFormat.Integer(context.Configuration.RapidFireMinBurstSize)} text messages in a row from one " +
                $"person, at most {NumberFormat.Integer(context.Configuration.RapidFireMaxMedianWordsPerMessage)} words " +
                "per message in the median, gaps up to " +
                $"{NumberFormat.Integer(context.Configuration.RapidFireMaxIntraBurstGap.TotalSeconds)} s. Rapid-fire " +
                "messages % is the share of a person's text messages inside bursts; Bursts, Average burst size and " +
                "Longest burst count the bursts and their messages. A monologue is any run before anyone else " +
                "writes, however slow — see Conversations → Monologues.",
            "Text → Writing analysis",
            new(RapidFireLimits, AppRoutes.StatisticsSettings))
        {
            Needs = ProviderData.Seconds,
            Hint = context => "A burst is at least " +
                $"{NumberFormat.Integer(context.Configuration.RapidFireMinBurstSize)} text messages in a row from one " +
                $"person, at most {NumberFormat.Integer(context.Configuration.RapidFireMaxMedianWordsPerMessage)} words " +
                "per message in the median, gaps up to " +
                $"{NumberFormat.Integer(context.Configuration.RapidFireMaxIntraBurstGap.TotalSeconds)} s; rapid-fire " +
                "messages % is the share of a person's text messages inside bursts.",
        },

        new(MetricKey.LongestStreak, GlossarySection.Chats, "Longest streak",
            "The longest run of active days.",
            _ => "The longest unbroken run of consecutive days that each had at least one message.",
            "Time → Date statistics · Highlights · Global → Chats"),

        new(MetricKey.LongestSilence, GlossarySection.Chats, "Longest silence",
            "The longest run of days without a single message.",
            _ => "The longest unbroken run of consecutive days with no messages at all.",
            "Time → Date statistics · Highlights"),

        new(MetricKey.Burstiness, GlossarySection.Chats, "Burstiness within a day",
            "How unevenly the messages of a day are spaced.",
            _ => "+1 runs of messages with long quiet stretches between them, 0 random, −1 an even rhythm. Only the " +
                "pauses inside one day count, so the night does not inflate " +
                $"it. For example, {NumberFormat.Decimal2(0.7)}: a run of messages within minutes, then hours of quiet; " +
                $"{NumberFormat.Decimal2(0.3)}: messages spread more evenly over the day. {BurstinessBands} A person or a " +
                $"chat with fewer than {NumberFormat.Integer(Rhythm.MinGaps)} pauses within a day has no value.",
            "Conversations → Sessions · Global → Chats · Global → Relationships → Leagues")
        {
            Hint = _ => "−1 an even rhythm, 0 random, +1 runs of messages with long quiet stretches between them, counting " +
                $"only the pauses within a day. {BurstinessBands}",
        },

        new(MetricKey.DaysOpenedClosed, GlossarySection.Chats, "Days opened / closed",
            "Who sends the first and the last message of the day.",
            context => "Days opened — the days on which a person sent the first message of the day; days closed — the " +
                "last one. Open % and Close % are their shares of the days with messages. A day starts at " +
                $"{DayStart(context)}.",
            "Time → Day starters / enders",
            new(DayStart, AppRoutes.DayStartSetting)),

        new(MetricKey.PrimeTime, GlossarySection.Chats, "Prime time",
            "The busiest time of the day.",
            _ => "The busiest hour of the day together with the hour before and after it.",
            "Highlights → Busiest hour (groups)"),

        new(MetricKey.Question, GlossarySection.Chats, "Question",
            "A message that asks something.",
            _ => "A question is any text message that contains “?”.",
            "Text → Questions"),

        new(MetricKey.QuestionRate, GlossarySection.Chats, "Question rate",
            "How often a person asks.",
            _ => "Share of text messages that contain “?”.",
            "Text → Questions · Members → Profile · Global → Chats"),

        new(MetricKey.AnsweredByOtherPerson, GlossarySection.Chats, "Answered by the other person",
            "How many questions got an answer.",
            context => "Share of questions the other person answered with the very next message, within " +
                $"{SessionPause(context)}.",
            "Text → Questions",
            new(SessionPause, AppRoutes.StatisticsSettings)),

        new(MetricKey.Turn, GlossarySection.Chats, "Turn",
            "A run of messages by one person before someone else writes.",
            context => "Someone answers a turn by writing the next message before a pause of at least " +
                $"{SessionPause(context)} ends the session; the gap is their response time. A person's turn count is how " +
                "many turns they answered.",
            "Engagement → Replies",
            new(SessionPause, AppRoutes.StatisticsSettings)),

        new(MetricKey.ReplyChain, GlossarySection.Chats, "Reply chain",
            "A message, its reply, the reply to that reply and so on.",
            _ => "Only explicit replies link a chain, and every branch counts: a message with two replies makes a chain " +
                "of three. The average and the longest count chains of at least two messages.",
            "Engagement → Replies") { Needs = ProviderData.ReplyLinks },

        new(MetricKey.StyleSimilarity, GlossarySection.Chats, "Style similarity",
            "How alike two people write.",
            _ => $"{StyleSimilarityHint} {StyleSimilarityWriter.VerdictHint}",
            "Text → Style fingerprint · Global → Chats · Global → Relationships → Style & language")
        {
            Hint = _ => StyleSimilarityHint,
        },

        new(MetricKey.StyleCloseness, GlossarySection.Chats, "Closeness",
            "How alike two people write on one dimension of style.",
            _ => "How close the two are on this dimension compared with how much people usually differ on it: 100% — " +
                $"the same, 0% — further apart than most people. From {NumberFormat.Integer(Stylometry.CloseDimensionScore * 100)}% " +
                "the dimension counts as close.",
            "Text → Style fingerprint"),

        new(MetricKey.ParticipantRatio, GlossarySection.Chats, ParticipantRatio.ColumnTitle,
            "How many times one side's value is the other's.",
            _ => "The first side's value ÷ the second's: above 1× the first side's is higher, below 1× the second " +
                "side's is.",
            "Comparison tables of a private chat · Global → Overview · Global → Aggregates"),

        new(MetricKey.DurationCoverage, GlossarySection.Chats, "Duration coverage",
            "How many voice and video messages have a known length.",
            _ => "Share of voice and video messages whose length is known. Durations and averages count only those.",
            "Media → Voice/video messages") { Needs = ProviderData.MediaDetails },

        new(MetricKey.ReactionKinds, GlossarySection.Chats, "Reaction kinds",
            "Reactions grouped by the feeling their emoji shows.",
            _ => ReactionKindText.Lists,
            "Engagement → Reactions")
        {
            Needs = ProviderData.Reactions,
            Hint = _ => ReactionKindText.Grouping,
        },

        new(MetricKey.Era, GlossarySection.Chats, "Era",
            "A stretch of a chat's history that kept one pace and one manner until the next lasting change.",
            _ => "The history is cut, week by week, where its measures change level and stay there: messages a week, the " +
                "median answer within a session and the length of text messages, plus each side's share of the messages " +
                "and of the initiatives (see Initiative) in a chat of two, and how many members write a week in a group. " +
                $"An era lasts at least {Quantity(Eras.MinWeeksInEra, "week")}; a stretch under " +
                $"{Quantity(Eras.MinWeeksOfInnerEra, "week")} between two eras, such as the holidays with a few quiet " +
                "weeks after them, belongs to the eras around it, so a dip that passes is no era of its own. Weeks start " +
                "on Monday, on the clock, and only whole ones count. Eras tell what has lasted, so no forecast is drawn.",
            "Trends → Eras")
        {
            Hint = _ => "A stretch of the history that kept one pace and one manner: the history is cut, week by week, " +
                "where its measures change level and stay there.",
        },

        new(MetricKey.EraChange, GlossarySection.Chats, "What changed between eras",
            "The measures whose level moved most from the era before.",
            _ => EraWriter.WhatChangedRule(Enum.GetValues<EraDimension>()),
            "Trends → Eras")
        {
            Hint = _ => EraWriter.WhatChangedHint,
        },

        new(MetricKey.Reciprocity, GlossarySection.Groups, StatisticsDisplayConstants.Interactions.ReciprocityTitle,
            "How two-way the exchange between two members is.",
            _ => "The weaker direction ÷ the stronger: 1 — equal both ways, 0 — one way only. " +
                $"From {NumberFormat.Decimal2(StatisticsDisplayConstants.Interactions.MutualBalanceThreshold)} a pair " +
                "counts as mutual.",
            "Interactions → Communities · Interactions → Reactions") { Needs = ProviderData.ReplyLinks | ProviderData.Reactions },

        new(MetricKey.Community, GlossarySection.Groups, "Community",
            "Members who reply to each other more often than their overall reply activity would predict, so a busy member may " +
                "still trade more replies with members outside.",
            _ => "Members are grouped so that as many replies as possible stay inside a group, beyond what chance would " +
                "keep there. Communities are numbered from the largest.",
            "Interactions → Communities") { Needs = ProviderData.ReplyLinks },

        new(MetricKey.UnconnectedMembers, GlossarySection.Groups, "Unconnected members",
            "Members outside every community.",
            _ => "Members with no replies to or from another member, and any member no community took in.",
            "Interactions → Communities") { Needs = ProviderData.ReplyLinks },

        new(MetricKey.Betweenness, GlossarySection.Groups, "Betweenness",
            "Who connects otherwise separate parts of the group.",
            _ => "Share of the shortest reply paths between two other members that pass through this member: 0 — none, " +
                "1 — all of them. A reply in either direction links two members.",
            "Interactions → Communities") { Needs = ProviderData.ReplyLinks },

        new(MetricKey.ContributionEvenness, GlossarySection.Groups, "Contribution evenness",
            "How evenly the members share the messages.",
            _ => "100% — every member sends an equal share of messages, 0% — one member sends everything. Every member " +
                "whose share is off an equal split lowers it, a busy member and a lurker alike.",
            "Conversations → Balance · Trends → Relationship"),

        new(MetricKey.ContributionEvenYear, GlossarySection.Groups, "Most / least even year of a group",
            "The years whose messages the members shared most and least evenly.",
            _ => "The calendar years with the highest and the lowest contribution evenness among the " +
                $"years with at least {NumberFormat.Integer(Reciprocity.MinMessagesPerComparedYear)} messages.",
            "Conversations → Balance"),

        new(MetricKey.ContributionConcentration, GlossarySection.Groups, "Concentration (Gini)",
            "How much of the conversation a few members carry.",
            _ => "Gini coefficient of per-member message counts: 0 — everyone sends an equal share, near 1 — a single " +
                "member sends nearly everything.",
            "Conversations → Balance · Global → Chats"),

        new(MetricKey.CoAttendance, GlossarySection.Groups, "Co-attendance (shared sessions)",
            "How many conversations two members both took part in.",
            context => "Sessions in which both members wrote, whether or not they replied to each other; a new session " +
                $"starts after a pause of at least {SessionPause(context)}.",
            "Conversations → Companions · Members → Profile",
            new(SessionPause, AppRoutes.StatisticsSettings)),

        new(MetricKey.MemberRecency, GlossarySection.Groups, "Activity recency (members)",
            "How recently each member wrote.",
            _ => $"Days since the member's last message, counted back from the chat's latest message: {RecencyBands}. " +
                "A member who wrote but is no longer in the group is Left.",
            "Members → Dynamics"),

        new(MetricKey.MostInfluential, GlossarySection.Groups, "Most influential",
            "Who draws the most engagement.",
            _ => "The member who received the most reactions and replies.",
            "Influence → Ranking") { Needs = ProviderData.ReplyLinks | ProviderData.Reactions },

        new(MetricKey.MostEfficient, GlossarySection.Groups, "Most efficient",
            "Who draws the most engagement for each message.",
            _ => "Most reactions and replies received per 100 messages sent, among members with at least " +
                $"{NumberFormat.Integer(StatisticsDisplayConstants.Influence.MinMessagesForEngagementRate)} messages.",
            "Influence → Ranking") { Needs = ProviderData.ReplyLinks | ProviderData.Reactions },

        new(MetricKey.MembersReached, GlossarySection.Groups, "Members reached",
            "How many members engage with a member.",
            _ => "Different members who replied to or @-mentioned this member.",
            "Members → Profile · Influence → Ranking") { Needs = ProviderData.ReplyLinks },

        new(MetricKey.AnsweredInGroup, GlossarySection.Groups, "Answered",
            "How many questions got a reply.",
            _ => "Share of questions that got a direct reply from another member.",
            "Text → Questions") { Needs = ProviderData.ReplyLinks },

        new(MetricKey.EngagementRate, GlossarySection.Channels, "Engagement rate",
            "How many of a post's viewers react to it, comment on it or forward it.",
            context => $"(Reactions + comments + forwards) ÷ views of a post, averaged over {PostsAboveViewFloor(context)}.",
            "Overview · Engagement · Authors",
            new(ViewFloor, AppRoutes.StatisticsSettings)) { Needs = ProviderData.PostCounters },

        new(MetricKey.CommentRate, GlossarySection.Channels, "Comment rate",
            "How many of a post's viewers comment on it.",
            context => $"Comments ÷ views of a post, averaged over {PostsAboveViewFloor(context)} that have a comment section.",
            "Engagement",
            new(ViewFloor, AppRoutes.StatisticsSettings)) { Needs = ProviderData.PostCounters },

        new(MetricKey.ReachRate, GlossarySection.Channels, "Reach rate (recent)",
            "How many of the subscribers see a post.",
            context => $"Average views of the last {Quantity(context.Configuration.ErrWindowPosts, "post")} ÷ today's " +
                "subscribers. Recent posts were shown to about today's audience, so this is how far the channel reaches now.",
            "Overview · Over time",
            new(context => Quantity(context.Configuration.ErrWindowPosts, "post"), AppRoutes.StatisticsSettings)) { Needs = ProviderData.PostCounters },

        new(MetricKey.AllTimeReachRate, GlossarySection.Channels, "Reach rate (all-time)",
            "How many of the subscribers a post has reached, over the channel's whole history.",
            _ => "Average views of every post ÷ today's subscribers. Older posts met a different audience, so it can sit " +
                "above or below the recent rate.",
            "Overview") { Needs = ProviderData.PostCounters },

        new(MetricKey.StarReactions, GlossarySection.Channels, "Star reactions",
            "How many ⭐ reactions the posts got.",
            _ => "Every ⭐ reaction on the posts: paid stars cannot be told apart from a plain ⭐ reaction, so both count here.",
            "Engagement"),

        new(MetricKey.RankingFloor, GlossarySection.Global, "Ranking floor",
            "Chats too small to compare fairly.",
            context => context.RankingFloor == 0
                ? "The floor is off: it hides no chat from the chat table and leaves none out of the rankings, chat of the year and signals."
                : $"Chats under {Quantity(context.RankingFloor, "message")} are hidden from the chat table and left " +
                  "out of the rankings, chat of the year and signals, but still count in the “All” totals.",
            "Global → Chats · Relationships · Signals & changes",
            new(context => Quantity(context.RankingFloor, "message"), AppRoutes.StatisticsSettings)),

        new(MetricKey.LeagueFloor, GlossarySection.Global, "League floor",
            "Chats too small for the leagues.",
            context => (context.LeagueFloor == 0
                    ? "The floor is off: it leaves no chat out of the leagues on Relationships. "
                    : $"Chats under {Quantity(context.LeagueFloor, "message")} are left out of the leagues on Relationships " +
                      "— balance, initiative, response time, style mirroring and vocabulary richness " +
                      "— where a rate or a style needs more messages to compare fairly; every other section still shows them. ") +
                $"The steadiest and burstiest chats take those from {Quantity(GlobalRelationshipsView.RhythmFloorOf(context.LeagueFloor), "message")} up.",
            "Global → Relationships",
            new(context => Quantity(context.LeagueFloor, "message"), AppRoutes.StatisticsSettings)),

        new(MetricKey.ChatRecency, GlossarySection.Global, "Activity recency (chats)",
            "How recently each chat was active.",
            _ => $"Days since the chat's last message, counted back from the latest message across these chats: {RecencyBands}.",
            "Global → Chats · Relationships"),

        new(MetricKey.MessagesPerActiveDay, GlossarySection.Global, "Messages per active day",
            "How busy a typical active day of a chat is.",
            context => $"Messages per day that has any; a day starts at {DayStart(context)}.",
            "Global → Chats",
            new(DayStart, AppRoutes.DayStartSetting)),

        new(MetricKey.MyInitiative, GlossarySection.Global, "My initiative",
            "How often I write first after a silence.",
            context => "My share of the initiatives — the first message after at least " +
                $"{InitiativeGap(context)} of silence.",
            "Global → Chats · Relationships → Leagues",
            new(InitiativeGap, AppRoutes.StatisticsSettings)),

        new(MetricKey.AttentionConcentration, GlossarySection.Global, "Attention concentration (Gini)",
            "How much of my messaging a few chats carry.",
            _ => "Gini coefficient of per-chat message counts: 0 = attention spread evenly across chats, approaching 1 = " +
                "almost everything happens in a single chat. The ranking floor does not apply — this describes every chat.",
            "Global → Chats"),

        new(MetricKey.MergedStreak, GlossarySection.Global, "Longest streak (any chat)",
            "The longest run of days with a message somewhere.",
            _ => "Consecutive days with a message in at least one of these chats.",
            "Global → Records"),

        new(MetricKey.QuietWindow, GlossarySection.Global, "My quiet window",
            "When I usually go quiet at night and when I write again.",
            _ => "My nightly silence across my private chats, not sleep: travel, time zones and other messengers look the " +
                "same. For two days in a row that both hold my messages, it runs from my last message of the first day to " +
                "my first of the next; the figures are medians over such nights. Days follow the day start, so a message " +
                "past midnight still counts as late. A night that starts on Friday or Saturday is a weekend one.",
            "Global → Aggregates → Time")
        {
            Hint = _ => "My nightly silence across my private chats, not sleep: for two days in a row that both hold my " +
                "messages, from my last message of the first day to my first of the next.",
        },

        new(MetricKey.Signals, GlossarySection.Global, "Signals",
            "Changes worth a look: a new busy chat, a return after silence, a chat gone quiet or cooling down.",
            _ => "Signals are judged against the last day with messages in these chats, not today. A chat counts as gone " +
                $"quiet only after a steady year, {SignalWriter.SteadyYear}",
            "Global → Signals & changes")
        {
            Hint = _ => "Signals are judged against the last day with messages in these chats, not today.",
        },
    ];

    private static readonly Dictionary<MetricKey, MetricHelpEntry> ByKey = Entries.ToDictionary(entry => entry.Key);

    public static MetricHelpEntry Of(MetricKey key) => ByKey[key];

    public static string Hint(MetricKey key, MetricHelpContext context) => HintOf(Of(key), context);

    public static string Hint(MetricKey key) => Of(key) is { Threshold: null } entry
        ? HintOf(entry, AnyThresholds)
        : throw new InvalidOperationException($"{key} rests on a setting: pass the thresholds its numbers were computed with.");

    private static string HintOf(MetricHelpEntry entry, MetricHelpContext context) => (entry.Hint ?? entry.Explanation)(context);

    private static readonly MetricHelpContext AnyThresholds = MetricHelpContext.Of(StatisticsSettings.Default);

    public static string? SettingsHref(MetricKey key) => Of(key).Threshold?.SettingsHref;

    private static string DayStart(MetricHelpContext context) => ThresholdFormat.DayStart(context.Configuration.DayBoundary);

    private static string SessionPause(MetricHelpContext context) =>
        ThresholdFormat.Duration(context.Configuration.SessionPauseThreshold);

    private static string InitiativeGap(MetricHelpContext context) =>
        ThresholdFormat.Duration(context.Configuration.InitiativeGapThreshold);

    private static string MicroUnder(MetricHelpContext context) => ThresholdFormat.MicroUnder(context.Configuration);

    private static string LongFrom(MetricHelpContext context) => ThresholdFormat.LongFrom(context.Configuration);

    private static string EffortWeight(double weight, string half) => weight == 0.5 ? half : NumberFormat.Percent(weight);

    private static string RapidFireLimits(MetricHelpContext context) =>
        $"{NumberFormat.Integer(context.Configuration.RapidFireMinBurstSize)}+ messages · " +
        $"≤{NumberFormat.Integer(context.Configuration.RapidFireMaxMedianWordsPerMessage)} words · " +
        $"gaps ≤{NumberFormat.Integer(context.Configuration.RapidFireMaxIntraBurstGap.TotalSeconds)} s";

    private static string ViewFloor(MetricHelpContext context) =>
        Quantity(context.Configuration.MinViewsForRateMetrics, "view");

    public static string PostsAboveViewFloor(MetricHelpContext context) =>
        $"posts with at least {Quantity(context.Configuration.MinViewsForRateMetrics, "view")}";

    private static string BurstinessBands =>
        $"Under {NumberFormat.Decimal2(Rhythm.EvenBelow)} fairly even, from {NumberFormat.Decimal2(Rhythm.EvenBelow)} " +
        $"bursts, above {NumberFormat.Decimal2(Rhythm.SharpAbove)} sharp bursts.";

    private static string StyleSimilarityHint =>
        "How alike the two write across length, vocabulary, punctuation, capitals and emoji: 100% = the same habits. " +
        $"Needs at least {NumberFormat.Integer(Stylometry.MinTextMessagesPerSide)} text messages from each.";

    private static string RecencyBands =>
        $"Active ≤{Recency.ActiveWithinDays}, Fading ≤{Recency.FadingWithinDays}, " +
        $"Dormant >{Recency.FadingWithinDays}";

    private static string Quantity(long value, string singular) => NumberFormat.Quantity(value, singular);
}
