# UI

Which library draws what, the rules of a chart and the conventions of a page. Number formats, participant order and the "×" column are in [`Statistics.md`](Statistics.md), top-K + Others and member colors in [`GroupStatistics.md`](GroupStatistics.md). What a chart helper does and which library quirk it works around is told by the comment on it; this page says which one to take.

The UI is light-theme only and made for desktop monitors, CSS viewports from 1920×1080 to 3840×2160. Phone and tablet layouts are out of scope: add no narrow-viewport rules.

## Libraries

| Library | Use it for |
|---|---|
| Blazor-ApexCharts | The default: line, bar, area, pie / donut, heatmap, radar, treemap, columns with a line, range bars on a time axis |
| Qyperion.BlazorECharts (+ .WordCloud) | Only what ApexCharts lacks: word cloud, period timeline, calendar, stream, sankey, graph, chord, parallel axes, polar axes, waterfall, bar race, ranked places, bands on a time axis, a log axis both ways from 1×, heatmaps with totals on their sides, marks that open on a click |
| AntDesign / ProLayout | Shell and menu, tabs, cards, tables, forms |
| Custom HTML / CSS / SVG | `ProportionBar`, `ScoreScale`, member matrices, chips, chat bubbles, Year Wrapped, a small line per table row |

`wwwroot/js/regional-format.js` formats every chart number from the culture stamped on `<html>`; `apex-number-format.js` hands it to ApexCharts. Windows draws no flag emoji, so a local font of flags stands first in every font stack (`fonts.css`, `flag-font.js`, `EChartSaving.FontFamily`).

## Charts

### All charts

- **Periods.** Every month is on the axis. A thin period is faded with a `PeriodVolumeStrip` under it, one held only in part is dashed or hatched, and a note says what the marks mean. A period without messages is a gap in a share or a mean, never a zero. Trends opens on the finest step whose median period holds 50 messages (`TrendViz.StartingGrouping`).
- **Values.** Small counts step by whole numbers and counts start at zero. An outlier is capped with its value kept in the tooltip; a faded period never sets the axis. A histogram takes its bounds from the Domain (`MinuteBuckets`), never bounds of its own.
- **Shares** write “%” in the tooltip. Trend charts name it in the axis title (`TrendViz.ApplyPrecision`), others at the ticks (`UsePercentAxisAndTooltip`, `ChartCallbacks.PercentTick`).
- **Exactly two people** over the same categories go on mirrored bars (`MirroredBarChart`); any other number gets lines or grouped columns.
- **A treemap** sits above the table it pictures, never in its place, and folds the same tail; link hosts leave theirs out, as it would outweigh the top. Global's `ChatTreemap` has no table and folds nothing. A label that does not fit is left out, never cut.
- **A long name** is cut with “…” by our formatter (`ApexFormatterJs.CutName`, `Ellipsis` in ECharts) and stands whole in the tooltip.
- **A wall-clock moment** becomes an axis value only through `ChartTime`.
- **One chart, one place.** A chart two tabs could draw lives on one of them; the other links to it (`MovedChartLink`). A card draws nothing another chart of it already shows.

### ApexCharts

Options come from `ApexChartOptionsFactory` and `TrendViz`; a tab sets no toolbar or legend itself, and an axis or labels only where its one chart needs what no other does.

- The library draws a series once: a chart whose data can change is re-created through `@key`.
- Clicking a pie's or a donut's legend hides nothing on purpose: the rest would redraw as 100 % against the numbers beside it. A donut of counts names their sum in its hole.
- The period charts of a tab share cursor and zoom (`ShareCursor`), lines and areas in one group, columns in another.
- In a group's volume trends the total goes on an axis of its own (`UseTotalColumnsUnderLines`), or it flattens the members; a private chat keeps three lines, Global a line for “All”. On a chart with two value axes set only the least width of the labels: with the greatest set too, the left axis is cut off.
- Where one count would leave the others no height, split each row by shares (`CreateShareOfRowBarOptions`).

### ECharts

- Every chart is a `SafeEChart`, never a bare `EChart`: it logs a chart the browser cannot draw and puts a sentence in its place, shows `EmptyText` for no data, and adds the “Download PNG” button. Write no toolbox for it.
- Options are the typed `ChartOptions`, never raw JSON. Callbacks are module functions in `wwwroot/js/chart-callbacks.js`, referenced through `ChartCallbacks`; one that returns HTML encodes the names in it with `apexTooltip.encode`, as an ApexCharts formatter does.
- Tooltip text a callback needs rides in `ChartCallbacks.TooltipLinesField`, never in `Name`.
- A change is seen only in a new options object (`ChartUpdates.Replace`). A chart that redraws on zoom merges its named series through `SetOptionAsync`, or the zoom resets.
- A click is an `EChartEvent` inside the `SafeEChart`; the clicked item is found by its `Id` (`ClickEvent.DataId`), never by index or name.
- A keyword outside a literal union throws while the option is built and ends the circuit.
- The library is the project owner's own: a bug or a missing option goes to them with a repro, and a workaround here is only a stopgap.

### Colors and sizes

- A person's color comes from `UserColorsPalette`, any other from a named palette in `src/Application/Styling` built on `AntPresetColors`, a chart's grays from `ChartNeutrals`. CSS uses the tokens of `app.css` `:root`. No inline colors.
- A chart at a fixed height takes the [`ChartHeights`](../src/Application/Charting/ChartHeights.cs) of its role, one that grows with its rows the factory's height. A height of its own is a constant with a reason. Charts in one row are equally high.
- A pixel length passed as text is written by `CssPx.Of`, in the invariant culture.

## Pages

- **Header card.** `ConversationHeader` holds the title, its facts and, on a chat's page, the `PeriodFilter`. A period changes the tabs' numbers and the header's dates, never the header's other facts, the set of tabs or the members' colors.
- **Tabs.** The registries are `DialogStatTabs`, `ChannelStatTabs` and `GlobalStatisticsComponent`. Sections inside a tab are pill sub-tabs; the view switch of one chart is a `RadioGroup` in its card's `Extra`, remembered by `CardViews` when a new period or a switch between Simple and Full rebuilds the tab, as are the two members picked on Pairs and the one of Top fans.
- **Simple and full view.** One choice for the session (`UserSettings.SimpleView`; a session without it is full). The simple view shows one row of tabs, the page's `SimpleView` set (`SimpleViewTabs` in Global) through [`StatTabRow`](../src/Application/Navigation/StatTabRow.cs); a tab outside it, opened by a link or an address, joins the row as a guest. Every analysis is computed whole in both, and addresses are the same. A new tab decides whether it belongs to the set.
- **Address.** `?tab=&sub=` (with `member`, `period`) is replaced without a history entry: a reload reopens the view and Back leaves the page. An unknown or missing key opens the first tab, and a link or Back within the page opens what its address names.
- **On this page.** Every leaf tab pane starts with `PageContents`, which reads its entries from the DOM — titled cards, `section`s with a heading, `h2.stat-section-title` — and shows from three up, so a new tab needs no code. `data-contents-title` gives a long title a shorter entry.
- **Cards.** Every chart and table sits in a `Card` whose title names it; the chart has no title of its own. A chart and its table of a few rows share one card (`ChartWithTableCard`).
- **Tables.** Numbers, durations and dates are right-aligned, `TablePagination` is the only pager. A wide table gives its number columns fixed widths and one column the rest.
- **Explanations.** A label gets a `HelpHint` of a sentence or two, the method stays in the Glossary; what a card measures is a grey `.stat-note`; `Alert` is for warnings and failures.
- **Actions.** One that goes nowhere is a `<button class="link-button">`, never an `<a>` without `href`. A clear, a stop or a reset asks first in a `Popconfirm`.
- **Failures.** What did not load says why and offers “Try again” (`LoadingPageFrame`, `FailureAlert`), or “Sign in again” once the messenger ended the session. A preference that was not saved says so and its control goes back. An AntDesign control keeps its own value until it is handed another, so a switch that saves at once is a `PreferenceSwitch`.
- **Empty states** are one sentence naming what is missing. What the source does not tell is left out, named once at the tab's top (`MissingDataNote`); a tab with nothing left is not offered.
- **Lists.** Each keeps its search, sort and page for the circuit (`ScopedAppState.ListView`), across a list refresh too.
- **Page-wide state** is a class on the layout's root (`BasicLayout Class`), never a `:has()` from `body`: Chrome would check it on every change of the page.

## Shared components

| Component | For |
|---|---|
| `KpiCard` in `KpiGrid` | KPI tiles; not AntDesign's `Statistic`, which re-parses numbers |
| `ComparisonTable`, `UserStatTable` | Values per participant, then "×" and "All" |
| `GroupBreakdownTable` | A ranked view of members, or of chats in Global |
| `CappedRows` + `ShowAllToggle` | Long tables cut to their top rows |
| `MemberMatrix`, `ReciprocityPairsTable`, `InteractionNetworkView` | Member × member counts; pairs both ways; a chord or a graph |
| `TimelineRowsChart`, `ActivityStripsChart` | A bar per row between two dates; a row of months per member or chat |
| `WeekdayHourHeatmap`, `YearMonthHeatmap` | Heatmaps with totals on their sides |
| `ParetoChart` | Contributors, biggest first, with the 80 % level |
| `SentenceRows` | Key takeaways, Global signals |
| `ScaleModeSwitch`, `TrendGroupingBar` | Count / Log / Percent; the step of Trends |
| `Placeholder.Missing` | "—" for a missing value |

## Message search and the conversation panel

A chat's and a channel's search are one `MessageSearchTabs` over `MessageSearchState`, their forms share `SearchFormComponent`. `MessageContextDrawer` (“Show in chat”) reads only the messages of the shown analysis, through a `ConversationIndex` of its own, and stores nothing; the one thing it asks the provider for is a sticker's picture (`StickerArt`). “Matches by month” counts within the dates the search ran with, so an empty month is a zero and a month a date range cuts is noted, not drawn as in progress. A typed text finds a word whichever apostrophe either is written with, a regular expression only its own. Media without a size and a call nobody talked in are within no size or duration limit, a maximum included: having none is not having less.

## Sign-in and accounts

- `SelectDataProvider` groups the providers by messenger (`SignInMessenger`), then shows the ways into the chosen one. The file steps are shared by every import and take their words from its `FileImportGuide`, the summary's from `Describe`.
- The account menu marks a session with its messenger's logo, not the provider's own, and names an imported one by `SavedAccount.ImportLabel`. A newer export (`ExportUpdateDialog`) changes nothing until its review is applied.
- A saved account whose data no longer reads (`SessionCorruptedException`) leads to its provider's first step instead of resuming; a connection that drops meanwhile is not that failure.

## Year Wrapped

`DialogWrapped` is a full-screen deck on a dark canvas, without the sidebar or a chart library, driven by the keyboard and still under reduced motion. It keeps the statistics page's tab query and hands it back on exit. A group's member wears their statistics color, or a lighter shade of it where the canvas would swallow it (`WrappedColors`). Its content: [`DialogStatistics.md`](DialogStatistics.md).

“Save as HTML” writes the whole deck into one file that opens without the app and asks for nothing outside itself; its footer links to the repository ([`WrappedDeckFile`](../src/Application/Services/Wrapped/WrappedDeckFile.cs)). The server renders the same slide components into templates, and `wrapped-file.js` turns them. What needs the app stays out: the links to the statistics and the conversation, the other years. A slide must therefore draw itself from its data and CSS, with no script of its own; a style it takes from outside `WrappedSlides` and `wrapped.css` has to reach the file too (`wrapped-file.css`).
