# Architecture

How the app is put together and the contracts that hold it: what breaks silently when a change overlooks it. Providers: [`MessengerProviders.md`](MessengerProviders.md); analytics: [`Statistics.md`](Statistics.md).

## Projects and hosts

A layered modular monolith, not strict Clean Architecture: `Application` (Blazor Server UI, workflows, services) references `Infrastructure.DAL`, on purpose.

| Project | Holds |
|---|---|
| `Domain` | Message model and every analysis; knows no provider, storage or UI |
| `Application` | Razor components, `wwwroot`, workflows, session and cache services |
| `ConversationProvider`, `ConversationProvider.*` | The provider contract, the providers, the shared bases of file imports |
| `Infrastructure.DAL` / `.Auth` / `.Logging` | LiteDB cache and stores / preferences and time zones / logs |
| `Hosting` | Everything the hosts share |
| `Web`, `Desktop` | Thin hosts: the app in a browser and in a window of its own. A package of a release holds both in one folder, where all but a few files are common |

- A host calls `ConfigureSharedWebHost()` once, after its own registrations, then its auth: `ConfigureCookieAuth()` (Web), `ConfigureDemo()` (Web as a [demo](#demo-mode)) or `ConfigureStoredTokenAuth()` (Desktop). Shared DI lives in the partial `SharedServiceExtensions` (`src/Hosting/Extensions`).
- [`src/Hosts.props`](../src/Hosts.props) holds what both host projects share: the providers they ship, the GC mode and `RequiresAspNetWebAssets`, without which a host ships no Blazor assets.
- `Desktop` links `src/Web/appsettings*.json`, so a shared setting goes there. It is Kestrel on a loopback port and a PhotinoX window in one process, one per data folder. The window shows the system's own browser control — WebView2 on Windows, WKWebView on macOS, WebKitGTK 4.1 on Linux — so a page has to work in WebKit too. Without the control the app opens in the default browser.
- PhotinoX is silent about some things the window needs, and the host learns them from the page: its title from [`desktop-window.js`](../src/Application/wwwroot/js/desktop-window.js), and the death of its process from the circuit that ends with it ([`PageWatch`](../src/Desktop/Services/PageWatch.cs)).
- On macOS the window saves no file a page offers: a link to one would open it in the app's place or do nothing. There `desktop-window.js` takes over the links that save, the chart libraries' own included, and hands each file to [`MapFileSaving`](../src/Hosting/Extensions/FileSavingEndpointExtensions.cs), which writes it into Downloads. Elsewhere the browser control saves by itself.
- `Desktop`'s stored token signs in whoever reaches the server, and a loopback port is open to every user of the computer. So [`BrowserAdmission`](../src/Hosting/Services/BrowserAdmission.cs) comes first in its pipeline: the window enters by a link that works once and gets a cookie of this run, and everything else, static files included, is answered 403. A tool that checks the app drives the window itself (`--remote-debugging-port`, on Windows alone: WebKit has no DevTools protocol).
- `Web` started bare, with no address from a launch profile, a container or `--urls`, is a person's: it takes port 7733, opens the browser, keeps its log out of the console, and a second start only opens the page again ([`SingleInstance`](../src/Hosting/Services/SingleInstance.cs), as in `Desktop`). Told an address, it is a server and opens nothing.
- `Web` has no such door, only a rule on names: it answers to `localhost` and the loopback addresses alone (`AllowedHosts`). To a browser a site is its name, so one that leads its name to this computer would otherwise be the app's own pages and could press “Continue as”. A Web host reached under another name has it added there; the demo's image allows any.
- The CSP and `OutboundAddressGuardTests` keep the app from reaching any address but the messenger's.

### Demo mode

`Demo:Enabled` (`Demo__Enabled=true`) turns the Web host into a demo: every visitor is signed in as the one account of the data folder and can change nothing. The folder comes from `tests/DemoExport -- --data`; its chats are open to whoever reaches the address, so it never holds a person's. `Desktop` has no such mode. `ConfigureDemo()` takes the place of the cookie auth, and two layers hold the promise:

- **Read-only stores** are the guarantee: `ICacheService` and `ISessionStore` are wrapped where they are registered, so whatever a page forgets to leave out writes nothing. A dropped write is silent on purpose: the visitor chose nothing wrong, and a view they switch works until the reload. Only the workflow log is still written.
- **The pages** leave out what changes data. [`DemoPages`](../src/Application/Navigation/DemoPages.cs) lists the open and the closed ones; a closed address leads to Home, and a new page fails `DemoPagesTests` until it stands in a list. A component asks the injected `DemoMode`, never the configuration.

Every visitor sees the same chats under the same settings, so [`SharedAnalyses`](../src/Application/Services/Statistics/SharedAnalyses.cs) holds one analysis of a chat for all of them, and [`DemoWarmUp`](../src/Hosting/Services/DemoWarmUp.cs) opens each chat once after the start: a visitor waits for the page, not for the analysis. Only a demo registers it: elsewhere an analysis lives with its circuit (`Residency`), and a period or pair slice does everywhere.

[`DemoAccount`](../src/Hosting/Services/DemoAccount.cs) opens the account before the first request, and a folder without exactly one that opens stops the start: a provider that failed later would send its visitor to `/logout`, which a demo leads back to Home, without end.

The [`Dockerfile`](../Dockerfile) packs the demo with its folder. The folder is made while the image is built, never copied in: a Windows one keeps its session's key through DPAPI, and no Linux container opens it. A restart brings the folder back as it was built.

## Session and preferences

- **Preferences** are claims of the JWT, mirrored on the session record, from which `SessionManager` mints every later JWT. Write one only through [`UserClaimsWriter`](../src/Application/Services/UserClaimsWriter.cs), which updates both; from a component, through `BasicComponent.SavePreferenceAsync`, which tells a failure. The old value is put back by the writer (`SetSettingsAsync`, `StatisticsSettingsSaver`); code that changes `AppState` before `ReplaceClaimsAsync` puts it back itself. The sign-in state keeps the claims the circuit connected with, so `MainLayout`, built anew after every page with a layout of its own, takes them only for a session the circuit does not hold yet.
- **First sign-in** sets `AwaitsFirstSetup`: `FirstRunSetupDialog` asks time zone, formats, caching and the default view, and saves nothing before its last button.
- **A repeat sign-in** of an account joins its existing session instead of making a second one (`SessionManager.FinalizeLogin`: by provider and `AccountId`, or by the provider's `IProviderDataJoin`), so the account keeps its cache, Global summaries and preferences. A join replaces what an import kept, so a provider whose ids are made from names may refuse it (`MatchOfSameIdAsync`): the two sessions stand side by side, told apart by `NamesakeKey`.
- **The key of a session's data** is on its record, and the desktop token carries it too. On Windows both are stored through DPAPI ([`AccountSecret`](../src/Infrastructure.DAL/Auth/AccountSecret.cs)), so a copy of the folder opens nothing; elsewhere they are stored as they are, and `StoredKeyText` tells the user which it is. A key another Windows account stored makes the session `IsKeyLost`, never absent: its rows would be swept as a deleted session's. A new sign-in of the account gives it a new key.
- **The key** that signs the tokens is made on the first start in the data folder ([`JwtKeyFile`](../src/Hosting/Settings/JwtKeyFile.cs)); hosts on one folder share it, `JwtConfiguration__Key` in the environment wins, and it never goes into `appsettings*.json`.

## Circuit state

[`ScopedAppState`](../src/Application/Models/Circuit/ScopedAppState.cs) is one object per circuit, handed to WorkflowCore as the workflow's Data, so its threads and the circuit's share it. Its parts:

- `Notifier` — refreshes the UI (`StateHasChangedSafe`), in the circuit's culture: a workflow's thread has the system's.
- `Residency` — loaded chats: analyses, which hold their messages, and load markers, at most two chats at a time; the one whose statistics or Year Wrapped is on screen is not evicted. The hold is the page's (`KeepOpen(this, …)`), not the chat's: of two pages on one chat the next opens before the last closes. Reach them only through its accessors, which hold the lock.
- `Services` — the provider and the cache of the session. Ask what the provider can do through `Has` / `Tells`, and whether to cache through `ScopedAppState.Caches`.

Scouting collections are locked where they are used (`lock (AppState.Lock)`), never across I/O.

`Dialogs`, `Chats` and `Channels` are replaced whole by a list refresh:

- a DTO or `ConversationDescriptor` taken earlier may be retired — find it again by id;
- start a refresh only through `IWorkflowOrchestrator.RefreshConversationsAsync`, which refuses while a scout reads the old arrays;
- whether a loaded chat is current is judged by its `GetLoadedCursor`, never by the list, which catches up without it. A load on its way has no cursor: the chat opened again waits for it, and a message that came meanwhile waits for the next open.

A load keeps its messages and a group's people on its own [`DialogLoadingRun`](../src/Application/Workflows/DialogLoadingRun.cs) until its analysis is published: the circuit's state is cleared behind it by a saved setting and by the end of other loads. It counts again when a setting changed meanwhile, and ends without a result when the time zone did; a loading page that finds nothing on its way starts the load anew.

## Workflows

- The workflows of a circuit wait for its lists by an event keyed with its `CircuitId`: the session's id is shared by every tab, and the event of another would let them go before the lists are in.
- A workflow's Data is an `IAppStateData`: without it step caching and the end of the session are skipped, with no error.
- A step body with injected dependencies is registered in `AddWorkflowSteps`; without it WorkflowCore silently retries the step forever (`WorkflowStepRegistrationTests`).
- A step that asks the provider derives from `ProviderStep` and calls it through [`WorkflowRetryHelper`](../src/Application/Workflows/Steps/WorkflowRetryHelper.cs): `RequiredAsync` when the load cannot go on without the answer, `OptionalAsync` for what no statistic depends on (a photo, reactors, counters). A bare call that fails ends a chat, chat-list or Global chat load; in the other workflows it is retried without end. A step with many optional calls shares one `OptionalCallRound`, so a long wait, an ended session or a stop by the user ends them all at once.
- A load its user can stop gives its workflow's Data a `StopToken` (`IShowsProviderWaits`): what the helper waits for ends at once with `LoadStoppedException`, which the middleware takes for a step done, as nothing failed. The workflow itself checks the stop before a step that would save what was not given.
- A failed load ends with a reason and “Try again” on its page, never with an endless skeleton: `WorkflowFailureReasonMiddleware` hands the reason to `Residency.RecordLoadFailure` or `AppState.DashboardFailure`. Neither is automatic: a new loading workflow sets `UseDefaultErrorBehavior(WorkflowErrorHandling.Terminate)` and gets a case in the middleware's `HandOver`. Once the messenger ended the session, the pages offer “Sign in again” instead.
- A lost Telegram connection is opened again by the next call (`WTelegramConnection`): left to itself, the client library gives up after one try and leaves every later call waiting forever.

## Storage

LiteDB files in the data folder, opened by [`LiteDatabaseProvider`](../src/Infrastructure.DAL/Caching/Services/LiteDatabaseProvider.cs) in `Shared` mode on purpose: the only mode safe across threads and both hosts. Messages, summaries and imported chats are encrypted per session. The session records (name, username, number, photo) are not, as the sign-in page reads them before any key is at hand, nor is the diagnostics log, which names chats: clearing an account's data takes its entries too (`ISessionDiagnostics`). Outside Windows the keys lie beside the data as they are, so `StorageSettings` makes the folder for its user alone.

Stored contracts — a change to one makes existing data unreadable or wrong without an error:

- **Type keys** (`MetadataService.TypeKeys`): a new cached type gets a new key, an existing key never changes.
- **Protobuf member numbers and the corpus's row keys** (`ExportCorpusKeys`) never change; a type may move. Nor does the corpus's page size (`MessagesPerPage`, apart from `ProviderLimits.MessagePageSize`), nor the way an import makes ids from names and times.
- **Cached DTOs skip their constructor** (`[ProtoContract(SkipConstructor = true)]`), so an absent field is `null` whatever its initializer or annotation says. A new reference property is nullable, or the schema version goes up.
- **`ChatSummary.CurrentSchemaVersion`** goes up whenever a stored figure is computed differently, a corrected formula included.

A released version's data folder belongs to its user, and an update never costs them what cannot be had again. A new schema version may drop what is counted or downloaded anew: summaries, analyses, the cached messages of a live account. An imported corpus, an account and its preferences it may not: the export behind an import may be gone, as the README advises to delete one that lies unencrypted. Change them so that the old form still reads, or carry the old form over at the start.

Global summaries are the only analytics persisted ([`GlobalStatistics.md`](GlobalStatistics.md)); everything else is recomputed.
