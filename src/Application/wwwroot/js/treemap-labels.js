(function () {
    // ApexCharts cuts a label that is too long and turns one on its side to fit a tall tile, and lets a label of a
    // low tile run past its edges; a tile without a label is read from its tooltip and the table under the tree.
    var edgePx = 2;

    function isCutOrTurned(labels, text) {
        return /\.{3}$/.test(text.textContent) || /rotate/.test(labels.getAttribute('transform') || '');
    }

    function fitsTile(rect, text) {
        var tile = rect.getBBox();
        var box = text.getBBox();
        return box.x >= tile.x + edgePx && box.y >= tile.y + edgePx
            && box.x + box.width <= tile.x + tile.width - edgePx
            && box.y + box.height <= tile.y + tile.height - edgePx;
    }

    function dropUnfitting(chart) {
        if (chart.w.config.chart.type !== 'treemap')
            return;

        chart.el.querySelectorAll('rect.apexcharts-treemap-rect').forEach(function (rect) {
            var labels = rect.nextElementSibling;
            if (!labels || !labels.classList.contains('apexcharts-data-labels'))
                return;

            var text = labels.querySelector('text');
            if (!text)
                return;

            labels.style.display = isCutOrTurned(labels, text) || !fitsTile(rect, text) ? 'none' : '';
        });
    }

    window.apexGlobals.onChartEvent('mounted', dropUnfitting);
    window.apexGlobals.onChartEvent('updated', dropUnfitting);
})();
