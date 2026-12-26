(function () {
    // ApexCharts zooms every chart of a group but marks only the one whose toolbar was used as zoomed, and its reset
    // skips a chart without that mark: the neighbours, a strip without a toolbar among them, would stay zoomed in.
    function markGroupZoomed(chart, range) {
        var xaxis = range && range.xaxis;
        if (!xaxis || xaxis.min === undefined || xaxis.min === null || !chart.w.config.chart.group)
            return;

        chart.getSyncedCharts().forEach(function (synced) {
            synced.w.interact.zoomed = true;
        });
    }

    window.apexGlobals.onChartEvent('zoomed', markGroupZoomed);
})();
