# Third-party notices

MultiMessenger Analytics is released under the [MIT License](LICENSE). It is built on, and its builds carry, the
third-party components below, each under its own license. The licenses are those of the versions the projects reference
now; a package update can change them, so check again when updating one.

## Files in this repository

| Component | Where | License |
|---|---|---|
| Font Awesome Free 6.7.2, © 2024 Fonticons, Inc. | `src/Application/wwwroot/lib/fontawesome` | Fonts: SIL OFL 1.1; CSS: MIT; icons: CC BY 4.0 — the full text is in `LICENSE.txt` beside the files |
| Twemoji Country Flags font, from [country-flag-emoji-polyfill](https://github.com/talkjs/country-flag-emoji-polyfill) by TalkJS | `src/Application/wwwroot/fonts/TwemojiCountryFlags.woff2` | The font's code: MIT, © 2022 TalkJS. Its glyphs are [Twemoji](https://github.com/twitter/twemoji) graphics, Copyright 2019 Twitter, Inc and other contributors, licensed under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/); the font holds only the country flags of Twemoji. The About page credits it too |
| The common-word lists of 17 languages, from the stop word lists of [Snowball](https://snowballstem.org) | `src/Domain/DataAnalysis/Modules/Text/CommonWords` | BSD-3-Clause, © 2001 Dr Martin Porter, © 2004, 2005 Richard Boulton, © 2013 Yoshiki Shibukawa, © 2006–2025 Olly Betts — the full text is at the head of each file |
| The app's icon and the sound of its loading pages | `src/Application/wwwroot/favicon.ico`, `src/Application/wwwroot/icon.png`, `src/app.ico`, `src/Application/wwwroot/audio/loading.mp3` | The project's own work, under the project's MIT License |
| The macOS and Linux marks in the README, from [Simple Icons](https://github.com/simple-icons/simple-icons) | `docs/images/readme/os-macos.svg`, `docs/images/readme/os-linux.svg` | CC0 1.0; the marks themselves are trademarks of their owners |

### Messenger logos

The logos in `src/ConversationProvider.*/*.png` mark the source a chat comes from, on the sign-in page and in the
account menu. Telegram, Instagram, Facebook Messenger, WhatsApp and Signal, their names and logos are trademarks of their
respective owners; Instagram, Facebook, Messenger and WhatsApp are trademarks of Meta Platforms, Inc., and Signal is a
registered trademark of Signal Technology Foundation. MultiMessenger Analytics is an independent project, not affiliated
with, endorsed or sponsored by any of them.

## Packages the app is built with

Restored from NuGet; a build of the Web or the desktop app carries them.

| Package | License |
|---|---|
| AntDesign, AntDesign.ProLayout | MIT |
| Blazor-ApexCharts | MIT, but the ApexCharts.js it carries is not: see below |
| Qyperion.BlazorECharts, Qyperion.BlazorECharts.WordCloud | MIT; they carry Apache ECharts (Apache-2.0), ZRender (BSD-3-Clause), tslib (0BSD), echarts-wordcloud (ISC) and wordcloud2.js (MIT), whose license and NOTICE files the packages serve at `_content/BlazorECharts/notices/` and `_content/BlazorECharts.WordCloud/notices/` |
| Rocket.Surgery.Blazor.FontAwesome6, Rocket.Surgery.Blazor.FontAwesome6.Free | MIT |
| Panlingo.LanguageIdentification.CLD3, Panlingo.LanguageIdentification.CLD3.Native | MIT; the native library includes Google's CLD3, Apache-2.0 |
| WTelegramClient | MIT |
| LiteDB | MIT |
| protobuf-net, protobuf-net.Core | Apache-2.0 |
| WorkflowCore | MIT |
| ConcurrentHashSet, OneOf, Newtonsoft.Json | MIT |
| Serilog, Serilog.AspNetCore and the Serilog packages they bring | Apache-2.0 |
| OpenTelemetry.Api | Apache-2.0 |
| System.IdentityModel.Tokens.Jwt and the Microsoft.IdentityModel packages, Microsoft.Bcl.Cryptography, System.Security.Cryptography.ProtectedData, the Microsoft.Extensions packages | MIT |
| PhotinoX, PhotinoX.Native (the desktop app only) | Apache-2.0; the native library includes WinToast and JSON for Modern C++, both MIT, and on Windows comes with Microsoft's `WebView2Loader.dll`, under Microsoft's BSD-style license. The browser control itself comes with the system and is not carried |
| .NET and ASP.NET Core (in the packages of a release) | MIT; their own third-party notices are in the [runtime](https://github.com/dotnet/runtime/blob/main/THIRD-PARTY-NOTICES.TXT) and [ASP.NET Core](https://github.com/dotnet/aspnetcore/blob/main/THIRD-PARTY-NOTICES.txt) repositories |

### ApexCharts.js

The ApexCharts.js that Blazor-ApexCharts carries is not covered by this project's MIT License. ApexCharts offers it
under its own [dual license](https://apexcharts.com/license/): free under its Community License for individuals and for
organizations with less than $2 million of annual revenue, and under a paid Commercial License above that. A free
open-source project may include and redistribute it at no cost; the people who use the project follow those terms for
their own use, so an organization at or above the threshold needs its own ApexCharts Commercial License.

## Used only to build and test

Not part of a build of the app: Meziantou.Analyzer (MIT), xUnit v3 (Apache-2.0), AwesomeAssertions (Apache-2.0),
Microsoft.Playwright (MIT), Microsoft.Extensions.TimeProvider.Testing (MIT), BenchmarkDotNet (MIT).
