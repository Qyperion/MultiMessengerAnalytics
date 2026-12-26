
// Added to js/desktop-window.js for the check alone. It walks the app from inside the window and tells what it sees by
// requests to the app's own server, whose log keeps their addresses. Each step is marked as begun before it is taken, so
// a step that costs the window its page is not taken again after a restart.
(function () {
    if (!window.external || typeof window.external.sendMessage !== 'function') return;

    const stepKey = 'probe-step';
    const sleep = ms => new Promise(resolve => setTimeout(resolve, ms));
    const tell = (what, facts) => fetch('/probe?' + new URLSearchParams({ what, ...facts })).catch(() => {});
    const until = async (find, seconds, what) => {
        for (const end = Date.now() + seconds * 1000; Date.now() < end; await sleep(200)) {
            const found = find();
            if (found) return found;
        }
        throw new Error('nothing after ' + seconds + ' s: ' + what);
    };
    const button = text => [...document.querySelectorAll('button')].find(b => b.textContent.trim() === text);
    const topTabs = () => [...document.querySelectorAll('.full-width-flex-tabs > .ant-tabs-nav .ant-tabs-tab')];
    const chart = () => [...document.querySelectorAll('canvas, svg.apexcharts-svg')].filter(c => c.getBoundingClientRect().width > 0);

    window.addEventListener('error', e => tell('error', { message: e.message }));
    window.addEventListener('unhandledrejection', e => tell('error', { message: String(e.reason) }));
    document.addEventListener('securitypolicyviolation', e => tell('csp', { directive: e.violatedDirective, uri: e.blockedURI.slice(0, 80) }));

    const openChat = async () => {
        Blazor.navigateTo('/dialogs/1002/statistics');
        await until(() => topTabs().length > 5, 60, 'the tabs of the chat');
        await sleep(2000);
    };
    const openTab = async name => {
        const tab = await until(() => topTabs().find(t => t.textContent.includes(name)), 10, name);
        (tab.querySelector('.ant-tabs-tab-btn') || tab).click();
        await sleep(2500);
    };

    const saveFromMenu = async item => {
        (await until(() => document.querySelector('.apexcharts-menu-item.' + item), 10, 'the menu of a chart')).dispatchEvent(new MouseEvent('click', { bubbles: true }));
        await sleep(3000);
    };

    // The system opens a file dialog for a real click alone, so the script outside makes it: it is told where.
    const importExport = async () => {
        const way = title => [...document.querySelectorAll('button.sign-in-way')].find(b => b.querySelector('.sign-in-way__title').textContent.trim() === title);
        way('Telegram').click();
        (await until(() => way('Import an export'), 10, 'the import')).click();
        const choose = await until(() => [...document.querySelectorAll('button, label')].find(b => b.textContent.trim() === 'Choose result.json'), 10, 'the file button');
        await sleep(1000);
        choose.scrollIntoView({ block: 'end' });
        await sleep(500);
        const place = choose.getBoundingClientRect();
        await tell('choose', { x: Math.round(place.x + place.width / 2), y: Math.round(place.y + place.height / 2) });
        await until(() => document.body.innerText.includes('The export is imported'), 40, 'the import');
        await tell('imported', { text: document.body.innerText.match(/Messages\s+([\d,]+)/)?.[1] });
    };

    const steps = [
        async function look() {
            await tell('window', {
                size: innerWidth + 'x' + innerHeight, screen: screen.width + 'x' + screen.height, ratio: devicePixelRatio,
                title: document.title, agent: navigator.userAgent, zone: Intl.DateTimeFormat().resolvedOptions().timeZone,
            });
        },
        async function saveMessages() {
            await openChat();
            (await until(() => button('Export messages'), 10, 'the export')).click();
            const said = await until(() => document.querySelector('.ant-notification-notice'), 20, 'a word on the export');
            await tell('said', { text: said.innerText.trim() });
        },
        // The second file of a name gets a number.
        async function saveApexCsv() {
            await openChat();
            await openTab('Trends');
            await saveFromMenu('exportCSV');
            await saveFromMenu('exportCSV');
        },
        async function saveApexPng() {
            await saveFromMenu('exportPNG');
        },
        async function saveApexSvg() {
            await saveFromMenu('exportSVG');
        },
        async function saveEChartsPng() {
            await openTab('Time');
            const charts = await import('/_content/BlazorECharts/js/echarts-6.1.0.js');
            const withButton = () => [...document.querySelectorAll('[_echarts_instance_]')]
                .map(element => charts.getInstanceByDom(element)?.getZr().storage.getDisplayList().find(shape => shape.parent?.__title || shape.__title))
                .find(shape => shape);
            (await until(withButton, 10, 'the button of a chart')).trigger('click', {});
            await sleep(3000);
        },
        async function walk() {
            await openChat();
            for (const name of topTabs().map(t => t.textContent.trim())) {
                await openTab(name);
                await tell('tab', { name, charts: chart().length, failed: document.querySelectorAll('.chart-failed, .safe-echart__failed').length });
            }
        },
        async function openLink() {
            Blazor.navigateTo('/dashboard');
            const link = await until(() => document.querySelector('a[href^="https://github.com"]'), 20, 'the link to GitHub');
            await sleep(1000);
            link.click();
            await sleep(3000);
        },
    ];

    (async function () {
        await until(() => window.Blazor && document.querySelector('.home-profile__name, .saved-account__main, .sign-in-way'), 60, 'a page');
        await sleep(1500);
        const account = document.querySelector('button.saved-account__main');
        if (account) {
            await tell('signing in', {});
            account.click();
            await until(() => document.querySelector('.home-profile__name'), 30, 'Home');
            await sleep(1500);
        } else if (document.querySelector('.sign-in-way')) {
            return importExport();
        }

        for (let step; (step = Number(localStorage.getItem(stepKey) || 0)) < steps.length;) {
            localStorage.setItem(stepKey, step + 1);
            await tell('begin', { step: steps[step].name });
            try {
                await steps[step]();
                await tell('end', { step: steps[step].name, at: location.pathname, title: document.title });
            } catch (e) {
                await tell('failed', { step: steps[step].name, message: String(e) });
            }
        }

        await tell('done', { at: location.pathname });
        for (;; await sleep(2000)) await tell('alive', { at: location.pathname });
    })().catch(e => tell('failed', { step: 'start', message: String(e) }));
})();
