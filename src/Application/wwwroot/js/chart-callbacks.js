// Referenced from C# through ChartCallbacks.

const SHORT_MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

const messages = (count) => (count === 1 ? ' message' : ' messages');

const encodeHtml = (text) => apexTooltip.encode(text);

// For a chart that runs with useUTC, whose moments are wall-clock ones written as UTC (ChartTime).
const monthOf = (value) => {
    const date = new Date(value);
    return SHORT_MONTHS[date.getUTCMonth()] + ' ' + date.getUTCFullYear();
};

// For ECharts' default tooltips, which otherwise print values en-US style ("1,635").
export function regionalValue(value) {
    return typeof value === 'number' && isFinite(value) ? regionalFormat.tooltipValue(value) : value;
}

// The cell's date is a yyyy-MM-dd string, built from its parts so it reads as a local date, not UTC.
export function calendarDay(params) {
    const item = params.data;
    if (!item) return '';
    const parts = String(item[0]).split('-');
    const count = Number(item[1]);
    const date = regionalFormat.date(new Date(Number(parts[0]), Number(parts[1]) - 1, Number(parts[2])));
    return date + ': ' + regionalFormat.number(count, 0) + messages(count);
}

// ECharts also labels the ends of a time axis: one inside a month would name it beside that month's own tick.
export function monthOfDate(value) {
    return new Date(value).getUTCDate() === 1 ? monthOf(value) : '';
}

// The mirrored lower band of a two-person stream is negated for layout only.
export function absoluteNumber(value) {
    return regionalFormat.number(Math.abs(value), 0);
}

export function monthStream(params) {
    if (!params || !params.length) return '';
    const lines = params.map((point) => {
        const value = Array.isArray(point.value) ? point.value[1] : point.value;
        return point.marker + encodeHtml(point.seriesName) + ': ' + regionalFormat.number(Math.abs(Number(value)), 0);
    });
    return monthOf(params[0].axisValue) + '<br/>' + lines.join('<br/>');
}

export function monthMessages(params) {
    const point = params && params[0];
    if (!point) return '';
    const count = Number(point.value);
    return point.name + ' · ' + regionalFormat.number(count, 0) + messages(count);
}

// A heatmap cell carries [hour, weekday, count]; a totals bar stands on its hour or weekday.
export function weekdayHourTooltip(params) {
    if (params.seriesType === 'heatmap') {
        const cell = params.value;
        return cell[1] + ' ' + cell[0] + ':00 — <b>' + regionalFormat.number(Number(cell[2]), 0) + '</b>';
    }
    return params.marker + encodeHtml(params.seriesName) + ' · ' + params.name
        + ': <b>' + regionalFormat.number(Number(params.value), 0) + '</b>';
}

// A polar bar stands on its hour; a line point carries [share, hour], and its last one closes the loop at hour 24.
export function hourShareTooltip(params) {
    const isPoint = Array.isArray(params.value);
    const share = Number(isPoint ? params.value[0] : params.value);
    const hour = (isPoint ? Number(params.value[1]) : params.dataIndex) % 24;
    return params.marker + encodeHtml(params.seriesName) + ' · ' + String(hour).padStart(2, '0') + ':00'
        + ' — <b>' + regionalFormat.numberFloored(share, 2) + '%</b>'
        + tooltipLines(params.data).map((line) => ' · ' + line).join('');
}

// A tick is a round step of its axis, so written in full ("0,15") it never reads like its neighbour, as rounding
// it would ("0,2", "0,2").
const TICK_MAX_DECIMALS = 4;

export function percentTick(value) {
    return regionalFormat.numberUpTo(value, TICK_MAX_DECIMALS) + '%';
}

// An empty cell stays blank, so the busy ones stand out.
export function heatCellCount(params) {
    const count = Number(params.value[2]);
    return count ? regionalFormat.number(count, 0) : '';
}

// A cell with no messages still says so: its heatmap leaves blank only what the history does not reach.
export function cellCount(params) {
    return regionalFormat.number(Number(params.value[2]), 0);
}

export function barTotal(params) {
    return regionalFormat.number(Number(params.value), 0);
}

// The bar stands on a date inside its month. Its tooltip lines follow.
export function utcMonthMessages(params) {
    const point = params && params[0];
    if (!point) return '';
    const count = Number(point.value[1]);
    return monthOf(point.value[0]) + ': <b>' + regionalFormat.number(count, 0) + '</b>' + messages(count)
        + tooltipLines(point.data).map((line) => '<br/>' + line).join('');
}

// A month label is "Jan 2026"; the axis names only its year.
export function yearOfMonth(value) {
    return String(value).slice(-4);
}

// A rise and a fall are both drawn as heights; the label puts the sign back, as NumberFormat leaves it off a zero.
export function riseLabel(params) {
    return signed('+', Number(params.value));
}

export function fallLabel(params) {
    return signed('−', Number(params.value));
}

const signed = (sign, value) => (value === 0 ? '' : sign) + regionalFormat.number(value, 0);

// The tooltip lines of a data item, ChartCallbacks.TooltipLinesField: plain text, the first one a heading.
const tooltipLines = (item) => ((item && item.tooltipLines) || []).map(encodeHtml);

// The connector point of the year carries the tooltip lines: the year with its note first.
export function waterfallStep(params) {
    const point = params && params.find((item) => item.seriesType === 'line');
    const lines = tooltipLines(point && point.data);
    if (!lines.length) return '';
    return '<b>' + lines[0] + '</b>' + lines.slice(1).map((line) => '<br/>' + line).join('');
}

// A point is [year, place, count].
export function wordPlace(params) {
    const point = params.value;
    return '<b>' + encodeHtml(params.seriesName) + '</b> · ' + point[0] + ': #' + point[1]
        + ', ' + regionalFormat.number(Number(point[2]), 0) + '×';
}

// A point is [period, place, messages].
export function placeInPeriod(params) {
    const point = params.value;
    const count = Number(point[2]);
    return '<b>' + encodeHtml(params.seriesName) + '</b> · ' + encodeHtml(point[0]) + ': #' + point[1]
        + ' · ' + regionalFormat.number(count, 0) + messages(count);
}

// A parallel-coordinates line carries its tooltip lines, one per axis.
export function memberLines(params) {
    const lines = tooltipLines(params.data);
    return (params.marker || '') + '<b>' + encodeHtml(params.seriesName) + '</b><br/>' + lines.join('<br/>');
}

export function titledLines(params) {
    const lines = tooltipLines(params.data);
    if (!lines.length) return '';
    return (params.marker || '') + '<b>' + lines[0] + '</b>' + lines.slice(1).map((line) => '<br/>' + line).join('');
}

// An axis tooltip over series whose points carry their own lines: the first point's first line is the title.
export function axisLines(params) {
    const blocks = (params || []).map((point) => tooltipLines(point.data)).filter((lines) => lines.length);
    if (!blocks.length) return '';
    return blocks.map((lines, index) => (index === 0 ? '<b>' + lines[0] + '</b>' : lines[0])
        + lines.slice(1).map((line) => '<br/>' + line).join('')).join('<br/>');
}

// A toolbox button's name, shown on hover instead of ECharts' own caption under the icon.
export function buttonTitle(params) {
    return encodeHtml(params.title || '');
}

// A timeline without a loop stops a play that starts on its last step at once, so Play there starts it over.
export function restartAtEnd(event, chart) {
    const timeline = chart.getOption().timeline[0];
    if (event.playState && timeline.currentIndex >= timeline.data.length - 1) {
        chart.dispatchAction({ type: 'timelineChange', currentIndex: 0 });
        chart.dispatchAction({ type: 'timelinePlayChange', playState: true });
    }
}

// The axis counts hours from the day's first one, past midnight too: 26 is two the next morning.
export function hourOfDayTick(value) {
    return String(value % 24).padStart(2, '0') + ':00';
}

// The axis counts doublings away from 1× in both directions: 3 and -3 are both 8×.
export function doublingsTick(value) {
    return regionalFormat.number(Math.pow(2, Math.abs(value)), 0) + '×';
}

export function decimalTick(value) {
    return regionalFormat.numberUpTo(value, TICK_MAX_DECIMALS);
}

export function placeTick(value) {
    return Number.isInteger(value) ? '#' + value : '';
}

// The extent covers the periods the slider shows, so the scale follows the worst place taken in them; never a scale of
// one place, which ECharts cannot draw.
export function worstShownPlace(extent) {
    return Math.max(2, extent.max);
}

// A chat tile's value carries [messages, its share of all the tiles in percent].
export function chatTileTooltip(params) {
    const value = params.value;
    if (!Array.isArray(value)) return '';
    const count = Number(value[0]);
    return '<b>' + encodeHtml(params.name) + '</b>: ' + regionalFormat.number(count, 0) + messages(count)
        + ' · ' + regionalFormat.numberFloored(Number(value[1]), 2) + '%';
}

// The name is the label's plain text and the number its rich part (ChatTreemapComponent.CountRichKey), so the layout
// callback below can hide the name alone: its font size reaches the plain text only. A "{" in a name would open a rich
// part of its own, so the label writes it full-width; the tooltip keeps the name as it is.
const CHAT_TILE_COUNT_OPEN = '\n{count|';

export function chatTileLabel(params) {
    const value = params.value;
    return String(params.name).replaceAll('{', '\uFF5B') + CHAT_TILE_COUNT_OPEN
        + regionalFormat.number(Number(Array.isArray(value) ? value[0] : value), 0) + '}';
}

// ChatTreemapComponent.LabelFontSize, LabelLineHeight and LabelPaddingPx, and EChartSaving.FontFamily.
const CHAT_TILE_LABEL = { fontSize: 13, lineHeight: 18, padding: 5 };
const CHAT_TILE_FONT_FAMILY = '"Twemoji Country Flags", "Microsoft YaHei", sans-serif';
// A layout callback can neither drop a label nor change its text, so a label with no room is moved off the chart.
const OFF_THE_CHART_PX = 100000;
let chatTileMeasure;

// Neither the name nor the number is ever cut: a tile names its chat and its number when both fit whole, only the
// number when the name does not, and nothing when the number does not either; the tooltip has both.
export function chatTileLabelLayout(params) {
    const { fontSize, lineHeight, padding } = CHAT_TILE_LABEL;
    chatTileMeasure ??= document.createElement('canvas').getContext('2d');
    chatTileMeasure.font = fontSize + 'px ' + CHAT_TILE_FONT_FAMILY;
    const text = String(params.text);
    const cut = text.lastIndexOf(CHAT_TILE_COUNT_OPEN);
    const name = text.slice(0, cut);
    const number = text.slice(cut + CHAT_TILE_COUNT_OPEN.length, -1);
    const width = params.rect.width - 2 * padding;
    const height = params.rect.height - 2 * padding;
    if (chatTileMeasure.measureText(number).width > width || height < lineHeight)
        return { fontSize: 0, dy: OFF_THE_CHART_PX };
    if (chatTileMeasure.measureText(name).width > width || height < 2 * lineHeight)
        return { fontSize: 0 };
    return {};
}
