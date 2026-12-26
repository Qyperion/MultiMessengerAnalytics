(function () {
    // ApexCharts centers a horizontal bar's label on the bar and, for a bar shorter than the label, starts it at the
    // axis, so the label runs over the bar's end in a color picked for the bar's fill. Such a label goes past the end
    // instead, in the axis labels' color.
    var insidePaddingPx = 4;
    var gapPx = 4;

    // A chart without axis labels has only the color ApexCharts would draw them in.
    function axisTextColor(chart) {
        var axisLabel = chart.el.querySelector('.apexcharts-xaxis-label');
        return (axisLabel && axisLabel.getAttribute('fill')) || chart.w.config.chart.foreColor;
    }

    function labelOf(el, seriesIndex, pointIndex) {
        return el.querySelector('.apexcharts-datalabels[data\\:realIndex="' + seriesIndex + '"] '
            + '.apexcharts-data-labels[data\\:dlJ="' + pointIndex + '"] text');
    }

    function moveUnfitting(chart) {
        var config = chart.w.config;
        if (config.chart.type !== 'bar' || config.chart.stacked || !config.plotOptions.bar.horizontal
            || !config.dataLabels.enabled)
            return;

        var el = chart.el;
        var color = axisTextColor(chart);
        el.querySelectorAll('path.apexcharts-bar-area').forEach(function (bar) {
            var text = labelOf(el, bar.getAttribute('index'), bar.getAttribute('j'));
            var end = parseFloat(bar.getAttribute('cx'));
            var length = Math.abs(parseFloat(bar.getAttribute('barWidth')));
            if (!text || !isFinite(end) || !isFinite(length) || !text.textContent)
                return;

            if (text.getComputedTextLength() + 2 * insidePaddingPx <= length)
                return;

            text.setAttribute('x', end + gapPx);
            text.setAttribute('text-anchor', 'start');
            text.setAttribute('fill', color);
        });
    }

    // On mirrored bars, whose value axis runs as far left of zero as right of it, ApexCharts puts a label on the side of
    // its value's sign. A zero of the left series has none, so its label would stand over the right one's bar.
    function moveLeftZeros(chart) {
        var config = chart.w.config;
        var axis = config.yaxis[0];
        if (config.chart.type !== 'bar' || !config.chart.stacked || !config.plotOptions.bar.horizontal
            || !(axis.max > 0) || axis.min !== -axis.max)
            return;

        var el = chart.el;
        el.querySelectorAll('path.apexcharts-bar-area[index="0"]').forEach(function (bar) {
            var text = labelOf(el, 0, bar.getAttribute('j'));
            if (text && Number(bar.getAttribute('val')) === 0)
                text.setAttribute('x', parseFloat(bar.getAttribute('cx')) - config.dataLabels.offsetX);
        });
    }

    window.apexGlobals.onChartEvent('mounted', moveUnfitting);
    window.apexGlobals.onChartEvent('updated', moveUnfitting);
    window.apexGlobals.onChartEvent('mounted', moveLeftZeros);
    window.apexGlobals.onChartEvent('updated', moveLeftZeros);
})();
