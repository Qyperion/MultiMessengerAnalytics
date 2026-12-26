// ApexCharts' built-in formatters print en-US numbers.
(function () {
    var isPercentChart = function (opts) {
        var type = opts && opts.w ? opts.w.config.chart.type : '';
        return type === 'pie' || type === 'donut' || type === 'polarArea';
    };
    window.apexGlobals.set('dataLabels', {
        formatter: function (val, opts) {
            if (typeof val !== 'number' || !isFinite(val)) return val;
            return isPercentChart(opts) ? window.regionalFormat.number(val, 2) + '%' : window.regionalFormat.numberUpTo(val, 3);
        }
    });
    window.apexGlobals.set('tooltip', {
        y: {
            formatter: function (val) {
                return typeof val === 'number' && isFinite(val) ? window.regionalFormat.tooltipValue(val) : val;
            }
        }
    });
})();
