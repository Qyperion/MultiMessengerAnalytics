(function () {
    var row = function (html, markerColor) {
        var marker = markerColor
            ? '<span class="apexcharts-tooltip-marker" style="background-color:' + markerColor + '; width:10px; height:10px; border-radius:50%; margin-right:6px;"></span>'
            : '';
        return '<div class="apexcharts-tooltip-series-group apexcharts-active" style="display:flex;' + (markerColor ? ' align-items:center;' : '') + '">'
            + marker + '<div class="apexcharts-tooltip-text">' + html + '</div></div>';
    };

    // A category axis keeps its labels apart from the numeric positions ApexCharts plots it on.
    var labelsOf = function (w) {
        var globals = w.globals;
        return globals.categoryLabels && globals.categoryLabels.length ? globals.categoryLabels : (globals.labels || []);
    };

    window.apexTooltip = {
        labelsOf: labelsOf,

        // The label of the hovered point, for a formatter that may be given its position instead.
        labelOf: function (val, opts) {
            var labels = typeof val === 'number' && opts && opts.w ? opts.w.globals.categoryLabels : null;
            return labels && labels[opts.dataPointIndex] !== undefined ? labels[opts.dataPointIndex] : val;
        },

        // Both chart libraries insert what a tooltip formatter returns as HTML, and the names in it are user text.
        encode: function (text) {
            return String(text).replace(/[&<>"']/g, function (c) { return '&#' + c.charCodeAt(0) + ';'; });
        },

        // The shell of a custom ApexCharts tooltip in the library's own classes: a title over one row per line, the first
        // row led by the series marker when a color is given. The title and the lines come as HTML, already encoded.
        card: function (title, lines, markerColor) {
            return '<div class="apexcharts-tooltip-title" style="font-size:12px;">' + title + '</div>'
                + lines.map(function (line, index) { return row(line, index === 0 ? markerColor : null); }).join('');
        }
    };
})();
