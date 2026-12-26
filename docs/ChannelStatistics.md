# Channel Statistics

Telegram broadcast channels have their own area: the Channels list (`/channels`) and a post-centric statistics page (`/channels/{id}/statistics`) over [`ChannelAnalysisResult`](../src/Domain/DataAnalysis/Channel/ChannelAnalysisResult.cs). Domain code is in `src/Domain/DataAnalysis/Channel`, UI in `src/Application/Pages/Channels` and `Pages/ChannelTabs`. Shared metric rules are in [`Statistics.md`](Statistics.md), chart and table rules in [`UI.md`](UI.md).

## How a channel differs from a dialog

A dialog is a conversation: N visible participants take turns, and its analytics are participant-centric. A channel has one publisher (maybe a few signed authors) and an invisible audience, so the unit of analysis is the **post** and its counters: views, forwards, reactions, comments. Discussion lives in a separate linked supergroup. Only broadcast channels are listed here; a supergroup, which Telegram also keeps as a channel, is a group.

## Why a channel is not a third DialogKind

A private chat is the N = 2 case of a group because both are conversations. A channel is not the N = 1 case: the participant axis disappears and a new one, per-post counters, appears. About two thirds of `DialogAnalysisResult` is conversation semantics (sessions, initiative, monologues, synchrony, reciprocity, questions, calls, interaction network, influence, roles, Gini), degenerate or misleading over a one-author corpus, so none of it is computed for a channel. `DialogKind` stays two-valued; `ChannelAnalysisResult` composes the reusable corpus modules with new post-centric ones and shares the provider and loading pipeline.

## Data available from the Telegram API

The app works at the **subscriber tier**: what any reader of the channel gets, through the same `messages.getHistory` as dialogs.

| Source | What it gives |
|---|---|
| Per post | `views`, `forwards`, comment count (`replies.replies`), per-emoji `reactions` (custom emoji, paid stars), `post_author` signature, `from_id` under profile signatures, album id, edit date, media, entities |
| Channel | title, username, subscriber count, linked discussion group, `broadcast` / `megagroup` / `signatures` flags |
| Discussion group | only the per-post comment count; its messages are never loaded |
| Not available | who viewed or when, subscriber list or history, reactor identities, link clicks, deleted posts |
| Admin tier | `stats.getBroadcastStats` (growth, time-resolved views): needs admin rights, not implemented |

**Counters are snapshots** of their download. [`RefreshPostCountersStep`](../src/Application/Workflows/Steps/RefreshPostCountersStep.cs) re-fetches views, forwards and comment counts of recent posts on every load (`messages.getMessagesViews`), bounded by the `CounterRefreshWindowDays` / `CounterRefreshMaxPosts` settings; the latter goes no higher than the posts Telegram answers for in a minute (`ProviderLimits.MessageCountersPerMinute`). It never fails or holds up a load, its own or the next chat's; "counters as of" is the last refresh that went through *whole*, or the first load where none has: a channel silent for longer than the window keeps the date of its download. Reactions are not refreshed (the API does not return them). Paid star reactions arrive as a plain star emoji and cannot be told apart.

**A provider without post counters** (an imported export) has no views, forwards, comments or subscribers: every KPI, card, column and ranking built on them is left out rather than shown as zero or a dash, the posts rank by reactions only, and each such tab says why in one line.

## Catalog by tab

Rate metrics (engagement and comment rate, engagement rate breakdown, virality, author rate) average only posts with at least `MinViewsForRateMetrics` views. Service records (the channel's creation, a new title or photo, a pin, a live stream starting or ending) are not posts and count nowhere; only the conversation panel shows them. An album is one post in every figure built on counters (sums, averages, rates, rankings, records, trends) and in the gaps between posts, with each counter's maximum ([`AlbumPost`](../src/Domain/DataAnalysis/Channel/AlbumPost.cs)); the number of posts, their lengths and edits count every message. A post without a counter is left out of that ranking, never ranked as zero.

| Tab | Defining rules |
|---|---|
| Overview | Engagement rate: mean of `(reactions + comments + forwards) / views` per post. Reach rate (ERR): mean views / *current* subscribers, over the last `ErrWindowPosts` posts and over all posts (reads low for a grown channel). Views distribution in x2 / x2.5 bands. |
| Posts | [`PostPerformanceStatistics`](../src/Domain/DataAnalysis/Channel/PostPerformanceStatistics.cs): top `TopPostsCount` by views, forwards, reactions, comments or virality (`forwards / views`, which that ranking shows beside the counters). |
| Engagement | [`EngagementStatistics`](../src/Domain/DataAnalysis/Channel/EngagementStatistics.cs): totals, per-emoji reactions (custom emoji folded into one), star reactions, comment rate, engagement rate breakdown (reacted, commented and forwarded shares that add up to the engagement rate). Comment metrics vanish when no post drew a comment. |
| Content | Reused media and words modules. [`ChannelSignature`](../src/Domain/DataAnalysis/Channel/ChannelSignature.cs): a line repeated in a set share of text posts is left out of words and emoji, not of hashtags or length; links by host leave out only the addresses repeated with it (in at least 10% of its posts, three or more), so a “Source” hiding another address each time counts. Mean views and engagement per composition category. |
| Time | Reused schedule modules. `PostTimingStatistics`: posts and their mean views per publish hour and per weekday (correlation, not cause; a mean over fewer than ten posts is a ring), gaps, longest silence. |
| Over time | [`ChannelTrendStatistics`](../src/Domain/DataAnalysis/Channel/ChannelTrendStatistics.cs) over the shared `PeriodBucketer`, not a fork of `TrendStatistics`. Counters credit the publish period; per-period sums equal the channel totals (tested). |
| Authors | Only when a post is signed. Attribution by `from_id`, else the `post_author` string (same names collide); unsigned posts fold into a "Channel" pseudo-author that never merges with a signature of that name. Without post counters the engagement column holds reactions alone and is named so. |
| Highlights | [`ChannelHighlights`](../src/Domain/DataAnalysis/Channel/ChannelHighlights.cs): new counter records (most viewed, forwarded, reacted, commented, longest post); time and word records reuse the dialog rules. |
| Post search | Dialog search and conversation panel. With two or more signed authors the forms can narrow the posts to some of them, told apart by the rule of Authors ([`PostAttribution`](../src/Domain/DataAnalysis/Channel/PostAttribution.cs)). |

**Comments** are counts only: the discussion supergroup has an unbounded roster, while group analytics stop at 100 participants. **Configuration**: `TopPostsCount`, `ErrWindowPosts`, `MinViewsForRateMetrics` are on `StatisticsConfiguration` (defaults and signature thresholds in `StatisticsConstants.Channel`) and recompute on save; the two counter-refresh settings only bound the next load.

## Code reuse

- **Loading** is reused nearly whole: `ConversationKind.Channel`, chunked cache with delta loading, scouting, list refresh; reactor and roster steps no-op. [`CalculateStatisticsStep`](../src/Application/Workflows/Steps/CalculateStatisticsStep.cs) builds the channel result.
- **Separate id namespace**: a basic group and a channel can share a raw id, so channels have their own LiteDB stores (`MessageCacheStores`), `AppState.Channels` (outside `AllConversations`), routes and a `channel/`-qualified residency key.
- **Message model**: the post fields (`Views`, `ForwardsCount`, `CommentsCount`, `PostAuthor`, …) are nullable, so dialog chunks need no schema bump.
- **Domain**: corpus modules (media, words, counts, dates, charts) are reused as-is; [`ChannelCorpusStatistics`](../src/Domain/DataAnalysis/Channel/ChannelCorpusStatistics.cs) holds the four the pages read, not the whole `UserMessagesStatistics` of a person, whose languages and writing style no channel page shows.
- **UI**: [`ChannelTabBase`](../src/Application/Pages/ChannelTabs/ChannelTabBase.cs) is a sibling of the participant-centric `StatisticsTabBase`. Posts get their own `PostBreakdownTable` (no member cascade or "Others" fold); authors reuse `GroupBreakdownTable`.

## Out of scope

Admin-tier statistics, the discussion group's comments, channel stories.
