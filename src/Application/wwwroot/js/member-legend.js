// Counts the member chips that fit on one line, measured on a hidden copy of the row that holds every chip.
(function () {
    var widthOf = function (element) {
        return element ? element.getBoundingClientRect().width : 0;
    };

    var fittingCount = function (row, measure) {
        var available = row.clientWidth;
        var gap = parseFloat(getComputedStyle(row).columnGap) || 0;
        var members = measure.querySelectorAll('[data-chip="member"]');
        var others = measure.querySelector('[data-chip="others"]');
        var more = widthOf(measure.querySelector('[data-chip="more"]'));
        var used = widthOf(measure.querySelector('[data-chip="all"]')) + (others ? gap + widthOf(others) : 0);
        var count = 0;
        for (; count < members.length; count++) {
            var next = used + gap + widthOf(members[count]);
            var foldedRest = count + 1 < members.length ? gap + more : 0;
            if (next + foldedRest > available) break;
            used = next;
        }
        return count;
    };

    var attach = function (legend, component) {
        window.elementWatch.stop(legend);
        var row = legend.querySelector('.member-color-legend__chips');
        var measure = legend.querySelector('.member-color-legend__measure');
        if (!row || !measure) return;

        var reported = -1;

        var fit = function () {
            if (!row.clientWidth) return;
            var count = fittingCount(row, measure);
            if (count === reported) return;
            reported = count;
            // The component may already be released while the page is being left.
            component.invokeMethodAsync('FitChips', count).catch(function () { });
        };

        // The copy changes size when the names change and when the web font arrives after the first measure.
        window.elementWatch.start(legend, fit, { resized: [row, measure], changed: [measure] });
    };

    window.memberLegend = { attach: attach, detach: window.elementWatch.stop };
})();
