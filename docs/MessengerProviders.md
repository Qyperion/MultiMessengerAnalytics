# Messenger Providers

Which providers exist, the contract a new one meets, the rules of each format that look like bugs but are not, and which messengers are worth adding.

## 1. Providers

| Provider | Reads |
|---|---|
| [Telegram](../src/ConversationProvider.Telegram) | The live account over MTProto (WTelegramClient, not the Bot API). The only one with remote history, live updates, photos, reactor and author lookup |
| [Telegram export](../src/ConversationProvider.TelegramExport) | Telegram Desktop's `result.json`, the whole account or one chat |
| [Instagram export](../src/ConversationProvider.Instagram) | The ZIP of Meta's export (JSON) |
| [Messenger export](../src/ConversationProvider.Messenger) | Meta's account export and the secure-storage chat backup, two parts of one export |
| [Signal export](../src/ConversationProvider.Signal) | `main.jsonl` of Export chat history |
| [WhatsApp export](../src/ConversationProvider.WhatsApp) | Export chat, one chat per file, from Android, iPhone or WhatsApp Web |

Instagram and Messenger share the reader of Meta's JSON ([`ConversationProvider.MetaExport`](../src/ConversationProvider.MetaExport)): a change there for one must leave the other's output the same. Both make a person's id from their name, so an owner's id proves no account: two imports of one name are of different accounts when their usernames differ or, where one is not told, when a part of the export they share has no chat in common ([`MetaAccounts`](../src/ConversationProvider.MetaExport/Mapping/MetaAccounts.cs)).

## 2. The contract

A provider implements [`IDataProvider`](../src/ConversationProvider/IDataProvider.cs), a factory and an info class, wires its services through `ConversationProviderBase<TInfo, TFactory>` and is loaded by assembly name from `EnabledConversationProviders` ([`ConversationProviderLoader`](../src/Hosting/ConversationProviderLoader.cs)); both hosts reference it once, in `src/Hosts.props`. What loading counts on in its answers — numeric ids that grow with time, full pages — is written on `IDataProvider`. A session belongs to one provider.

- **Profile.** [`ProviderProfile`](../src/ConversationProvider/ProviderProfile.cs) is everything that sets a provider apart: what it can be asked for (`ProviderCapabilities`), what its messages carry (`ProviderData`), its media types and kinds of conversation, the messenger's name and what it calls the chat with oneself. The app never branches on a provider's name: it asks the session (`AppState.Services.Has` / `Tells`) or the analysis it shows (`Tells(SourceData.X)`).
- **What is not told is left out**, never shown as zero, and a tab says so once ([`MissingDataNotes`](../src/Application/Models/MissingDataNotes.cs)). An analysis carries its kinds as `StatisticsConfiguration.KnownData`; where a provider's chats differ by source (WhatsApp), each chat lists its own, and the profile is the most any of them tells. So an analysis is built under `ScopedAppState.AnalysisConfigurationOf(conversation)` and a slice under `StatisticsConfiguration.WithSourceOf`: under any other configuration untold kinds read as zeros.
- **A new kind of data** is a member of `ProviderData` and of `SourceData`, a pair in `DomainMappingExtensions`, a sentence in `MissingDataNotes` and a field in the tests' `ProviderDataEvidence`.
- **Errors.** A rate limit, a broken connection (or trouble at the messenger's server) and a session the messenger ended come as `ProviderThrottledException`, `TransientProviderException` and `ProviderSessionEndedException`. The app reads no provider's own errors and never retries the last.

### File imports

Derive from [`FileImportDataProvider`](../src/ConversationProvider.FileImport/FileImportDataProvider.cs) and `FileImportProviderFactory`. A format gives only its reader (into [`IExportCorpusSink`](../src/ConversationProvider.FileImport/IExportCorpusSink.cs)), its summary (`Describe`, which words what was skipped or cut short) and its [`FileImportGuide`](../src/ConversationProvider/FileImportGuide.cs), the words of the file step: the shared sign-in components name no provider. The base has the steps (file → owner → review → imported), the paging and the join of a repeat sign-in.

- The file streams to `POST /import/upload/{ticket}` (`FileUploadBroker`), never over the circuit, and is not kept. Its chats live as the session's encrypted corpus, which only deleting the session clears.
- An export of several files lists a `FileImportWay` per `Part`; one file that can be made in several places lists `Places`, the user switches between them and the first is shown first; files of single chats, taken many at once, set `TakesSeveralFiles`.
- A format whose times carry no zone declares how to read them anew (`ZoneChange`), for a join and for a change of the zone in Settings.
- A group past `ProviderLimits.MaxGroupMembers` is skipped and counted. A Telegram export tells the size only by its messages, so there the group is taken back from the sink (`PassOverConversationAsync`).

### Still shaped by Telegram

Hardest first:

1. **Paging** — pages counted down from an anchor id; new messages need numeric, increasing ids. A cursor-based API needs a translation or a cursor contract.
2. **Sign-in** — a closed set of steps (phone, code, password, file); no OAuth step.
3. **Identity** — a private dialog's id is the partner's user id; a group's authors come from its roster, and those outside it only through an author lookup.
4. **Code step** — a code sent to the app shows Telegram's logo.

The data that carries most statistics: reply links, reactions with reactor ids, timestamps with seconds, the group roster, edits, calls, the forwarded flag, join and leave events.

## 3. Rules that look like bugs

- **Telegram** — `WTelegramSessionStore` keeps the client's session in the cache; the rate limits of `telegramSettings.json` are tuned, and the API ID and hash there are public on purpose. Telegram turns a group of any size into a supergroup over a setting, so size alone decides whether a supergroup is listed. Its messages from before that stay in the old chat: [`UpgradedGroupHistory`](../src/ConversationProvider.Telegram/Providers/WTelegram/Service/UpgradedGroupHistory.cs) pages the two as one, the old ids moved below zero as Telegram Desktop's export writes them. An admin may write there as the group itself, which is then an author but no member.
- **Telegram export** — a reaction moves a message's edit time, so an edit under reactions counts only when it is later than the last of them. Members are the authors; only the account's own chat with a bot tells it to be one, so its groups take that as their rosters are served. An event of the group itself, its upgrade or an anonymous admin's pin, names no one: it would list the group among them. Zeros beside every answer of a poll someone voted in are votes Telegram keeps back, not votes. A group's upgrade gives it a new id, and the export names no old one: a supergroup with messages below zero is never joined with a group of its name kept from before, only said to maybe be it (`IsUpgradedGroup`). Left chats and Telegram's own (“Replies”, “Verification codes”) are skipped, and in an export of the whole account so is a supergroup that holds no line but the owner's: “Only my messages” is ticked by default for public groups, and the file does not say so. A file with `date` but no `date_unixtime` (Telegram Desktop before June 2022) is turned down whole: its times have no zone.
- **Instagram** — a share's caption is the shared post's, so it never becomes the sender's text; nor do the lines Meta itself writes beside an attachment.
- **Messenger**
  - Either part may come first, and a file replaces only its own part. A backup chat joins the one `e2ee_cutover` chat of the same partner or group name.
  - Service lines are told only by the built-in lists of languages; a message whose type names a call left out is a service line. `ip` is never read, media goes by its extension.
- **Signal**
  - Chats come interleaved, so all are open at once, each from its first message by a person: the group's events before it wait for it, and a group of nothing else is an empty chat, as in the other formats. The owner comes from the `account` record and is never asked for.
  - A person's id is a hash of their ACI, a group's of its title: a renamed group comes as a new chat. A message that came late takes the previous id + 1, and none is dated later than the export: a sender's clock may run ahead.
  - Only mentions and styles are entities, so links and hashtags are scanned in every text. Join dates come from the history alone (`Roster` without `RosterJoins`); an answered call has no length (`CallDiscardReason.Answered`).
- **WhatsApp**
  - A file may hold only a chat's newest messages, so it replaces the chat from its first message to its last and keeps what is older or newer (`ExportChatStretches`); one that covers everything kept, or was read in a zone of other rules, replaces the chat whole.
  - Markers and service lines are told only by the lists in `Mapping/Languages`; a new language is a new list. iPhone alone marks a line of media before its date in every language, so there media in unknown words stays media, of no kind. Without media it writes a voice message and an audio file alike: both count as voice. The order of day and month is learned from most of the file's dates.
  - What a chat tells depends on where its file was made and in which language ([`WhatsAppChatData`](../src/ConversationProvider.WhatsApp/Mapping/WhatsAppChatData.cs)): calls from iPhone, forwards from Web, edits and formatting from phones, and all of these but the formatting only where the language's list has the words.
  - A line that looks like a message's start is one, unless its date does not exist: then it was pasted, and stays text.
  - The words before the name in Android's file name are listed only for the known languages; in any other the chat is named by the author its file name ends with, unless it is a group's. A bare text is named only by its file. A number at its end is a browser's, for a second copy, only when the group known without it, from the session or from a file chosen with it, proves to be the same one by its messages ([`WhatsAppCopies`](../src/ConversationProvider.WhatsApp/Mapping/WhatsAppCopies.cs)); the order of the files changes nothing.
  - A person's id is a hash of the name, so namesakes merge. The account's id is never a person's: a session of Web files alone is “You” until a phone's file names the profile.
  - Member events count only in a language whose every join, leave, addition and removal is known. Their lines part the names at commas and “and”: a name that holds one is told whole only when someone wrote under it.

## 4. Candidates

Checked on 2026-11-10.

| Messenger | Path | Main gaps | Effort | Risk |
|---|---|---|---|---|
| iMessage / SMS | Local iPhone backup on Windows | Forwarded flag, avatars | Medium–high | None |
| Microsoft Teams | Graph, delegated `Chat.Read` (work/school) | Little | Medium | Tenant may block consent |
| Slack | The person's own internal Slack app | Little | Medium | Bulk-export terms, employer's data |
| Matrix | Client-Server API, live | Encrypted rooms need the user's keys | Medium | None |
| Beeper Desktop API | Local API over many networks | Forwarded flag, only indexed history | Low–medium | Closed third-party app |

Slack limits distributed non-Marketplace apps to 1 request per minute since 2025-05-29 ([changelog](https://docs.slack.dev/changelog/2025/05/29/rate-limit-changes-for-non-marketplace-apps)); an internal app keeps normal limits.

**Do not build:** Viber (no API or export, an unrecoverable database key), Discord DMs (no legal way to read them), WeChat (export tools draw DMCA takedowns), unofficial protocol clients.

**Order:** a cursor-based paging contract and an OAuth step first, then iMessage / SMS from a backup, then live providers on demand — Teams, Matrix, Slack only as the person's own app.
