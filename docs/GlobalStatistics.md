# Global Statistics

Global statistics looks at all selected conversations at once: a loading run ([`GlobalLoading`](../src/Application/Pages/Global/GlobalLoading.razor)) summarizes each chat into a persisted `ChatSummary`, and the statistics page ([`GlobalStatistics`](../src/Application/Pages/Global/GlobalStatistics.razor)) merges the summaries. Per-dialog foundations: [`Statistics.md`](Statistics.md), [`DialogStatistics.md`](DialogStatistics.md), [`GroupStatistics.md`](GroupStatistics.md); controls and charts: [`UI.md`](UI.md).

## What it is

| Product | Question | Shape |
|---|---|---|
| Cross-chat comparison | How is my communication spread across chats? | One row per chat — the group "top-K + Others" pattern with chats as the ranked entity. |
| Merged aggregates | What do all my messages look like together? | **Me / Partners / All** — the N = 2 private shape over the merged corpus. |

Global is **not** a third `DialogKind` and **not** one `DialogAnalysisResult` over a merged message list. Conversation semantics (sessions, initiative, balance…) exist only inside one chat, so they enter Global as per-chat columns, never as merged values. "Me" is the provider's logged-in user.

## Scopes and loading modes

- **Private** — full history of the selected private dialogs. Bots, the messenger's own service accounts (`ProviderProfile.ServiceAccountIds`) and Saved Messages start unchecked.
- **Groups** — full history of selected groups (≤ 100 participants); the roster is fetched, so summaries carry participants, my rank and share, and the group Gini. Channels stay outside Global ([`ChannelStatistics.md`](ChannelStatistics.md)).
- An **owner-only** group mode (only my messages via MTProto `messages.search` with `from_id`, marked partial in the manifest) is designed but not implemented.

The kinds have separate summary stores, so a dialog and a group sharing a raw id never collide. The picker's selection is stored per user as **deviations from the default rule** ([`IGlobalChatSelectionStore`](../src/Infrastructure.DAL/Caching/Services/IGlobalChatSelectionStore.cs)), not in a claim — hundreds of ids would bloat the auth cookie.

[`GlobalDownloadEstimate`](../src/Application/Models/Global/GlobalDownloadEstimate.cs) counts what a run reads in people's messages and weighs its time by every row. Already covered is what the message cache of the current schema holds (a fresh summary keeps no messages), for an import what a run need not read again. A 100-row request is priced at 0.76 s, measured on a 153-chat first run with its flood waits. A finished run counts as kept only the chats whose cache manifest is of the current schema: another is dropped on opening. A session that keeps no messages is never promised that chats open from this computer.

## Pipeline

### Download

The run reuses the per-dialog loader wholesale — one shared chunk cache, delta loading, the rate-limit and retry gates — so nothing is cached twice and a chat opened after a run finds its chunks ready.

- [`GlobalLoadingWorkflow`](../src/Application/Workflows/GlobalLoadingWorkflow.cs) walks chats **strictly sequentially**: the rate limiter is one global gate, so parallel chats add no throughput and double peak memory.
- [`BeginGlobalChatStep`](../src/Application/Workflows/Steps/BeginGlobalChatStep.cs) classifies each chat over scouted list data, with no network call: fresh → skip; other settings → re-summarize from cached chunks; new messages or no summary → delta download. A run therefore sees nothing newer than the chat list, so with every chosen chat fresh the picker refreshes the list instead of starting a run ([`GlobalNewMessagesCheck`](../src/Application/Models/Global/GlobalNewMessagesCheck.cs)).
- [`SummarizeChatStep`](../src/Application/Workflows/Steps/SummarizeChatStep.cs) builds the full `DialogAnalysisResult` and its summary, persists the summary and drops every reference; it never publishes into `ScopedAppState` residency. A chat with no message by a person is **empty**: it gets an `EmptyChatMark` in a store of its own instead of a summary (one stored earlier is removed, as the merge reads every one), and runs skip it until the list shows a newer message or other content, by the rule summaries follow, its zones key included.
- Each chat runs in a child [`GlobalChatWorkflow`](../src/Application/Workflows/GlobalChatWorkflow.cs): a failure is recorded and the run goes on (a saga in the loop was rejected — WorkflowCore's compensation fails every ancestor scope).
- A stop ends the messenger's pause and asks it nothing more. The chat it was at is left to do, not failed, and gets no summary of a part of its messages; a re-run resumes from durable chunks and summaries.
- Progress rides its own `StateTopic.GlobalLoading`. The ETA switches to the run's own cost per request only after a minute of downloading: Telegram lets the first ~31 requests through without a pause. A provider without `RemoteHistory` has no pace, ETA or estimate.

### Summarize, then merge

> **At most one chat's message corpus is materialized in memory at any moment.**

The per-chat analyzer is the unchanged `DialogAnalysisResult`, so every column keeps the house semantics; the price is wall time, which matters far less than download time and memory. [`ChatSummaryBuilder.Summarize`](../src/Domain/DataAnalysis/Global/ChatSummaryBuilder.cs) builds it and projects it into scalars and mergeable accumulators per side — **Owner / Others / All**; a service message is no one's (`Message.IsAuthored`), so All counts what the two sides do — stored, not summed, as its languages and the order its lengths first appear are the whole chat's. Both read the same per-message facts, tokenized once and held only until the summary is built: histograms the modules discard and word maps they truncate are counted from them.

### Persistence and invalidation

Global is the one place analytics are persisted, and only the compact `ChatSummary`, never a full analysis: one dialog recomputes in seconds, a global run covers hundreds. Everything else is recomputed on demand, the per-dialog period and pair slices included.

- [`GlobalSummaryStore`](../src/Infrastructure.DAL/Caching/Services/GlobalSummaryStore.cs) writes through the cache pipeline (protobuf → deflate → per-user AES). Protobuf beat LiteDB BSON on a 70k-word summary (1.39 MB, ~17 ms vs ~45 ms each way), and BSON would land on disk unencrypted.
- The **coverage stamp** (`LastMessageId`, `CoveredLastMessageDate`) is the newer of the scouted cursor the classification compared and the count probe's (`SummarizeChatStep.NewestCursor`), not the corpus tail: a chat ending in a service event would re-flag after every scout. Where the provider names it, the chat's **content stamp** joins it (`IConversationSource.ContentStamp`: an import's hash of the chat's pages, so an older message edited in a newer export shows). A recompute keeps the previous stamps; under other zones it takes the listed date of the same last message, as the stamp is a wall clock.
- The chat's `LastMessageDate` and last day, which recency and the scope's last active day read, date the messages summarized, never the stamp.
- A summary of a chat a newer import no longer holds is deleted ([`RemovedConversations`](../src/Application/Services/RemovedConversations.cs)).
- A live chat that left the conversation list (left, deleted, or gone on as a supergroup) is recomputed from its cached messages alone, named and peopled by its own summary ([`UnlistedConversation`](../src/Application/Workflows/UnlistedConversation.cs)); the messenger is never asked about it. With its messages not all cached the summary is deleted and the run reports the chat as **removed**, not failed. Until the list is read, nothing is.
- A summary's [`SummaryBasis`](../src/Domain/DataAnalysis/Global/SummaryBasis.cs) is the [`StatisticsSettingsHash`](../src/Domain/DataAnalysis/Global/StatisticsSettingsHash.cs) (a reflection dump of `StatisticsConfiguration`, so a new knob invalidates by construction; `KnownData` and `MediaTypes`, which describe the source, and the settings no figure of a summary reads — three of channels, the monologue length and three of rapid-fire — are left out, as any new member of either sort must be) plus the key of the user's zones ([`ZoneTimeline.Key`](../src/Infrastructure.Auth/Models/ZoneTimeline.cs)): another zone or zone period makes every summary need a recompute.
- [`ChatSummaryStaleness`](../src/Domain/DataAnalysis/Global/ChatSummaryStaleness.cs): **needs download** (scouted last message moved, or another content stamp; under other zones its id alone tells, not its date) beats **needs recompute** (schema version, settings hash or zones differ).
- A session whose import counts no author as the user's has no Global: a summary is split around the owner.
- Bump `ChatSummary.CurrentSchemaVersion` whenever a stored figure is computed differently.

### Merge and memory

[`GlobalAnalysisResult`](../src/Domain/DataAnalysis/Global/GlobalAnalysisResult.cs) is built from summaries alone: three [`GlobalScope`](../src/Domain/DataAnalysis/Global/GlobalScope.cs)s merged in [`ChatSummaryTotals`](../src/Domain/DataAnalysis/Global/ChatSummaryTotals.cs), a comparison row per chat, attention Gini, [`GlobalRecords`](../src/Domain/DataAnalysis/Global/GlobalRecords.cs), yearly activity and chat of the year. Per-dialog and merged figures share their math (`HistogramStatistics`, `GiniCoefficient`); the result is deterministic for any input order. The ranking floor only flags rows — totals and the concentration keep every chat.

Peak memory is the largest single dialog, as on its own page; the UI holds summaries and chart series, never messages. The word and emoji merge stays exact rather than pruned: the full Private scope (109 chats, 126k messages) merged in 60 ms with about 18 MB of maps.

## Mergeability rules

| Class | Metrics | Rule |
|---|---|---|
| Summed | Message, character, word, line counts; media buckets and size; calls, voice and video with durations; forwarded, edited, questions, reactions; per-day, per-month, hour, weekday counts | Exact sums; first and last dates are min/max. |
| Histogram | Median message length, message-length and word-length distributions, 24/7/168 heatmaps, active days and streaks | Exact: summaries keep full histograms and per-day counts. A scope with no text message has no length: "—", as on a chat's page. |
| Dictionary | Top words, emoji, received reactions; vocabulary diversity | Exact full-map merge, never pruned. |
| Per-chat fractions | Language mix | Do not merge. A cross-chat split is the text-message-weighted average of per-chat fractions, of the text whose language was detected ([`GlobalLanguages`](../src/Application/Models/Global/GlobalLanguages.cs)), under the floor of a chat's language table ([`ListedLanguage`](../src/Application/Models/ListedLanguage.cs)); the languages past the three a summary keeps of a side stay in that whole, as “Other / undetermined”. |
| Latency-like medians | Response and turn-gap medians, initiative share | Never merge — a median of medians is not the median. Per-chat columns; a cross-chat figure is the "typical chat" and says so. A group's `OthersTurnGapMedian` is the median of members' medians. |
| Conversation-shaped | Sessions, monologues, synchrony, balance, killer/reviver, openers, rapid-fire, burstiness, interaction network, influence, co-attendance, style similarity | Must not merge; per-chat columns and records only. |
| Owner's days | `ChatSummary.OwnerDays`: the owner's first and last message of each statistics day, in minutes from the day's start | A day in several chats takes the earliest first and the latest last. |

Dates are projected onto the user's clock — the Settings zone, or a period's zone on its days — once at assembly, identically for every chat, so merged hour and weekday buckets compare. Hashtags, file extensions and links by host are not in summaries, so Global omits them.

## The statistics page

`/global/statistics` switches **Private chats | Groups**; scope, tab, sub-tab, Chats columns and compared chats live in the URL ([`GlobalStatisticsUrlState`](../src/Application/Pages/Global/GlobalStatisticsUrlState.cs)). [`GlobalScopeCache`](../src/Application/Pages/Global/GlobalScopeCache.cs) reads each scope once and memoizes the merge per summary set and the chats' names. Tabs derive from [`GlobalTabBase`](../src/Application/Pages/Global/Tabs/GlobalTabBase.cs) — a sibling of the participant-centric `StatisticsTabBase` — over [`GlobalPresentationContext`](../src/Application/Models/Global/GlobalPresentationContext.cs), which ranks chats into the shared `GroupBreakdown`. In Groups the other side is **Other members** ([`GlobalScopeNames`](../src/Application/Models/Global/GlobalScopeNames.cs)).

A scope without summaries shows the first-run card, shared with Home ([`GlobalStartCard`](../src/Application/Models/Global/GlobalStartCard.cs)). Home's card reads the stores' counts only, never the merge. The freshness banner offers **Refresh** (download) for chats with new messages and **Recompute** (cached chunks) for chats summarized under other settings, those out of the list included; it is as current as the conversation list. The page re-reads summaries when a run ends, not during it.

| Tab | Shows | Defining rule |
|---|---|---|
| Overview | KPIs, Me vs my partners, a treemap of chats, my share of messages | Formats the result, computes nothing. The bars of Me vs my partners (`GlobalMeVsPartnersView.Profile`) are the table's rows that have a "×". The treemap holds every chat with messages, none folded. |
| Signals & changes | One card per signal kind, then What changed | Signals: see below. What changed ([`PeriodChanges`](../src/Domain/DataAnalysis/Global/PeriodChanges.cs)) sets the last 30, 90 or 365 statistics days up to the scope's last active day against as many before and lists, each chat once, up to 10 new chats, the 5 that grew and fell most (at least 20 messages in one window; a new chat is no growth) and those that joined or left the top 10. A window before that the history of the scope, or of one chat for its row, fills only in part gives no percent. |
| Chats (Comparison · Breakdown) | Compare chats and the table of every chat; ranked breakdown, attention Pareto, lifespans, in Groups the people the groups share | The Pareto ([`Pareto.FoldTail`](../src/Application/Models/Pareto.cs)) stacks the tail into one bar only past 40 chats: those past 95 % of the messages, or sooner where 40 bars do not reach it. The table sorts itself ([`ChatTableOrder`](../src/Application/Models/Global/ChatTableOrder.cs)), a "—" last in either direction. **Shared groups** counts the groups with summaries where the chat's partner wrote ([`GroupsInCommon`](../src/Domain/DataAnalysis/Global/GroupsInCommon.cs)). **People across groups** ([`SharedGroupPeople`](../src/Domain/DataAnalysis/Global/SharedGroupPeople.cs)) are the authors of at least two groups, bots left out where the source tells them; pairs of groups go by shared people before Jaccard. |
| Aggregates (Counts · Text · Media · Time) | Me / Partners / × / All, in Groups with the average other member; distributions, words, media, heatmaps | See Aggregates below. |
| Over time | Activity, chats per period (bars, stream or places), year over year | Month / Quarter / Year only. The stream stacks the top-K chats and Others, the places are among the top-K alone; a period of fewer than 50 messages in all chats has no places. Partial periods are judged against `GlobalAnalysisResult.Coverage`, never the clock. A silent year is a zero row, and a change from zero has no percent. |
| Relationships (Lifecycle · Leagues · Style & language) | Recency classes, circles, chat of the year; balance, initiative, burstiness and response leagues; style mirroring, vocabulary richness, language map | See Relationships below. |
| Records | Global highlights, each naming its chat | Nullable; ties by value → earlier date → (kind, id); an all-chats record held by one chat folds its pair. |

### Aggregates

- **Average other member** ([`AverageMember`](../src/Application/Models/Global/AverageMember.cs)): over the groups at the ranking floor where both sides wrote, each group's others divided by its members less one, added up. The first "×" sets my count in those groups against it; the second sets me against all the others together, which mostly says how many they are. A length is per message and distinct words do not divide among members, so they have only the second.
- **Quiet window** ([`OwnerQuietWindow`](../src/Domain/DataAnalysis/Global/OwnerQuietWindow.cs)): a night lies between two statistics days in a row that both hold the owner's messages in **private** chats — never groups, where one short message a day makes a day-long night. Its start, end, length and midpoint are each a median of its own, so the length need not span the two times.
- **My sticker packs** ([`OwnerStickerPacks`](../src/Domain/DataAnalysis/Global/OwnerStickerPacks.cs)) and **What I pass on** ([`ContentRoutes`](../src/Domain/DataAnalysis/Global/ContentRoutes.cs)) read both scopes whichever is shown. A summary keeps the owner's 50 most sent packs and 20 sources of its chat. A **route** is an item that came in one chat and the owner sent to another within 7 days, or a forward of a person's own message from the private chat with them, whenever it was sent.
- The rows of the hour and weekday heatmaps scale each to its own scope, and Groups has no row of All there, nearly all of which would be the other members. The weekday × hour map is all messages on one scale.
- Voice and video messages are rows of the calls-and-voice card alone, while Media's total still counts them.

### Relationships

- **Recency** and days quiet count statistics days from a chat's last day to the scope's last active day (`ChatComparisonRow.DaysQuiet`).
- **Circles** ([`OwnerCircles`](../src/Domain/DataAnalysis/Global/OwnerCircles.cs)) rank people by private-chat messages in the last 365 statistics days into Dunbar's layers of 5, 15, 50 and 150. The outer two are only counted, and moves are shown within the top 15 alone.
- **Leagues** skip non-human chats ([`NonHumanChats`](../src/Application/Models/Global/NonHumanChats.cs)) and chats under the league floor. The initiative league of Groups ranks only where I write first: the others are many people, whose first messages would rank every busy group near 100 %. Burstiness needs 1 000 messages, since a short chat's few busy days say little of its rhythm.
- **Vocabulary richness** ranks a side only from 5 000 of its words (`GlobalRelationshipsView.VocabularyMinWords`), so short chats do not take the top; the Chats column shows it from the 500 the measure needs.

In Groups, **Participants** counts all-time authors so "my rank of N" stays consistent; the Gini replaces balance; style mirroring and calls are absent.

## Deliberate rules

### What the source does not tell

The summaries keep their zeros (nothing stored changes); the tabs hide the Forwarded and Edited rows, the media size and the length of voice messages, the calls and the reactions by what the session's source tells (`GlobalAnalysisResult.Tells`), never by a zero in the data. A side whose answered calls kept no length (`ChatSummaryTotals.CallsDurationUnknown`: completed calls, none of them among `TimedCallsCount`) reads its call time as "—" with no "×", not "0s".

### Three ratio rules — do not unify

| Where | Zero or missing side | Format |
|---|---|---|
| `ParticipantRatio` (chat tables, Aggregates — in Groups against the average other member and against all the others) | "—" only when both are 0; one zero side still divides; a length of time that reads "<1s" or "<1m" gives "—" too | `NumberFormat.Times`; a tiny nonzero ratio reads "<0.01×" |
| Compare chats ([`ComparedChats`](../src/Application/Models/Global/ComparedChats.cs)) | "—" when either is 0 or missing, never "∞×" / "0.00×" | No decimals from 100×; a tiny nonzero ratio reads "<0.01×" |
| Me vs my partners (`GlobalMeVsPartnersView.Ratio`) | "—" as in Compare; a typical response that reads "<1s" or "<1m" gives "—" too | Two decimals throughout |

**Compare chats** holds 2–5 chats; its "×" column exists only between exactly two (from three on, each row's largest value is bold). It is computed from summaries on display and stores nothing. [`GlobalMeVsPartnersView`](../src/Application/Models/Global/GlobalMeVsPartnersView.cs) pools each side over all chats and divides afterwards; its medians take the typical chat.

### Signals

[`ChatSignals.Detect`](../src/Domain/DataAnalysis/Global/Signals/ChatSignals.cs) finds what is unusual for a chat right now — gone quiet, cooling down, record month, back after a pause, new in the top 10, streak, milestone — at most one per kind per chat; thresholds in `StatisticsConstants.Signals`.

- **Anchor:** the scope's last active day (`ChatSignals.AnchorDay`, the day of `CorpusEnd`), never the clock, so the same summaries give the same signals.
- **Never persisted:** recomputed on display; nothing of them is stored.
- **Exclusions** ([`GlobalSignalsView`](../src/Application/Models/Global/GlobalSignalsView.cs)): non-human chats and chats under the ranking floor get none and leave the top-10 ranking; chats with unsummarized new messages get none of their own but stay in that ranking as summarized, like every other number of the page.
- **List age:** while the list's fetch day (`ConversationsFetchedAtUtc`) is older than the anchor or unknown, quiet and cooling — which read missing messages as silence — are dropped for every chat and a chat-list refresh is offered. A provider without `LiveUpdates` (an import) has a list that cannot fall behind its own summaries, so this never applies there.
- **Steady habit:** a decline counts only against one — gone quiet needs a steady year, cooling down compares with the median month — so a burst or a long-faded chat never reads as a fresh change. A steady year has messages in at least 9 of its 12 months and none holding over a third of it; a younger chat is judged on its own months, from three, and under half a year of them one may hold up to half.

### Chat names

A summarized chat goes by its name in the session's conversation list, the stored one only while the list does not hold it ([`ListedChatNames`](../src/Application/Models/Global/ListedChatNames.cs), applied to every summary read for display): a rename alone summarizes no chat again. Chats that share a name are numbered from the busiest down, once per scope ([`GlobalChatNames`](../src/Application/Models/Global/GlobalChatNames.cs)), so a chat keeps its number on every card, those over both scopes included. The sources of What I pass on are not chats and get no number.

## Configuration

Settings → Statistics → Global ([`StatisticsSettings`](../src/Application/Models/StatisticsSettings.cs)). None is a summarization threshold, so none invalidates a summary.

| Setting | Default | Effect |
|---|---|---|
| `GlobalTopChats` | 10 (3–25) | Top-K before the "Others" fold. |
| `GlobalExcludeBots` | true | Bots start unchecked; an explicit pick is never overridden. |
| `GlobalMinMessagesPerChat` | 10 (0–1000) | Ranking floor: out of rankings, chat of the year and signals, still in every total; re-merges, never re-summarizes. |
| `GlobalMinMessagesPerLeague` | 100 (0–1000) | League floor (or the ranking floor if higher) for the Relationships leagues. |

Deliberately not settings: owner-only loading, the exact vocabulary merge and the summary schema.
