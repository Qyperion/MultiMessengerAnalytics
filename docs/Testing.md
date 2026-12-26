# Testing

How the tests are built and what a change owes them. The commands are in [`CONTRIBUTING.md`](../CONTRIBUTING.md). Every person, chat and id in a test is made up.

## Unit tests

`tests/UnitTests` mirrors `src`: a project's dotted name becomes folders, and a test sits in the folder of the type it tests. xUnit v3 on Microsoft Testing Platform with AwesomeAssertions (not FluentAssertions, whose license changed). Shared helpers are in `TestSupport`.

- Components render with `HtmlRenderer` (`TabRenderHost`), not bUnit, which breaks AntDesign after the first render: markup and initialization are tested, `OnAfterRender` and scripts are not.
- A test namespace hides a `src` type named like one of its folders (`Media`, `WritingAnalysis`): write `new()` or the full name.
- Workflow tests run on `WorkflowTestHost`, which registers the steps as the app does.

### Guards

They scan `src` and fail on what a review tends to miss. Fix the source; a deliberate exception goes into the guard's allowlist with one sentence of why.

| Guard | Fails |
|---|---|
| `UiConsistencyGuardTests` | Numbers, dates and CSS numbers outside the shared formatters; inline colors and font sizes; Title Case titles; "..." and straight quotes; a number column without `Align` |
| `SourceDataGuardTests` | A component that shows a kind of data without asking `Tells` whether the source has it |
| `ProviderCapabilityGuardTests` | A call only some providers answer, made without asking its flag |
| `MessengerWordingGuardTests` | A messenger's name in a shared page's text |
| `ProviderDescriptionTests`, `<Provider>ProfileHonestyTests` | A provider whose info, factory, profile and data disagree |
| `OutboundAddressGuardTests` | An address outside the allowed list, or any network client |
| `SafeEChartGuardTests` | A bare `EChart` |
| `PalettePositionGuardTests` | A member's color taken by their place in a chart, not from the page's map |
| `JargonHintGuardTests` | A label with a word of jargon and no “?” |
| `PageWideHasGuardTests` | A `:has()` that searches the whole page: it slows every update |

### Tab render matrix

`Dialog|Channel|GlobalTabRenderMatrixTests` render every tab a page offers, for every shape of conversation (the generated world, each of `EdgeCases`) under every source (each provider's profile, nothing, everything, everything but one kind). They assert no exception, no `NaN` / `{0}` / type names, one missing-data note at most and no block or tab the source rules out. A new tab or edge case joins by itself.

### Page renders

`PageRenderTests` opens every address the router knows through `PageRenderHost`: the Web host's own services over a prepared data folder, the app's router and layouts, no browser. The loads a page starts run for real, so a chat's page is seen before its load and after it. Each state has a test: lists loaded, still loading or failed, a chat the account does not have, Global being counted and counted, the demo, no one signed in. A new page joins by itself; a new route parameter needs a value in the test.

## Made-up data

`tests/TestData` generates whole chats from a seed (`WorldGenerator`: the same seed, the same file; some of its people write in Ukrainian, except in the world made for the demo), holds chats that rendering tends to break on (`EdgeCases`) and a small world whose figures a person counted by hand from its lines (`GoldenWorld`, `GoldenNumbers`; never fill them from the app's output). `Exports` writes them in each provider's format, with only what that format holds. `tests/DemoExport` puts a world into a file or, through the app's own services and without a page, into a data folder a host opens signed in, with Global counted.

## Browser tests

`tests/E2ETests` (Playwright for .NET) start the Web host over a temporary data folder and drive Chrome. They run only with `E2E=1`, which `scripts/e2e.sh` sets. A failed test leaves its trace and page under `TestResults/e2e/<Class.Method>/` (a row of a theory adds its arguments), with the host's output (`host-*.log`) beside them.

- **Walks** (`Walk`) open every page, listed in `PagesWalkTests`, and every tab found in the DOM and hold each state to `Invariants/PageCheck`: console, network and host errors, a live circuit, charts drawn with a size, no broken text, empty tab, hanging spinner or sideways scroll at 1920×1080.
- **The demo** (`DemoWalkTests`) walks a Web host with `Demo__Enabled` over a prepared folder: no page links to a closed one, each closed address leads to Home, and after every test `auth.db` and `cache.db` hold the same rows, byte for byte, as before the host started.
- **Golden numbers** (`Golden`) read the hand-counted figures on the pages, also after the day start, zone and regional format change.
- **Live paths** (`Live`, and the `LiveSignIn*` classes of `SignIn`; the file sign-ins run on the Web host) — phone sign-in, paging, cache, throttling, failures, account switching — run on `tests/E2E.Host` with a made-up live messenger (`tests/ConversationProvider.Synthetic`), an account per scenario.

No browser test reaches the desktop app's window. On Windows a tool drives it over `--remote-debugging-port`; for macOS `gh workflow run desktop-macos.yml` starts the packed app on GitHub's machines, walks it from inside its page ([`.github/desktop-check`](../.github/desktop-check)) and keeps pictures and logs. It judges nothing: read what it printed.

Writing one:

- Walk classes share a sign-in and run four at a time, so a test that changes a setting puts it back. A class that depends on which sessions the host holds takes a host of its own (`OwnHostPage`).
- xUnit's order differs by machine: a class whose tests build on one another uses `[TestMethodOrderer<MethodNameOrder>]`.
- A script attached after the first render hears nothing before it, so a step that acts at once on a fresh page repeats itself until the page answers (`SignInPage.ChooseFilesAsync`).

## What a change owes

| Change | Tests |
|---|---|
| New tab | Nothing: the walks and the matrix find it |
| New page | A row in `PagesWalkTests`, and in `DemoWalkTests` when the demo opens it; the page renders find it by themselves |
| Changed analysis | `tests/UnitTests/Domain` |
| New provider | A writer in `TestData/Exports`, a session and walk in `E2ETests/Walk/Providers`, its profile in `TabMatrix/Knowledge`, `ProviderDescriptionTests`, a `ProfileHonestyTests` |
| New kind of data | A way `WorldGenerator` shows it, a field in `ProviderDataEvidence` |

An invariant is never loosened for a green run. A fault let pass goes into `WalkExceptions` or `TabMatrixExceptions` with a sentence that describes it; an entry that no longer fires fails its test.

## CI

`.github/workflows/dotnet.yml` checks `dotnet format` (whitespace, then style and analyzers at warning level), builds Release and runs the unit tests, whose coverage a push sends to Codacy for the badge of the README (`src` without `src/Desktop`; the browser tests are not in it); a second job runs the browser tests in Playwright's Chromium and keeps `TestResults` as `browser-test-results` when it fails.
