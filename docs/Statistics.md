# Dialog Statistics — Foundation

What the statistics of one conversation share, private chat or group, whichever messenger it comes from: the Private/Group axis, the tabs, the analysis model, its configuration, the period slice and the display conventions. What each statistic means is in [`DialogStatistics.md`](DialogStatistics.md).

## Private and group

[`DialogKind`](../src/Domain/DataAnalysis/Dialog/DialogKind.cs) is `Private` or `Group`, set once at construction. A private chat is the N = 2 case of a group: every module is N-aware and yields the same shapes for both kinds; only the presentation branches (`StatisticsTabBase.IsGroup`), and the group path must never change N = 2. A group is at most 100 participants by design; channels are a separate `ChannelAnalysisResult`, not a third kind.

`User.FullName` is never empty: a name-less account falls back to its id, so `""` is no "no name" sentinel.

## Tabs

The tree and its visibility rules: [`DialogStatTabs`](../src/Application/Pages/Dialogs/DialogStatTabs.cs). The open tab is in the address (`?tab=&sub=`).

| Tab | Answers |
|---|---|
| Overview | How much each side writes; key takeaways |
| Highlights | The chat's records |
| Text | Words, word comparison, writing, style fingerprint, questions |
| Media | Media types, voice and video messages, forwards |
| Calls | Calls; group calls |
| Engagement | Reactions, replies, edits |
| Time | Dates and streaks, who opens and closes the day |
| Trends | How volume, style, rhythm and balance drift; year over year; the eras of the history |
| Conversations | Sessions, initiative, killers and revivers, monologues, follow-ups, synchrony, balance |
| Members, Interactions, Influence | Group only — see [`GroupStatistics.md`](GroupStatistics.md) |
| Message search | Search, matches by month, the conversation around a hit, export |

A bot chat has no Calls, Conversations, Day starters / enders or Trends → Relationship; a group shows Calls only with a call, a group call or an invite to one; Saved Messages drops the views that weigh one side against the other. A chat with a person keeps Calls, Questions, Voice/video, Forwards, Reactions and Replies even when empty, to say so; elsewhere they show only with data, and Replies stays while a second author leaves response times between turns.

## The model — `DialogAnalysisResult`

[`DialogAnalysisResult`](../src/Domain/DataAnalysis/Dialog/DialogAnalysisResult.cs) is one analysis run (`Id` is per run, not the dialog's).

- `Messages` is the corpus analyzed, kept for search and export. Cached history is an archive: a message deleted in Telegram after caching stays counted, on purpose.
- `Users` covers every author; a group's author outside the roster is named by the provider where it can look them up by a message of theirs ([`PeopleOutsideRosterStep`](../src/Application/Workflows/Steps/PeopleOutsideRosterStep.cs)), and an unknown `FromId` left after that gets a synthetic "Deleted Account".
- `UsersStatistics` is the whole-dialog aggregate "All" (`WholeDialogStatistics`, first) plus one [`UserMessagesStatistics`](../src/Domain/DataAnalysis/Dialog/UserMessagesStatistics.cs) per participant. "All" is the only scope with a null `User` and is computed over the participants' messages, not summed: a service message (a join, a rename, and on Telegram every service line but a call — a pin, a chat photo, a theme) is no one's (`Message.IsAuthored`) and counts in no figure of messages — not in "All", Trends, the period filter or Highlights — only in the member history and in the composition's "service" category. A channel's "All" is every post. A participant id comes from `MemberId`, never `User!.Id`; the participants without "All" from `ParticipantsStatistics` or `.Participants()`.
- A participant's share of messages is of `AuthoredMessagesCount` (`MessageShareOf`), the count of "All", so shares add up to 100 %.
- A *message with text* is non-forwarded with non-whitespace text; vocabulary, language and sentence statistics read only these. A *link* is a provider `Url`/`TextUrl` entity or, without entities, a dotted run ending in a real top-level domain, an internationalized one ("укр") checked in its ASCII form; a capital in that label ("ASP.NET") makes it a product name, and an "@" right before the host a mail address or a handle ("@ann.me"): neither is a link, though both leave the words ([`LinkParser`](../src/Domain/DataAnalysis/LinkParser.cs)).

**Construction.** Empty `messages` throws `InvalidOperationException("No messages")`; a conversation with no message of a person — none at all, or service lines alone — is never analyzed: its page is an empty state that says which (`CalculateStatisticsStep`, `EmptyConversationKind`). Per-user statistics run in parallel; the dialog modules build in two bounded parallel waves, the second reading the first (sessions feed flow, latency, trends, highlights).

**What the source does not tell.** `StatisticsConfiguration.KnownData` lists the kinds of data the messages carry — those of the chat itself where a provider's chats differ by source (WhatsApp), and in Global what every chat of the scope carries. A module built wholly on an untold kind is null, not zero (`ReplyStatistics`, `EditStatistics`, `Forwards`, `Membership`); what only partly rests on one, such as file sizes and the lengths of recordings, is left out by the tab that shows it, which says so once at its top (`MissingDataNotes`). `StatisticsConfiguration.MediaTypes` lists the media types the source has at all: a type outside it has no row, column or search option and no word in a title (`VoiceLabels`), one inside it stays at zero.

**Empty input.** Apart from those, reference properties are never null after construction: an empty scope gets `[]`, zeros and shared `Empty` instances. The exception is an optional record whose null *is* the signal (`LongestSession`, `TopEmoji`, `MostReactedMessage`, the `GroupRecordsStatistics` records).

## Configuration

[`StatisticsConfiguration`](../src/Domain/DataAnalysis/StatisticsConfiguration.cs) comes from Settings → Statistics (`StatisticsSettings.ToConfiguration()`, clamped); defaults live in `StatisticsConstants`.

| Setting | Default | Defines |
|---|---|---|
| `DayBoundary` | 04:00 | The statistics day |
| `SessionPauseThreshold` | 1 h | A session; the questions' answer window |
| `InitiativeGapThreshold` | 6 h | An initiative |
| `MonologueMinLength` | 3 | A monologue |
| `MicroMessageMaxLength` / `LongMessageMinLength` | 5 / 200 chars | Micro and long messages |
| `RapidFire*` | 45 s / 3 / 4 words | A rapid-fire burst |

**The statistics day.** Every count of days takes a message's day from [`DayBoundary.DayOf`](../src/Domain/DataAnalysis/Core/DayBoundary.cs), never `Date.Date`: with 04:00 a talk past midnight counts toward the evening it started, and New Year's night belongs to the old year. Hours, weekdays, weeks, months and years stay on the clock, except in the period filter: its periods and its month strip count statistics days, so a month's bar holds what its slice shows. A date printed without its time is the moment's statistics day too (`DayLabel` of the tab bases, `WrappedMessage.Day` in the deck), and a chat's history runs from the day of its first authored message (`FirstCoveredDay`) to that of its last, whatever service lines stand outside it.

**The clock.** A provider gives every moment in UTC; the analysis sees it projected once onto the user's clock ([`ZoneTimeline`](../src/Infrastructure.Auth/Models/ZoneTimeline.cs) through `DisplayTimeZoneExtensions.ToZone`): the Settings time zone, and on the days of a period from Settings → “Other zones by period” the zone of that period. A period runs from the start of its first day to the end of its last on its own calendar. Every date takes the zone of its own moment, a roster join and what the chat lists show included. Messages stay ordered by the shown time, so no gap is negative. A file whose times carry no zone is read in the Settings zone alone; periods only change how its moments are shown.

**The order of messages.** The analysis, the conversation panel and everything that picks a first or last message order by [`MessageOrder`](../src/Domain/Models/MessageOrder.cs): the shown time, then the message id as a number. Messages of one second share a time, and a provider pages history newest first, so the time alone would put a bot's answer before the command it answers.

The group top-K (default 10) and the common-words switch are presentation settings: changing them re-renders without recomputing.

## Period

The period card narrows every tab to All time, the last 12 or 3 months, a year or a range of months. Any period but All time gets its own `DialogAnalysisResult` from [`PeriodSliceService`](../src/Application/Services/Statistics/PeriodSliceService.cs), built from the messages of an `AnalysisPeriod` of whole statistics days; it is recomputed on demand, never persisted, and lives only in the address (`period=`).

The slice recounts everything the tabs show, and its day counts span the period's days. An axis of weeks, months or years draws only the steps holding a day of the period (`ShownPeriod.HoldsADayOf`): on the clock the last night of 2024 stands in January 2025, so the charts leave it out while the totals keep it. The title, participant order, member colors and tab set stay the whole history's; Global and channels ignore the period, Year Wrapped slices its own year.

## Display conventions

- UI text is English; numbers and dates follow Settings → Regional format through the shared formatters (`NumberFormat`, `DurationFormat`, `PeriodLabel`).
- A private chat lists the owner first, whoever wrote first; a group lists members by first message where it does not rank them.
- Per-user tables: participants, "×", "All". "×" (private only) is the first participant's value over the second's, "—" for non-numbers, two zeros and a length of time read as "<1s" or "<1m". A table under KPI tiles that give the whole-dialog figures drops "All", and so does a chat with one participant (Saved Messages), where "All" repeats that person (`ComparisonColumns.HasOneParticipant`).
- Weeks start on Monday. Charts over time mark a period held only in part ([`PartialPeriods`](../src/Domain/DataAnalysis/Core/PartialPeriods.cs)): “in progress” only while more can come, else up to the last day of the data — an import, a closed period, a period of Global over by the calendar.
- Metric hints and the Glossary read one registry, [`MetricHelp`](../src/Application/Models/MetricHelp.cs). A metric that cannot exist without a kind of data names it, and the Glossary of a source lacking that kind leaves it out.

## Where to go next

- [`DialogStatistics.md`](DialogStatistics.md) — every statistic, Key takeaways, Year Wrapped.
- [`GroupStatistics.md`](GroupStatistics.md) — group presentation and group-native modules.
- [`ChannelStatistics.md`](ChannelStatistics.md) — channels.
- [`GlobalStatistics.md`](GlobalStatistics.md) — across all chats.
- [`UI.md`](UI.md) — controls, chart and page rules.
