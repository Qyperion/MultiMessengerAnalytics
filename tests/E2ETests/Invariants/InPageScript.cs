namespace MultiMessengerAnalytics.E2ETests.Invariants;

/// <summary>What a test reads from the page in one call: added to every document before its own scripts, as
/// <c>window.__e2e</c>.</summary>
internal static class InPageScript
{
    /// <summary>The words and shapes no text of the app should hold: a value the code failed to compute or format, an
    /// unfilled placeholder, a type's name. A number in exponent form counts only standing alone, not as a piece of a
    /// hyphenated id such as a GUID nor as the tail of an id cut short with an ellipsis; “∞×”, a ratio to nothing, is
    /// written on purpose.</summary>
    public const string BadTextPattern =
        @"\b(?:NaN|undefined|Infinity|null)\b|∞(?!×)|(?<![\w.…-])-?\d+(?:[.,]\d+)?[eE][+-]?\d+(?![\w-])|\{\d+\}|\bSystem\.[A-Z]|\bMultiMessengerAnalytics\.";

    public const string Source = """
        (() => {
            if (window.__e2e) return;
            let lastMutation = performance.now();
            new MutationObserver(() => { lastMutation = performance.now(); })
                .observe(document, { subtree: true, childList: true, attributes: true, characterData: true });

            const badText = new RegExp(String.raw`__BAD_TEXT__`);
            const shown = el => !!el && el.getClientRects().length > 0 && getComputedStyle(el).visibility !== 'hidden';
            const textOf = el => (el.innerText || '').replace(/\s+/g, ' ').trim();
            const busySelector = '.ant-spin-spinning, .ant-skeleton-active, .period-counting, .wrapped-loading';
            const busy = () => [...document.querySelectorAll(busySelector)].filter(shown);

            const topStrip = () => [...document.querySelectorAll('.full-width-flex-tabs')].find(shown) || null;
            const tabsOf = strip => strip ? [...strip.querySelectorAll(':scope > .ant-tabs-nav .ant-tabs-tab')] : [];
            const activePaneOf = strip => strip
                ? [...strip.querySelectorAll('.ant-tabs-tabpane-active')].find(pane => pane.closest('.ant-tabs') === strip) || null
                : null;
            // A tab's own content starts with the "On this page" strip; a tab that groups others holds only their strip.
            const subStrip = () => {
                const pane = activePaneOf(topStrip());
                if (!pane || [...pane.children].some(child => child.classList.contains('page-contents'))) return null;
                return [...pane.children].find(child => child.classList.contains('ant-tabs')) || null;
            };
            const strips = () => [topStrip(), subStrip()];
            const leafPane = () => {
                const [top, sub] = strips();
                return activePaneOf(sub) || activePaneOf(top) || document.querySelector('.wrapped-page') || document.querySelector('.ant-layout-content') || document.body;
            };
            const describeTabs = strip => tabsOf(strip).map(tab => ({ text: textOf(tab), active: tab.classList.contains('ant-tabs-tab-active') }));
            const click = el => (el.querySelector('input') || el.querySelector('.ant-tabs-tab-btn') || el).click();

            const switchGroups = () => {
                const pane = leafPane();
                const treeStrips = strips();
                const groups = [];
                const add = (kind, element, options, isChecked, isDisabled) => {
                    const visible = options.filter(shown);
                    if (!shown(element) || visible.length < 2) return;
                    const texts = visible.map(textOf);
                    groups.push({ kind, element, options: visible, signature: kind + ':' + texts.join('|'),
                        state: visible.map((option, index) => ({ text: texts[index], checked: isChecked(option), disabled: isDisabled(option) })) });
                };
                pane.querySelectorAll('.ant-radio-group').forEach(group => add('radio', group,
                    [...group.querySelectorAll('.ant-radio-button-wrapper, .ant-radio-wrapper')],
                    option => /-checked\b/.test(option.className), option => /-disabled\b/.test(option.className)));
                pane.querySelectorAll('.ant-segmented').forEach(group => add('segmented', group,
                    [...group.querySelectorAll('.ant-segmented-item')],
                    option => option.classList.contains('ant-segmented-item-selected'), option => option.classList.contains('ant-segmented-item-disabled')));
                pane.querySelectorAll('.ant-tabs').forEach(strip => { if (!treeStrips.includes(strip)) add('tabs', strip, tabsOf(strip),
                    tab => tab.classList.contains('ant-tabs-tab-active'), tab => tab.classList.contains('ant-tabs-tab-disabled')); });
                return groups;
            };

            const cardTitleOf = el => textOf(el.closest('.ant-card')?.querySelector('.ant-card-head-title') || document.createElement('i'));
            const shownLines = () => document.body.innerText.split('\n').map(line => line.trim()).filter(Boolean);
            // A card that holds nothing at all: a block left standing where its data never came. A drawn shape without
            // text, such as a tile, is something; an empty box, such as a chart that never drew, is not.
            const sized = el => { const box = el.getBoundingClientRect(); return box.width >= 1 && box.height >= 1; };
            const emptyCards = pane => [...pane.querySelectorAll('.ant-card')].filter(shown).filter(card => {
                const body = card.querySelector(':scope > .ant-card-body');
                return !!body && shown(body) && textOf(body).length === 0 && !body.querySelector('canvas, svg, table, img')
                    && ![...body.querySelectorAll('*')].some(el => el.childElementCount === 0 && shown(el) && sized(el));
            }).map(card => cardTitleOf(card) || '(untitled)');

            window.__e2e = {
                settled: quietMilliseconds => busy().length === 0 && performance.now() - lastMutation >= quietMilliseconds,
                busy: () => busy().map(el => el.className.toString().slice(0, 80)),
                tree: () => { const [top, sub] = strips(); return { top: describeTabs(top), sub: sub ? describeTabs(sub) : null }; },
                clickTree: (level, index) => { const tab = tabsOf(strips()[level])[index]; if (!tab) return false; click(tab); return true; },
                switches: () => switchGroups().map(group => ({ kind: group.kind, signature: group.signature, options: group.state })),
                pickSwitch: (signature, index) => {
                    const group = switchGroups().find(candidate => candidate.signature === signature);
                    if (!group || !group.options[index]) return false;
                    click(group.options[index]);
                    return true;
                },
                emptyCards: () => emptyCards(leafPane()),
                naming: words => {
                    const named = new RegExp(String.raw`\b(?:` + words.join('|') + String.raw`)\b`);
                    return [...new Set(shownLines().filter(line => named.test(line)))].slice(0, 10).map(line => line.slice(0, 160));
                },
                linksTo: routes => [...new Set([...document.querySelectorAll('a[href]')].filter(link => link.origin === location.origin && routes.includes(link.pathname))
                    .map(link => `“${textOf(link)}” → ${link.pathname}`))],
                facts: () => {
                    const pane = leafPane();
                    const lines = shownLines();
                    const svgText = [...document.querySelectorAll('svg text')].filter(shown).map(text => text.textContent.trim()).filter(Boolean);
                    const charts = [...document.querySelectorAll('[_echarts_instance_], .apexcharts-canvas')].filter(chart => chart.getClientRects().length > 0);
                    const flat = chart => { const box = chart.getBoundingClientRect(); return box.width < 1 || box.height < 1; };
                    const reconnect = document.getElementById('components-reconnect-modal');
                    return {
                        address: location.pathname + location.search,
                        failedCharts: [...document.querySelectorAll('.safe-echart__failed')].filter(shown).map(cardTitleOf),
                        flatCharts: charts.filter(flat).map(chart => (chart.hasAttribute('_echarts_instance_') ? 'ECharts' : 'ApexCharts') + ' in “' + cardTitleOf(chart) + '”'),
                        badText: [...new Set([...lines, ...svgText].filter(line => badText.test(line)))].slice(0, 10).map(line => line.slice(0, 160)),
                        isEmpty: textOf(pane).length === 0 && !pane.querySelector('canvas, svg, table, img'),
                        busy: busy().map(el => el.className.toString().slice(0, 80)),
                        pageWidth: document.documentElement.scrollWidth,
                        viewportWidth: window.innerWidth,
                        isReconnecting: !!reconnect && getComputedStyle(reconnect).display !== 'none',
                        missingDataNotes: [...pane.querySelectorAll('.missing-data-note')].filter(shown).length,
                        emptyCards: emptyCards(pane),
                    };
                },
            };
        })();
        """;

    public static string Script { get; } = Source.Replace("__BAD_TEXT__", BadTextPattern, StringComparison.Ordinal);
}
