# Dialog Statistics — Reference

What each statistic of a conversation measures and the rule that defines it, as shown on a private chat's page (`/dialogs/{DialogId}/statistics`). The meanings are the same for a group, which only presents them as rankings ([`GroupStatistics.md`](GroupStatistics.md)). The model, configuration, period slice and display conventions are in [`Statistics.md`](Statistics.md).

Thresholds named below are defaults: the configurable ones come from `StatisticsConfiguration`, the fixed floors from [`StatisticsConstants`](../src/Domain/DataAnalysis/StatisticsConstants.cs). Module sources live under [`src/Domain/DataAnalysis/Modules/`](../src/Domain/DataAnalysis/Modules/), one folder per area.

## Saved Messages

The chat with oneself ([`SavedMessages`](../src/Application/Models/SavedMessages.cs): the private dialog whose id is the owner's) has one person in it. It goes by the name its messenger gives it (`ProviderProfile.OwnChatName`, "Saved Messages" unless the provider says otherwise) and its page leaves out everything that weighs one side against the other: Calls, Word comparison, Style fingerprint, Day starters / enders, Trends → Relationship, Initiative, Killers & revivers, Monologues, Follow-ups, Synchrony, Balance, the "All" column, the share pies, Replies' response time between turns, the answers to its questions, the share of monologues over time, a table of each person under tiles of the same figures (Questions, Forwards, Replies, Edits) and Year Wrapped; like a bot's, its Questions, Voice/video, Forwards, Reactions and Replies appear only with data.

A chat with a bot (`DialogAnalysisResult.IsBotDialog`) leaves out the conversation dynamics — Conversations, Day starters / enders and Trends → Relationship, and in its Year Wrapped the “Who leads” and “Good morning” slides — and Calls ([`DialogStatTabs`](../src/Application/Pages/Dialogs/DialogStatTabs.cs)): a bot answers on demand, so who opens a day or carries the talk says nothing about it.

## Dialog-level modules

The top-level properties of `DialogAnalysisResult` besides the model fields.

### Conversations

| Module | Measures — defining rule |
|---|---|
| `SessionStatistics` | A **session** ends at a gap ≥ `SessionPauseThreshold` (1 h) between messages with an author; its starter wrote the first, its closer the last. A line with no author (a join, a rename, a pin) neither breaks a pause nor starts, extends or makes up a session. Counts, average and median length and duration. Messages per hour need a session of at least a minute. |
| `InitiativeStatistics` | An **initiative** is the first message with an author and every one after a silence ≥ `InitiativeGapThreshold` (6 h) since the previous one with an author, credited to its author; a line with no author neither breaks a silence nor starts a conversation. |
| `ConversationFlow` | At each boundary between sessions the earlier session's closer is the **killer**, the next one's starter the **reviver**; `NetReviverScore = revivals − kills`. |
| `MonologueStatistics` | A **monologue** is a run of ≥ `MonologueMinLength` (3) consecutive messages by one author, whatever the timing; service messages do not break a run. |
| `FollowUps` | A **follow-up** is a message ≥ `FollowUps.MinGap` (1 h) after the author's own previous one on the same statistics day, nobody writing between; with at least `SilenceMinDays` (3) statistics days without a message between the two it is a **return after a silence**, its days counted as the dates count a silence and shown from the first day without a message. Per person: turns holding a follow-up, the median pause before one, the most in one turn; per clock year the share of a person's turns holding one, none under `MinTurnsPerYear` (30) turns, a turn counted in the year of its first message. |
| `RapidFireMessaging` | A **burst** is a chain inside one author's run of ≥ 3 text messages, each ≤ 45 s after the previous, with a median of ≤ 4 words a message; the metric is the share of a user's text messages inside bursts. |
| `ResponseLatency` | Inside a session, each change of author credits the responder with the gap from the previous message (from the last of a same-author run). Median, mean, fastest, the 90th percentile (nearest rank: the ⌈0.9·n⌉-th gap ascending) and the shares within 5, 15 and 30 min (a gap of exactly the mark is within it) are null below 5 turns. |
| `ActivitySynchrony` | Each user's 24 clock hours as a share of their own messages; the **sync score** is the sum over hours of the smallest share (0–1). |
| `Reciprocity` | Each user's share of attributable messages; **balance score** = 1 − normalized total variation from an even split (two users: 1 − \|a − b\|). Most and least even year only among years of ≥ 100 messages. |
| `Questions` | A **question** is a non-forwarded message with an author containing "?" (`MessageTextRules.IsQuestion`). Answered two ways: the next message with an author is another author's within the session pause of the question, a line with no author between them skipped; or another author replies to it, with no window. |
| `DailyOpenerStatistics` | For each statistics day the first author **opens** it, the last **closes** it. A person's average first and last times are means over the days they opened or closed, not over every day they wrote, of the time since the day started (`DayBoundary.MeanTimeOfDay`, as Early bird / Night owl), so 02:00 is late. |
| `RhythmStatistics` | **Burstiness within a day**: the burstiness of the pauses whose two messages fall on one statistics day, corrected for a short series (Kim & Jo 2016; −1 an even rhythm, 0 random, +1 runs of messages with long quiet stretches between them), null under 50 such pauses; it reads fairly even below 0.45, in bursts up to 0.65 and in sharp bursts above (`RhythmStatistics.BandOf`). **Days with messages**: the statistics days with a message out of those from the first to the last. A **long break** is ≥ 30 statistics days without a message between two days with one. A member's figures come from their own messages. |

Deliberate choices:

- The session pause and the initiative gap differ on purpose: one conversation holds many sessions but one initiative. Killers & revivers, response latency, session trends, the longest session and the questions' answer window all follow the session pause.
- Response latency leaves out gaps across sessions — an answer the next morning is initiative, not answering speed — so it has no share within an hour: under the default 1-h pause it would always read 100 %. It complements `ReplyStatistics`, which private chats rarely fill.
- A private chat shows the time-window "answered", a group the reply-based one: in a group the next message is often from another thread.
- Rapid-fire is time density, monologues are turn-taking; a slow run of many messages is a monologue but no burst.
- A follow-up stops at the day boundary: writing again the next morning, or with fewer than three silent days between, is neither a follow-up nor a return — the night's pause is not waiting for an answer.
- Rhythm keeps the nights and long silences out of burstiness: with them every chat reads near +1. How the days spread is told instead by days with messages and long breaks, plain counts rather than a correlation of pauses, which read about 0 for every chat.

### Time and trends

| Module | Measures — defining rule |
|---|---|
| `YearOverYear` | Messages per calendar month and year; a year without messages is a row of zeros, not a gap. A change from a zero year has no percentage. |
| `TrendStatistics` | Drift over Month / Quarter / Year (deliberately coarser than the activity charts): per-period style metrics, message composition, sessions, balance, initiative, reply times, top word and emoji, and year × hour / year × weekday counts. |
| `ChartStatistics` | Message-length distribution in up to 25 buckets cut at the corpus's quantiles, none narrower than the one before it (`MessageLengthBuckets.EqualFrequencyRanges`, shared with Global), word-length distribution (1–19 chars), and activity per Day … Year. Distribution shares round independently to two decimal places. |
| `Eras` | The history week by week (from Monday, on the clock), cut where its measures change level and stay there: an exact PELT search over each measure's weekly values in units of its week-to-week noise, a change priced at ×4, ×2 or ×1 the BIC price (Fewer eras, Balanced, More eras), an era at least 8 weeks. Measures: messages a week, the median answer within a session, chars per text message, plus the first participant's share of the messages and of the restarts (`InitiativeEvents`) in a chat of two; a week under a measure's floor is a gap, not a zero. “What changed” names at most two measures past their thresholds (`EraDetector.IsWorthNaming`), a fall into silence or a return from it alone. Thresholds: `StatisticsConstants.Eras`; wording: `EraWriter`. |

- Every message falls into exactly one **composition** category by a fixed priority: call → voice/video → media → forwarded → link → emoji-only → micro → long → text → service.
- A trend period without the messages a metric needs is `null` — a gap in the chart, never 0. Empty periods are kept in every sequence; period medians are null below 3 sessions or replies.
- A period's **vocabulary richness** is the same windowed measure as a person's (Per-user statistics): a quiet month does not read richer than a busy one.
- Trends recompute balance, initiative and reply times per period on purpose: they answer "how did it change", while `Reciprocity`, `InitiativeStatistics` and `ReplyStatistics` answer "overall".
- Activity series are dense (empty buckets are 0). Two users never share a series name ([`UniqueDisplayNames`](../src/Domain/DataAnalysis/Core/UniqueDisplayNames.cs) numbers a repeated one).
- An era between two others shorter than 13 weeks does not stand alone (`EraDetector.WithoutShortEras`): between eras of one level the three fold into one, so a holiday dip is no era; between eras that differ the stretch is cut once more where that costs least.
- Eras count only the whole weeks of the shown days (`CoveredDays`): a first week begun partway and the week still running are left out, and the silence from the last message up to today — for an imported export, the day its data ends — is part of the history; without a message in any whole week there are no eras. Nothing is stored: the cut is computed on display for the chosen sensitivity, and no forecast is drawn.

### Text

Thresholds of [`SignatureWordsStatistics`](../src/Domain/DataAnalysis/Modules/Text/SignatureWordsStatistics.cs) are `StatisticsConstants.SignatureWords`.

| Module | Measures — defining rule |
|---|---|
| `SignatureWords` — words | Per participant against everyone else in the chat, the "Fightin' Words" z-score (Monroe, Colaresi and Quinn, 2008) with a prior of strength 1 000 spread like the chat's own words; a word needs ≥ 3 letters, ≥ 5 uses and a score above 2, and the top 10 stay. Left out: the analysis's common words and numbers, the parts of each participant's first name, last name and username, and the parts of every username mentioned in the chat (an `@handle` in a text or a mention entity), all split as words are. A chat with one writer has none. |
| `SignatureWords` — catchphrases | A participant's text messages of ≥ 2 words with a space between them (“о_о” is one) sent ≥ 3 times, compared lower-cased with spaces collapsed, letters stretched past two cut and closing punctuation and bracket smileys (`.,!?…;:()`, spaces between them too) dropped; shown in the most used spelling, top 10. Never a phrase: a forward, a message sent through an inline bot (`Message.ViaBotId` — bank receipts), a bare e-mail address, a bare link (words are read with links stripped). |

- Only names and usernames are filtered out of signature words: code, passwords and the names of people outside the chat stay on purpose.

### Records and forwards

| Module | Measures — defining rule |
|---|---|
| `Highlights` | The chat's records: first message, biggest day (by statistics day), busiest hour and weekday, longest session, monologue, streak, silence, longest message, top word and emoji, longest one-to-one call, most-reacted message, most follow-ups in one turn; for groups also most active member and liveliest day (most distinct authors). |
| [`OnThisDay`](../src/Domain/DataAnalysis/Modules/Highlights/OnThisDay.cs) | One calendar day in every year before the analysis's last active day, by statistics day. Read on display, a period slice from the whole history. Identical short messages in a row are one line: a roll call of "+" says no more than one of them. |
| `Pins` | Pins as the chat's service lines tell them: their count and the latest. The pinned flag alone is no pin — it says nothing of when or by whom. |
| `ServiceEvents` | Service lines by kind, other than member events, renames, calls, invites to group calls and pins, which have their own places. A message its author deleted for everyone is one where an export keeps its trace; one an admin deleted is left out. |
| `GroupCallInvites` | Invitations into a running group call by who sent them, from service lines. |
| `Polls` | Polls asked in the chat, with their votes as of loading; a forwarded poll is not the chat's. **Turnout** is the voters per person who wrote in the chat over the whole history — deliberately not per member of the list, which is today's: a poll of a time when the group was larger would read above 100 %. **Agreement** is the share of a poll's voters who chose its leading option, not the leader's share of all votes, which a poll of several answers would pull down. |
| `Forwards` | Provenance of forwarded messages: top sources (one per account where the forward names one, member or not; nameless origins fold into one hidden bucket), age (`Date − OriginalDate` in within-a-day (under 24 h) / week / month / older; a negative age is clock skew, clamped to 0 and counted) and content mix. Sources need `ForwardSources` and ages `ForwardDates`: WhatsApp Web marks a forward with neither. |

- **Groups in common** (Overview of a private chat, [`GroupsInCommon`](../src/Domain/DataAnalysis/Global/GroupsInCommon.cs)) is not a module: the groups where the partner wrote, from the persisted Global summaries of the whole groups, not the analysis's slice; absent without group summaries, for Saved Messages and for a pair of group members.
- Highlights mostly repackage other modules. Records that may be missing are null by design and each card checks for it; the top word and emoji count exactly as Text → Words does, so they agree with it. A message record's tie goes to the earlier message, then to the ordinally first id ([`TopMessage`](../src/Domain/DataAnalysis/Core/TopMessage.cs), the channel's post records too); a member record's to the ordinally first member id.

### Group-native modules

`InteractionNetwork`, `NetworkStructure`, `Influence`, `InfluenceTimeline`, `Membership`, `MemberDynamics`, `Roster` + `InviteGraph`, `MemberRoles`, `ParticipationConcentration`, `SessionCoAttendance`, `ActiveAuthors` and `GroupRecords` exist for every dialog but say something only for a group; a private chat's page hides them. See [`GroupStatistics.md`](GroupStatistics.md).

## Per-user statistics

Each `UserMessagesStatistics` — every participant and the "All" aggregate — holds these. A shared `MessagesCache` per scope parses text, words and links once.

| Property | Measures — defining rule |
|---|---|
| `CountStatistics` | Messages (forwards and calls included), text messages, lines, words, characters; mode, median and mean length of a text message (characters ÷ text messages) and of a word; distinct words; micro (< 5 chars) and long (≥ 200) shares of text messages; effort index `0.5·min(mean length / 250, 1) + 0.5·long share`. A side with no text message has no message length or effort index, and one with no word no word length: "—", never 0. |
| `TopCountStatistics` | The same counts over a user's 10, 50, 250 and 1 000 longest messages. |
| `MediaStatistics` | Per-type media counts, total size (`ByteSize`), audio duration, the extensions of files (a sticker, a voice message or a video has a file name too, but is no file), albums, dice rolls, links by site. |
| `BotUsage` | Messages a user wrote through an inline bot (`InlineBots`), by bot, and the bot commands the user typed (`TextEntities`), lower-cased, `/start@some_bot` counting as `/start`. Forwards count for neither. |
| `Stickers` | Stickers a user sent whose id the source tells (`StickerPacks`): the five most sent packs, each under its own most sent sticker as the cover, and the five most sent stickers. A forwarded sticker was picked by someone else and is not counted. Pictures and pack titles are asked for only where the provider lists `StickerPictures`, once each ([`StickerArt`](../src/Application/Services/StickerArt.cs)); elsewhere a sticker is its emoji. |
| `WordsStatistics` | Top 1 000 words, emoji and symbols — graphemes that are no letter, digit or emoji, so a combining mark goes with its letter and an emoji is never also a symbol; top hashtags (digit-only tags rejected); totals before the cut. A word counts as one side's own (`ExclusiveWords`) only if no other side used it at all, below its top 1 000 too. |
| `EmojiVariety` | The emoji of a user's text: uses, different ones, the effective number exp(H) of their Shannon entropy and the share of the five most used. The last two need 30 emoji — below that a person shows "—", and a chat whose every emoji together is fewer has no card. Reactions are deliberately left out: a few repeated marks would describe the reactions, not the writing. |
| `TextSmileys` | Text messages holding a smiley typed as text: a Western one (`:)`, `xD`, `^^`) standing as a word of its own, or a run of brackets at the start of the message, after a space, a letter, "?" or "!" — not after a digit ("1) 2)" numbers a list) and not one that closes a bracket opened earlier. Forms fold: `:-)` and `:)))` count as `:)`, `)))` as `)`. A share needs 50 text messages under it. |
| `Formatting` | Text messages that carry each kind of formatting the source tells: bold, italic, underline, strikethrough, spoiler, code, quote, text link, custom emoji. A message counts once per kind however many of its fragments carry it. A WhatsApp phone export leaves the marks in the text (`*bold*`), and they are read by WhatsApp's own rules; Web takes them out, so its chats do not tell formatting. A share needs 50 text messages under it, a person's line over the years 5 formatted ones too. |
| `DateStatistics` | First and last message, communication duration and days with and without messages (statistics days), clock hour / weekday buckets, longest streak and silence, top runs (the page shows the 5 or 10 longest, on a timeline or in tables), current streak. |
| `WritingAnalysis.MessagesPattern` | Upper-case ratios (all letters, first of a message, first of a sentence), sentences (split on `.!?`, pieces ≥ 4 chars), commas, last visible characters (the last grapheme once direction and joiner marks and emoji variation selectors are skipped; every emoji is one ending), punctuation fingerprint and repeats (`...`, `!!!`, `???`, `?!`), **shouting** (≥ 5 chars, over half the letters upper case), **stretching** (a letter three times in a row). The shares per message are of the messages with text besides links. A share or mean with nothing under it — no text, no sentence, no letter — is "—", never 0; the counts stay 0. |
| `WritingAnalysis.LanguageStatistics` | CLD3 language shares of a user's own text, in chunks of ≤ 512 UTF-8 bytes in multi-language mode (a longer message is a chunk of its own, which CLD3 reads in snippets); spans under 16 bytes are skipped. |
| `CallStatistics` | One-to-one audio and video calls: completed / missed / declined, durations over completed calls whose length is known (`TimedCallsCount`), length buckets, calls per month ("All" only), and the calls themselves (`Calls`: message, moment, caller, type, outcome, length). A group's calls are counted apart. |
| `ReplyStatistics` | A **reply** has a `ReplyToMessageId`; its original is the earliest message of that id, for every figure built on replies (`ReplyGraph`: an import may repeat an id); response time is reply − original, positive gaps only, credited to whoever wrote the reply. Reply chains (≥ 2 messages) are whole-dialog only. |
| `EditStatistics` | Edited messages (`EditDate` set) and time to edit; quick under 1 min, late from 60 min. Telegram keeps only the last edit time; a source without `EditDates` (a WhatsApp phone export marks an edit with no date) keeps the counts and leaves the times out. |
| `VoiceMessageAnalysis` | Voice and round video messages: counts, sizes, durations and the share with a known duration. |
| `ReactionStatistics` | Reactions a user's messages **received** (from anyone): coverage, average per reacted message, top reactions, by message type, by kind and by calendar year. Kinds are split into shares from `MinReactionsForKindShares` (20) reactions, fewer are only counted. A kind comes from [`ReactionKinds`](../src/Domain/DataAnalysis/Modules/Engagement/ReactionKinds.cs), Other for an emoji no list names, Custom for a custom one. In a private chat the kinds show only what each side received: one side's given is the other side's received. |
| `StylometricFingerprint` | Eight style dimensions — message and sentence length, upper case, commas, vocabulary richness, emoji messages, multi-punctuation, shouting. A side with fewer than `TextHabits.MinTextMessagesForShare` (50) text messages has no value on any of them, and text without a letter no upper case. A dimension neither of two people uses is "—", not "1.00×". |
| `QuestionStatistics` | A user's questions among their text messages, by the same rule as `Questions`. |
| `WordsByYear` | Per calendar year a user's top 10 words (≥ 3 letters) and emoji; the word of the year is the first word the common-words choice keeps, and Year over year and Wrapped name it, like the Highlights top word, only from 3 uses. |

Rules and traps:

- **A word** is a lower-cased run of letters, digits and inner hyphens or apostrophes, read after links are stripped; "’" and "ʼ" count as "'", while "е" and "ё" stay different words.
- **Vocabulary richness** is the moving-average type-token ratio ([`MovingTypeTokenRatio`](../src/Domain/DataAnalysis/Core/MovingTypeTokenRatio.cs)): the distinct share of every 500 words in a row (`StatisticsConstants.Vocabulary.RichnessWindowWords`), in message order across messages, averaged — so it does not fall as text grows, and someone who writes a lot does not read poorer; fewer words give `null` ("—"). Distinct ÷ total words would, which is why it is not used.
- **An emoji** is a whole Unicode emoji sequence — skin tone, flag, keycap and ZWJ sequences count once.
- **No basis, no value**: a share, a mean or an extreme with nothing under it — no call, no reaction, no text — is null and reads "—" with no "×"; counts and sums stay 0.
- **Links are not media**: total media leaves them out. Links group by site (`LinkParser.SiteGroupOf`): lower-case host without "www." or a mobile subdomain, a site's own short domain (youtu.be) under the site. Links shared between chats are matched by the narrower `SiteOf`, part of their stored keys.
- **Entities win per message** where the source marks every link and hashtag (`SourceData.TextEntities`): a message with entities uses their spans, one without falls back to a text scan, which skips a "#" within a link but keeps the word of a tag glued to a domain ("#summer.it"). A source that marks only some (Signal: mentions and formatting; a WhatsApp phone: formatting) has links and hashtags scanned in every text.
- **Calls**: the outcome comes from `Call.Outcome`; a source that does not tell declined calls (`SourceData.DeclinedCalls`) counts them among the missed and shows no Declined figure.
  - A call answered without a kept length (`CallDiscardReason.Answered`) is completed but enters no length figure; a side whose every completed call is such (`DurationsUnknown`) reads "—", not "0s". A source that keeps not every length (`SourceData.CallDurations`) shows no duration at all.
  - A missed or declined call has no talk time (`Call.TalkSeconds`), even where the source keeps how long it rang.
  - A group call has no outcome, so it enters neither the one-to-one figures nor the search's Outcome filter.
  - The call map ([`CallMap`](../src/Application/Models/CallMap.cs)) puts a call on its statistics day, so one after midnight stands with its evening; a mark's area, not its width, follows the length.
- **Asymmetry profile** ([`AsymmetryProfile`](../src/Application/Models/AsymmetryProfile.cs)): the "×" of rows taken from the tabs' own tables ([`PairStatRows`](../src/Application/Models/PairStatRows.cs)) as bars from 1× on a scale of doublings, so 2× and 0.5× reach equally far, cut at 16×. A row one side has none of is left out.
- **Durations are partial**: voice, video and audio talk time sums only messages with a known duration.
- **What a provider cannot tell is left out**, not zeroed (`MissingDataNotes` words it). Less obvious: without exact edit dates the edit counts carry a lower-bound note; without seconds in message times (`SourceData.Seconds`) gaps read in whole minutes, one under a minute as "<1m", and what is counted in seconds goes — rapid-fire bursts, a session's messages per hour; without reply links Replies keeps only the response time between turns, which reads who wrote next.
- **Reactions given** ([`GivenReactionStatistics`](../src/Domain/DataAnalysis/Modules/Engagement/GivenReactionStatistics.cs)) count only reactions with a known reactor, and none on the giver's own message. A side that gave none gets no factor. A group ranks its givers on Interactions → Reactions instead.
- **Most reacted media** ([`MostReactedMediaStatistics`](../src/Domain/DataAnalysis/Modules/Engagement/MostReactedMediaStatistics.cs)) takes a file only from `MinReactionsForMostReactedMedia` (2) reactions: in a pair nearly every reacted file has one, and a top of those would be the earliest ones.
- **Custom emoji reactions fold** into one entry: each is an opaque id with no glyph, so ranked apart they filled the top with identical placeholders.
- **Current streak** is current only while its last day is today or yesterday. Today of an imported export is the day its data ends (`ScopedAppStateExtensions.StatisticsTodayOf`), of one that comes a chat to a file (WhatsApp) the day of the chat's own last message; its timeline and last-months periods stop there too, and no sentence speaks of that day's year as still running (`HistoryGoesOn`).
- **Language shares** are within each user; the "All" column is the participants' shares weighed by their text messages ([`MemberLanguages`](../src/Application/Models/MemberLanguages.cs)), not a detection run over the pooled text, which names languages nobody has. CLD3 mixes up Ukrainian, Russian and Belarusian in short text, so it never decides the common-word lists. A language gets a row only where some column has it on 1 % of its text and on 10 text messages' worth ([`ListedLanguage`](../src/Application/Models/ListedLanguage.cs)); the rest is one “Other / undetermined” row.

### Common words and word rankings

[`CommonWords`](../src/Domain/DataAnalysis/Modules/Text/CommonWords.cs) holds one Snowball stop list per language in `Modules/Text/CommonWords/<iso>.txt`; a new language is a new file. An analysis hides only the lists `CommonWords.ForWords` picks from its own words — next the list covering most of the words no picked list holds, while that is ≥ 2 % of all words for the first list and ≥ 1.5 % and ≥ 5 uses for each one after it, so a bilingual chat hides both — so a German "die" stays a word in an English chat. Numbers — words without a letter — hide with them, and so does a contraction of two words of one list ("c'est", "l'ho"): a list keeps its elided words with their apostrophe, so a Ukrainian "з'їм" stays one word.

- Rankings are cut at compute time by `TakeKeepingCommonWords` against `CommonWords.EveryLanguage` (a superset), then filtered on display, so a top N reads the same whether the common words show or not.
- The switch (`UserSettings.ShowCommonWords`, hidden by default) is presentation-only. Word counts, richness, word lengths and stylometry always count every word.
- Every word and emoji ranking orders through [`WordRanking`](../src/Domain/DataAnalysis/Modules/Text/WordRanking.cs): most used first, ties in ordinal order — never first use, which merged Global counts do not know. Top-word rankings take words of ≥ 3 letters; a period's or year's top word or emoji is named only from 3 uses (`StatisticsConstants.Words`).

### Style similarity

[`StyleSimilarity`](../src/Domain/DataAnalysis/Modules/Text/StyleSimilarity.cs) compares two fingerprints dimension by dimension on a log scale: `max(0, 1 − |ln(a + ε) − ln(b + ε)| / (2σ))`, where ε keeps zero finite and σ is how much the dimension typically differs between people — the standard deviation of ln(raw + ε) over participants with at least 100 text messages each (`StatisticsConstants.Stylometry` records the sample). The log scale makes "twice as long" weigh the same for short and long writers; σ makes a dimension that varies a lot between people need a bigger gap. The score is the mean over the dimensions both sides have — vocabulary richness drops out where a side has under 500 words; a dimension within ½σ (0.75) is close. The verdict reads the mean as the average gap in σ: within ½σ very similar, ¾σ similar, 1σ noticeably different (0.75 / 0.625 / 0.50) — tied to σ, not to a sample of pairs (`StatisticsDisplayConstants.Stylometry`).

- No score unless both sides wrote ≥ 100 text messages — below that the ratios are noise.
- σ was measured on real chats; re-measure it when a dimension's raw scale changes.
- The same comparison backs Global → Style mirroring; nothing else may compute style similarity.

## Key takeaways

Up to four sentences above the Overview's KPIs on what a private chat's numbers add up to: who writes more often and longer; who opens sessions and has the last word before a pause; when the chat is busy and its longest silence; how the last year compares with the one before. [`KeyTakeaways`](../src/Domain/DataAnalysis/Modules/Takeaways/KeyTakeaways.cs) turns the built modules into language-free facts and [`TakeawayWriter`](../src/Application/Models/TakeawayWriter.cs) words them.

- Built on display, never cached or persisted; the card appears only from 200 messages and 30 days of history. Each sentence has its own floor, and the "about equal" / "slightly" grading thresholds sit in `StatisticsConstants.Takeaways`.
- The year comparison takes the history's last year only once it has outgrown the year before; otherwise the last two complete years (neither the first nor the last of the history).
- The session sentence uses the session pause, not the initiative gap, so its share differs from the Initiative tab's on purpose.
- Wording is neutral: names and numbers, no pronoun that guesses a gender.
- A group has its own set ([`GroupStatistics.md`](GroupStatistics.md)); a Pairs slice has none.

## Year Wrapped

A slide deck over one year of a chat (`/dialogs/{DialogId}/wrapped/{year?}`), built by [`WrappedBuilder`](../src/Application/Services/Wrapped/WrappedBuilder.cs) from the year's period slice (`PeriodSliceService`), so every number matches the statistics page for that year; what no tab counts — night messages, the photo day, the calendar of days with their first messages, the months, the sessions with the owner, the reactions of the other side — comes from [`WrappedFacts`](../src/Domain/DataAnalysis/Modules/Wrapped/WrappedFacts.cs), and the words only one side uses from [`ExclusiveWords`](../src/Domain/DataAnalysis/Modules/Text/ExclusiveWords.cs), the rule of Word comparison's table. [`WrappedSlidePlanner`](../src/Application/Services/Wrapped/WrappedSlidePlanner.cs) decides which slides exist, in which order and with which headline from the floors in `StatisticsDisplayConstants.Wrapped`: a fact below its floor gets no slide, small facts share one "little things" slide, and an empty section leaves the deck. Only the comparison with the year before, milestones and the words of the years read the rest of the history.

- Private deck: cover; Your year; You two; Words; Finale.
- Group deck: cover; The group; You (only if the owner wrote ≥ 10 messages that year); Finale.

Saved Messages has no deck. Slides link to the statistics tab their numbers come from, with `period=<year>`; the frame and its controls are in [`UI.md`](UI.md).

## `Message` enrichment fields

A provider fills them where it can; exports and imports may leave them at their defaults, and the export contract mirrors them.

- `ForwardInfo` is partial for sources hidden by privacy; `Entities` carry UTF-16 offsets; `IsPinned` says pinned now, not when or by whom.
- A message through a bot (`ViaBotId`) is no catchphrase.
- `CallType.GroupCall` / `GroupCallStart`: a group call, or the end of the one a start began, as Telegram keeps them apart. Lengths show only when some call has one, and a starter none of whose calls has one reads "—", not "0s".
- `MediaType` is classified by attribute first, so a GIF is no video.
