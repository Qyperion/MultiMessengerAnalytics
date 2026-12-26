# Group Statistics Reference

How a conversation with more than two participants is analyzed and shown. The shared foundation (the `DialogKind` axis, the tab tree, the `DialogAnalysisResult` model, configuration, the period slice) is in [`Statistics.md`](Statistics.md); what each shared statistic means is in [`DialogStatistics.md`](DialogStatistics.md); controls and chart rules are in [`UI.md`](UI.md).

## The group axis

- A private chat is the N = 2 case of the same pipeline and aggregate. **The group path must never regress N = 2**: every group branch falls back to the two-user rendering, and characterization snapshots pin it.
- The UI reads the axis through `DialogStatsComponent.IsGroup` (header, tab visibility) and [`StatisticsTabBase.IsGroup`](../src/Application/Pages/StatisticTabs/StatisticsTabBase.cs) (per-tab branch). `ParticipantNoun` says "User" in a private chat, "Member" in a group.
- Scope is ≤ 100 participants (`ProviderLimits.MaxGroupMembers`), whatever the messenger calls the group: a small Telegram supergroup is a group like any other. Broadcast channels have their own aggregate ([`ChannelStatistics.md`](ChannelStatistics.md)).

## Two tab-reuse patterns

1. **Branch internally on `IsGroup`** when the private view still makes sense: one component for everyone, a ranked breakdown for a group. Canonical: [`CountStatisticsTab`](../src/Application/Pages/StatisticTabs/CountStatisticsTab.razor.cs).
2. **Group-only tab gated by visibility** when the tab is meaningless for N = 2: registered for everyone, filtered by `IsTabVisible` in [`DialogStatTabs`](../src/Application/Pages/Dialogs/DialogStatTabs.cs). `VisibleStatTabs` filters every level, so a hidden sub-tab is gone from the strip, the `sub=` address and cross-tab links alike.

| Gated tab / sub-tab | Shown when |
|---|---|
| Members, Interactions, Influence, Conversations → Companions | Group |
| Interactions → Mentions / Invites | A mention resolves to a member / the roster names an inviter |
| Interactions → Reactions | `MinAttributedReactionsForSubTab` attributed reactions |
| Questions, Voice/video, Forwards, Engagement → Reactions / Replies, Calls | The data exists (a chat with a person always keeps them; Replies also while two members wrote) |

Gating reads the whole history, so a period without the data keeps the sub-tab with empty states.

## Presentation primitives

A group is shown as **ranked "top-K + Others", never a column or series per user**. The primitives live in [`GroupPresentationContext`](../src/Application/Models/GroupPresentationContext.cs), memoized per `Statistics` and top-K and exposed through `StatisticsTabBase`, so a tab supplies only a metric and its columns.

| Primitive | Role |
|---|---|
| `BuildBreakdown` | Ranks members by a metric, keeps top-K, folds the rest into an expandable "Others (n)" row. Drops a column blank for every member. |
| [`GroupBreakdownTable`](../src/Application/Components/Visual/GroupBreakdownTable.razor) | Renders it and sorts itself; "Others" stays last and holds no place in the ranking. `BreakdownColumn.Sum` totals into "Others"; `PerMember` (shares, rates) and `PerMemberCount` (days, sessions, people or words members share, which a sum would count once per member) show "—" there. |
| `RankedMembers` | Message-count ranking with shares of authored messages (leaderboard, roster). |
| `SplitTopK` | The cut every fold makes, of members, chats or extensions: the top-K and the rest. A rest of one stays in the top, so no row or series reads "Others (1)". |
| `SeriesMembers` / `TailUserIds` | The busiest, each a series / the tail folded beside them (empty for N = 2). |
| `TopMembersByMessages` | The top-K busiest, for a chart that leaves the rest out. |
| `SelectGroupSeries` | "All" + top-K series; the tail leaves the legend, its volume stays in "All". |
| `GetUserColorMap` | Member → color: the `TopColorCount` busiest vivid, the rest `Others`; N = 2 keeps `Primary`/`Secondary`. Shown once as `MemberColorLegend`, cascaded as `MemberColors`. |

- **Palette**: [`UserColorsPalette`](../src/Application/Styling/UserColorsPalette.cs). A member drawn on their own outside the colored roster gets a muted `OutsideLegend` shade, never the "Others" grey.
- **Top-K** = `StatisticsSettings.GroupTopMembers` (default `DefaultTopK`, clamped 3–25), read as `StatisticsTabBase.TopK`. Presentation-only: not mapped into `StatisticsConfiguration`, so changing it never recomputes. It may exceed `TopColorCount`; such rows stay distinct without a vivid color.
- **Find member** (`HighlightedMemberId`) tints the member in breakdowns (expanding "Others"), `MemberMatrix` and long tables, and Synchrony draws them beside the busiest.
- **Header**: group name, then member count · active window · id. Members are the roster's, with the authors beside them when the two differ; without a roster it counts authors and labels them so.

## Shared tabs in a group

Same data as a private chat; only the rendering changes.

| Tab | Group rendering |
|---|---|
| Overview | Group Key takeaways, "You in this group", top-contributors breakdown, member leaderboard |
| Media, Word comparison, Writing analysis, Voice/video, Forwards, Calls, Reactions, Replies, Edits | `GroupBreakdownTable` ranked by the tab's magnitude; Calls adds group calls by starter |
| Engagement → Replies | + Fastest responders: members with at least 5 answered turns ranked by median turn gap; “Others” sums only the turns, as medians, shares and percentiles do not merge |
| Media → Media statistics | Stickers: the whole chat's favorite packs beside the owner's own; Sent through bots and Commands get a card each, where a private chat has two rows of its media table |
| Text → Words | Emoji variety and Text smileys as ranked breakdowns under the whole chat's numbers; the yearly share as a line for each of the table's first five members that have one |
| Text → Writing analysis | Formatting: members ranked by their messages with formatting, each kind as a count — a share of one member's handful would say little |
| Text → Word comparison | + Signature words and Catchphrases of the top-K members by messages |
| Text → Style fingerprint | Top-K members; most similar pairs ranked, not an N×N table; `StyleSimilarity`'s floor on both sides; from three members every dimension on parallel axes in its own units, the leader-relative radar second |
| Text → Questions | "Answered" = a later reply from another author, no time window; private keeps the window approximation |
| Trends, Time → Date | "All" + top-K series. Trends → Volume draws "All" as columns on an axis of its own, so the total does not flatten the members' lines, and adds Group liveliness, places per period (`PeriodRanks`, none in a period of fewer than 50 group messages) and a race of running totals (`MemberRace`); its step limit counts the points of every line, so a group loses Day sooner than a private chat. Trends → Style & content draws a member's point only from 10 of their own text messages in the period |
| Conversations → Sessions, Initiative, Monologues; Time → Day starters / enders | Top-K + Others breakdowns |
| Conversations → Killers & revivers | The table lists every member; the bars, and the Sankey they swap with, the top-K by pauses they closed or reopened |
| Trends → Eras | The whole group's measures: messages and members writing a week, the median answer, the length; no one member's share, also in a group where two people write |
| Conversations → Follow-ups | Rows only for members with a follow-up or a return; the yearly share is one “All members” bar over every member's turns |
| Conversations → Synchrony | `MeanPairwiseSyncScore`, the mean over all pairs (a minimum would collapse as N grows); the hourly overlay shows "All" + `OverlayTopK` as shares of own messages |
| Conversations → Balance | Contribution evenness (same total-variation formula) + `ParticipationConcentration`; both "—" where one member alone wrote |
| Members → Roster | Lifelines (`MemberLifelines`: first to last message day, its strength the share of those days written on), then month-by-month strips (`ActivityStrips`) and the table |
| Highlights | + Most active member, Liveliest day, the `GroupRecords` grid |

- **Key takeaways** — the private card's floors and derive-on-display rule with a group sentence set: who writes, who draws response, when, what changed. [`KeyTakeaways`](../src/Domain/DataAnalysis/Modules/Takeaways/KeyTakeaways.cs) branches on `DialogKind.Group`, `TakeawayWriter` words it; member sentences need `MinAuthorsForMemberTakeaways` authors.
- **You in this group** — the owner's messages, rank, replies sent/received and median response over the shown statistics, derived by `OwnerInGroup`; hidden below `OwnerInGroup.MinMessages`, in a private chat and in a Pairs slice.

## Group-native modules

Properties of `DialogAnalysisResult` under `src/Domain/DataAnalysis/Modules/`, computed for every dialog and purely additive: for N = 2 they degenerate and are not shown. Wave one is self-contained; wave two (`SessionCoAttendance`, `Influence`, `NetworkStructure`, `MemberDynamics`, `GroupRecords`) reads wave one; `MemberRoles` runs after both. Thresholds: [`StatisticsConstants`](../src/Domain/DataAnalysis/StatisticsConstants.cs), `StatisticsDisplayConstants`.

| Module | What it measures and its defining rule | Tab |
|---|---|---|
| `InteractionNetwork` | Directed reply, mention and reaction edges weighted by count; self-edges and non-participants dropped. A member matrix shows the top-K members, but a row's total counts the member's edges to everyone; Mentions by member ranks by mentions sent plus received. | Interactions → Network, Mentions, Reactions |
| `Influence` | Engagement received: reactions on own messages + replies received, ranked by that then reach. Reach = distinct others on inbound reply and mention edges. Per 100 messages — and so the most efficient member — only from `MinMessagesForEngagementRate` (50, the floor of a text habit's share) messages. | Influence → Ranking |
| `InfluenceTimeline` | Received engagement per member per month/quarter/year; replies dated at the reply, reactions at the message (no reaction timestamp exists); its table adds only each member's best period, as Ranking already has the counts. | Influence → Trends |
| `Membership` | Join / leave / rename timeline from service messages; ids only, the UI names them (`RosterNames`). | Members → Roster |
| `InviteGraph` | Who invited whom, top inviters, longest chain, from roster inviter links; current state, so leavers take their edges. | Interactions → Invites |
| `MemberDynamics` | Growth curve, newcomer integration, activity recency. | Members → Dynamics |
| `SessionCoAttendance` | Each session credits every unordered pair of its distinct speakers once, replies or not. | Conversations → Companions |
| `ActiveAuthors` | Distinct authors per period (days by the day boundary), empty periods kept; its day peak *is* `Highlights.LiveliestDay`. | Trends → Volume |
| `NetworkStructure` | On the undirected reply graph: Clauset–Newman–Moore communities, each with its replies inside and those with other members (the latter may be more: a community beats chance, not the rest of the group), pair reciprocity min ÷ max, unweighted Brandes betweenness. | Interactions → Communities |
| `ParticipationConcentration` | Gini of authors' message counts; the tab draws the counts as a Pareto chart of every poster, with how many of them write 80%. | Conversations → Balance |
| `MemberRoles` | Up to two priority-ordered badges (Starter, Responder, Broadcaster, Connector, Companion) read off other modules. | Members → Roster |
| `GroupRecords` | Seven nullable superlatives, apart from the private `HighlightsStatistics`. | Highlights |

### Rules worth knowing

- **Mentions** resolve entity-first: `MentionName` by user id (handle-less users too), `Mention` by handle, else `MentionParser`. Unresolved handles go to `UnresolvedMentions`, never dropped silently. A forward's mentions are its author's, so they count for no one.
- **Reach never counts reactions**, even with known reactors; that signal is `TopFans` and Interactions → Reactions.
- **Conservation**: `Influence.TotalReceivedReplies` = `InteractionNetwork.TotalReplyInteractions`; any `InfluenceTimeline` grouping sums to the `Influence` totals.
- **Rising / Cooling** (`EngagementMovers`) compare the chat's last two whole periods, the same for every member, skipping every period still running (two in the small hours of a new month) and a partial first one (`PartialPeriods`).
- **Growth** is net change *relative to the first recorded event*, not a member count: the roster before it is unknowable. Joins and leaves recorded count people, as the curve does: an event adding two counts two.
- **Newcomers**: one row per join event × member, plus a gap-fill row for a roster join date the timeline lacks; a period slice takes only the joins of its own days, the roster's too, so whoever joined before it is no newcomer of it; a member counts when they wrote or are in the roster, so one who joined and never posted stays a row; "got a reply" needs another author. Those the group's creation names are no newcomers. A join older than the loaded history has no time to the first message, and the summary leaves it out; the summary counts each person once, by their earliest join (`NewcomerCounts`), while the rows stay one per join.
- **Recency** (Active / Fading / Dormant) and days quiet count statistics days to the day of the group's last message, never the clock; silent members are the roster's current members alone (its users also name inviters who left), and an author outside them is Left, whatever their quiet.
- **Group records**: fastest replier (median of the replies to others), most replied-to message, longest thread, most mentioned, biggest session by distinct speakers, early bird / night owl (mean time since the day start, as the day starters' times — `DayBoundary.MeanTimeOfDay` — at least two qualifiers).
- **Roles** are conservative heuristics with constant thresholds; no composite "health score" by design.
- **Group calls** ([`GroupCallRecord`](../src/Domain/DataAnalysis/Modules/Media/GroupCallRecord.cs)): where the start and the end are two messages (Telegram), a call is its start's — dated and credited to whoever started it — and the next end gives its length, paired over the whole chat so a member's calls are those they started; a start with no end is still a call, and one longer than a day (`Calls.GroupCallLeftOpenAfter`, a voice chat left open) counts but stays out of the total and average.

## Roster and reactor identity

- **Roster**: `IDataProvider.GetChatRoster` returns accounts plus participants (join date, inviter, rank), refreshed every load, never cached, exposed as `DialogAnalysisResult.Roster`. The participant list is *current state*, the service timeline *history*. A refused list degrades to names only. An author it lacks is asked for by their newest message where the provider can (`ProviderCapabilities.AuthorLookup`): named, they join the chat's users but never the roster, so they stay out of its counts. So is one whom only a service line names — who joined, was removed or pinned, and wrote nothing —, and their name serves those lines alone (`DialogResidency.GetNamedPeople`); a Global run does not ask for them. The list with its ranks (`SourceData.Roster`) and the join date and inviter of every member (`SourceData.RosterJoins`) are two kinds: a Signal group lists its members and ranks, but dates only the joins its history shows.
- **Reactor identity**: `Reaction.ReactorUserIds` is partial; `Count` stays authoritative. The Telegram mapping harvests the inline recent reactors on every load for free and marks a provably complete message `ReactorsFetched`. The opt-in `UserSettings.FetchReactionIdentities` runs [`FetchReactionIdentitiesStep`](../src/Application/Workflows/Steps/FetchReactionIdentitiesStep.cs) (groups only) for the rest, capped per load; the persisted marker makes a reload call nothing. Consumers report coverage and degrade to count-only output.
- **Without a member list** (an imported export) the roster is only who wrote or acted: the header counts authors, no one is called silent, and a join or removal whose member the export names but cannot match reads "Someone" — never the actor's own.

## Presentation-only sub-tabs

- **Members → Profile** — a picker over *all* members, the escape hatch from the fold, re-reading the computed analysis; the member is in the address (`member=`).
- **Interactions → Pairs** — [`PairSliceService`](../src/Application/Services/Statistics/PairSliceService.cs) filters the corpus to two members, re-analyzes it as `DialogKind.Private` and feeds the unchanged private tabs (cancellable, small LRU). A reply counts there only when it answers the other member (`PairMessages`, the shared reply rule): one to anyone else, to oneself or to a message the history lacks is a plain message, so every reply figure of the slice stands on the group's reply edges between the two.
- **Interactions → Reactions** — who reacts to whom, top fans, reciprocity, givers with given ÷ received (both attributed; "—" for a member no one reacted to) and the reactions each gives most; attributed reactions only, under a coverage banner. Engagement → Reactions of a group shows no given card of its own.

## Without reply links or member events

Without reply links Interactions → Network and Communities are not offered, and the reply counts, reach, the reply-based records, the group's "answered" and the Responder, Broadcaster and Connector roles are left out: with no links "no replies" would read as a fact. Influence then ranks by reactions alone, and without reactions by replies alone; without either it is not offered, nor is Interactions → Reactions without reactions. Without member events the membership chart and timeline go; newcomers stay while a join is still known from the member list.

## Invariants

- Deterministic: ordinal id tie-breaks, corpus end instead of the clock.
- A period keeps the history's members, colors and header count; the roster is today's, so "silent" in a period means posted nothing in it.
- Nothing group-specific is persisted.
- `GroupCharacterizationSnapshotTests` (N = 10 / 30 / 50) pin the output.
