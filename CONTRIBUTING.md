# Contributing

Issues and pull requests are welcome. Never put real chats, names, phone numbers or ids into an issue, a test or a
screenshot: everything in this repository is made up (`tests/TestData` makes up whole worlds).

## What you need

- The .NET 11 SDK (`global.json` names the version).
- For the desktop app (`src/Desktop`) on Linux, WebKitGTK 4.1 and libnotify (`libwebkit2gtk-4.1-0` and `libnotify4` on
  Debian and Ubuntu); Windows and macOS bring what its window needs. The Web app, the tests and the scripts run anywhere .NET does.
- Bash for `scripts/*.sh` (on Windows, Git Bash).
- Google Chrome for the browser tests, or Playwright's own Chromium (`E2E_BROWSER_CHANNEL=chromium`).

## Build, run and check

| Command | What it does |
|---|---|
| `scripts/build.sh [project]` | Builds the solution, or one project, and prints only errors and warnings |
| `scripts/test.sh [Class …]` | Unit tests, or the named classes only (a bare class name is enough); they also render every statistics tab without a browser |
| `scripts/e2e.sh [Class …]` | Browser tests: builds, starts the app over made-up chats and walks every page in Chrome; about 8–9 minutes in full |
| `dotnet run --project src/Desktop/Desktop.csproj` | The app from source, in a window of its own |
| `dotnet run --project src/Web/Web.csproj` | The same app for a browser, at `http://localhost:7733` |
| `powershell -File scripts/run-web.ps1 [-Port N]` | Windows only: the Web app in the background on its own port, until `-Stop` |
| `dotnet run --project tests/DemoExport -- --out demo/result.json` | Writes a made-up Telegram export to try the app on; never over a file that is there |
| `dotnet run --project tests/DemoExport -- --data demo/data` | Makes a data folder with that export imported, the first setup done and Global statistics counted; only into an empty or a new folder |
| `scripts/package.sh [version]` | Packs both forms of the app with .NET inside, for the system it runs on; on Windows in Git Bash |
| `scripts/check-package.sh <archive>` | Starts both programs of such a package over made-up chats: the browser one has to count them all, the window to show them |
| `docker build -t multimessengeranalytics-demo .` | Builds the read-only demo with such a folder inside; `docker run --rm -p 8080:8080 --memory 1g multimessengeranalytics-demo` opens it at `http://localhost:8080` |

A hosted demo does not follow the repository. After a release build the image again, push it under a new tag and point the
hosting at that tag; the made-up chats are made anew with it. Build an image that leaves your computer with
`--provenance=false`: otherwise Docker writes the address of your git remote and the commit into it.

The CI runs the same checks: `dotnet format`, a Release build, the unit tests, and the browser tests in a job of their own.

## Branches and releases

Work goes to `develop`: branch off it and send the pull request there. `main` holds the latest release and takes `develop` only
when the next one is made.

A release is a tag on `main`. Pushing `v1.0.0` makes the CI ([`release.yml`](.github/workflows/release.yml)) build the app for Windows, macOS and
Linux, start every package over made-up chats, and open a GitHub release with all of them; the number of the tag
is the version the app shows in its footer. Tag a commit the CI has passed: the release does not run the tests again.
`gh workflow run release.yml` does the same without a tag and publishes nothing. The page of a release opens with
[`release-notes.md`](.github/release-notes.md), and GitHub adds the list of changes.

## How it works

- [`docs/Architecture.md`](docs/Architecture.md) — projects, sessions, workflows and storage.
- [`docs/Statistics.md`](docs/Statistics.md) — the analysis, with a page for chats, groups, channels and Global.
- [`docs/UI.md`](docs/UI.md) — charts and page conventions.

## Style

- Follow `.editorconfig`, and run `dotnet format MultiMessengerAnalytics.slnx` before a commit: the CI fails on what it
  would change.
- Nullable warnings fail the build.
- Guard tests in `tests/UnitTests/Application/Guards` hold the pages to shared rules (number and date formats, no
  messenger named in shared text, no address outside the allowed list…). Fix the source; a deliberate exception goes
  into the guard's allowlist with a sentence of why.
- A commit message is one short line in English.

## Tests

- `tests/UnitTests` mirrors `src`: a test sits in the folder of the type it tests.
- `tests/E2ETests` drives the app in a browser over the made-up data of `tests/TestData`. A new page or tab joins the
  walks by itself.
- [`docs/Testing.md`](docs/Testing.md) tells how the guards, the tab matrix and the walks work and what a change owes them.

## A new messenger

A provider implements the abstractions of `src/ConversationProvider` (`IDataProvider`, a factory, an info class and its
`ProviderProfile`); a provider that imports a file derives from `FileImportDataProvider` and gives only its reader, its
summary and its guide. It also needs:

- a place in `ProviderDescriptionTests` and its own `<Provider>ProfileHonestyTests`, which check the profile against what
  the provider returns;
- a writer of its format in `tests/TestData/Exports` and a walk in `tests/E2ETests/Walk/Providers`.

[`docs/MessengerProviders.md`](docs/MessengerProviders.md) tells the contract a new provider meets, the
rules of each format and which messengers are worth adding.
