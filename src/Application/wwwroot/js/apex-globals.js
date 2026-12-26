// ApexCharts merges window.Apex into every chart, below each chart's own options, and keeps an existing window.Apex
// when it loads; Blazor-ApexCharts' own empty events object leaves a global event handler be.
(function () {
    var config = function () {
        return window.Apex = window.Apex || {};
    };
    var chartConfig = function () {
        return config().chart = config().chart || {};
    };

    // ApexCharts takes one function per event, and several scripts listen to the same one.
    var handlers = {};

    window.apexGlobals = {
        set: function (option, value) {
            config()[option] = value;
        },
        setChart: function (option, value) {
            chartConfig()[option] = value;
        },
        onChartEvent: function (event, handler) {
            var chart = chartConfig();
            var events = chart.events = chart.events || {};
            if (!handlers[event]) {
                var list = handlers[event] = [];
                events[event] = function () {
                    for (var i = 0; i < list.length; i++)
                        list[i].apply(this, arguments);
                };
            }
            handlers[event].push(handler);
        }
    };
})();
