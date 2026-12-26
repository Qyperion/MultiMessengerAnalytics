// Partial periods, and the white that hollow points and hatches are filled with, come from
// ApexChartOptionsFactory.MarkPartialPeriods on the tooltip's x formatter. With forecast points ApexCharts draws every
// line twice, solid and dashed; this re-clips both copies per series around them. The mark of a capped value axis rides on
// the same formatter (ApexChartOptionsFactory.CapValueAxis): ApexCharts leaves a line some room over the plot, so its lines
// are cut at the plot's top here, with partial periods or without.
(function () {
    var svgNs = 'http://www.w3.org/2000/svg';
    var hollowPointRadius = 5;
    var hatchSpacing = 6;
    var hatchStripeWidth = 2;
    var farOutside = 100000;

    function marksOf(w) {
        var format = w.config.tooltip && w.config.tooltip.x && w.config.tooltip.x.formatter;
        return typeof format === 'function' ? { notes: format.partialPeriods, capped: !!format.cappedAxis } : {};
    }

    function partialIndexes(w, notes, seriesIndex) {
        var labels = window.apexTooltip.labelsOf(w);
        var ownNotes = notes.series[w.globals.seriesNames[seriesIndex]] || {};
        var indexes = [];
        for (var i = 0; i < labels.length; i++)
            if (notes.labels[labels[i]] || ownNotes[labels[i]])
                indexes.push(i);
        return indexes;
    }

    function hasValue(values, index) {
        return index >= 0 && index < values.length && values[index] !== null && values[index] !== undefined;
    }

    function replaceDef(defs, element) {
        var old = document.getElementById(element.id);
        if (old)
            old.remove();
        defs.appendChild(element);
        return 'url(#' + element.id + ')';
    }

    function svg(name, attributes) {
        var element = document.createElementNS(svgNs, name);
        for (var key in attributes)
            element.setAttribute(key, attributes[key]);
        return element;
    }

    // Under a capped axis nothing shows above the plot; else a line on the maximum keeps its whole width.
    function clipPath(defs, id, ranges, height, capped) {
        var top = capped ? 0 : -height;
        var clip = svg('clipPath', { id: id });
        ranges.forEach(function (range) {
            clip.appendChild(svg('rect', {
                x: range[0], y: top, width: Math.max(0, range[1] - range[0]), height: 2 * height - top
            }));
        });
        return replaceDef(defs, clip);
    }

    // The sides ApexCharts cuts its own lines at: the plot and room for half a line's width beside it.
    function plotSides(w) {
        var mask = document.getElementById('gridRectMask' + w.globals.cuid);
        var room = mask && mask.querySelector('rect');
        if (!room)
            return null;

        var from = Number(room.getAttribute('x'));
        return [from, from + Number(room.getAttribute('width'))];
    }

    // Zoomed in, a chart keeps the points beside its plot, and a line to them would run over the axis labels.
    function within(ranges, sides) {
        return !sides ? ranges : ranges
            .map(function (range) { return [Math.max(range[0], sides[0]), Math.min(range[1], sides[1])]; })
            .filter(function (range) { return range[1] > range[0]; });
    }

    function outside(ranges) {
        var sorted = ranges.slice().sort(function (a, b) { return a[0] - b[0]; });
        var gaps = [];
        var from = -farOutside;
        sorted.forEach(function (range) {
            gaps.push([from, range[0]]);
            from = Math.max(from, range[1]);
        });
        gaps.push([from, farOutside]);
        return gaps;
    }

    function cutLine(w, defs, seriesEl, seriesIndex) {
        var cuid = w.globals.cuid;
        var sides = plotSides(w);
        if (!sides)
            return;

        var clip = clipPath(defs, 'cappedLine' + cuid + '-' + seriesIndex, [sides], w.globals.gridHeight, true);
        seriesEl.querySelectorAll('[clip-path="url(#gridRectMask' + cuid + ')"]').forEach(function (path) {
            path.setAttribute('clip-path', clip);
        });
    }

    function dashLine(w, defs, seriesEl, seriesIndex, indexes, capped) {
        var values = w.globals.series[seriesIndex] || [];
        var xs = w.globals.seriesXvalues[seriesIndex] || [];
        var ranges = [];
        indexes.forEach(function (index) {
            if (!hasValue(values, index))
                return;
            if (hasValue(values, index - 1))
                ranges.push([xs[index - 1], xs[index]]);
            if (hasValue(values, index + 1))
                ranges.push([xs[index], xs[index + 1]]);
        });

        var cuid = w.globals.cuid;
        var dashed = seriesEl.querySelectorAll('[clip-path="url(#forecastMask' + cuid + ')"]');
        var solid = seriesEl.querySelectorAll('[clip-path="url(#nonForecastMask' + cuid + ')"]');
        var height = w.globals.gridHeight;
        var sides = plotSides(w);
        var dashedClip = clipPath(defs, 'partialDash' + cuid + '-' + seriesIndex, within(ranges, sides), height, capped);
        var solidClip = clipPath(defs, 'partialSolid' + cuid + '-' + seriesIndex, within(outside(ranges), sides), height, capped);
        dashed.forEach(function (path) { path.setAttribute('clip-path', dashedClip); });
        solid.forEach(function (path) { path.setAttribute('clip-path', solidClip); });
    }

    // Inside the series' markers group, which ApexCharts shows only once the line has finished drawing.
    function hollowPoints(w, seriesEl, seriesIndex, indexes, background, capped) {
        var values = w.globals.series[seriesIndex] || [];
        var xs = w.globals.seriesXvalues[seriesIndex] || [];
        var ys = w.globals.seriesYvalues[seriesIndex] || [];
        var sides = plotSides(w);
        var parent = seriesEl.querySelector('.apexcharts-series-markers-wrap') || seriesEl;
        indexes.forEach(function (index) {
            if (!hasValue(values, index) || typeof xs[index] !== 'number' || typeof ys[index] !== 'number')
                return;
            if (capped && ys[index] < 0)
                return;
            if (sides && (xs[index] < sides[0] || xs[index] > sides[1]))
                return;
            parent.appendChild(svg('circle', {
                'class': 'partial-period-point',
                cx: xs[index], cy: ys[index], r: hollowPointRadius,
                fill: background, stroke: w.globals.colors[seriesIndex], 'stroke-width': 2, 'pointer-events': 'none'
            }));
        });
    }

    // ApexCharts fades and dashes the last bar of a chart with forecast points; it gets the look of the first one back.
    function restoreLastBar(seriesEl) {
        var bars = seriesEl.querySelectorAll('path.apexcharts-bar-area');
        if (bars.length === 0)
            return;

        var last = bars[0];
        bars.forEach(function (bar) {
            if (Number(bar.getAttribute('j')) > Number(last.getAttribute('j')))
                last = bar;
        });
        var reference = bars[0] === last ? null : bars[0];
        ['fill-opacity', 'stroke-dasharray', 'stroke-width'].forEach(function (name) {
            if (reference && reference.hasAttribute(name))
                last.setAttribute(name, reference.getAttribute(name));
            else
                last.removeAttribute(name);
        });
    }

    // A bar without a value has no height, and an outline would leave a dash on the axis.
    function hatchBars(w, defs, seriesEl, seriesIndex, indexes, notes) {
        var values = w.globals.series[seriesIndex] || [];
        var color = w.globals.colors[seriesIndex];
        var pattern = svg('pattern', {
            id: 'partialHatch' + w.globals.cuid + '-' + seriesIndex,
            patternUnits: 'userSpaceOnUse', width: hatchSpacing, height: hatchSpacing, patternTransform: 'rotate(45)'
        });
        pattern.appendChild(svg('rect', { width: hatchSpacing, height: hatchSpacing, fill: notes.background }));
        pattern.appendChild(svg('rect', { width: hatchStripeWidth, height: hatchSpacing, fill: color }));
        var fill = replaceDef(defs, pattern);
        indexes.forEach(function (index) {
            if (!values[index])
                return;
            seriesEl.querySelectorAll('path.apexcharts-bar-area[j="' + index + '"]').forEach(function (bar) {
                bar.setAttribute('fill', fill);
                bar.setAttribute('fill-opacity', 1);
                bar.setAttribute('stroke', color);
                bar.setAttribute('stroke-width', 1);
            });

            // A label inside the bar has the color for its solid fill: white is lost among the stripes.
            var label = w.globals.dom.baseEl.querySelector('.apexcharts-datalabels[data\\:realIndex="' + seriesIndex + '"] '
                + '.apexcharts-data-labels[data\\:dlJ="' + index + '"] text');
            if (label) {
                label.setAttribute('fill', notes.labelColor);
                label.setAttribute('stroke', notes.background);
                label.setAttribute('stroke-width', 4);
                label.setAttribute('paint-order', 'stroke');
            }
        });
    }

    function mark(chart) {
        var w = chart.w;
        var marks = marksOf(w);
        var notes = marks.notes;
        var baseEl = w.globals.dom.baseEl;
        var defs = (notes || marks.capped) && baseEl ? baseEl.querySelector('defs') : null;
        if (!defs)
            return;

        for (var seriesIndex = 0; seriesIndex < w.globals.series.length; seriesIndex++) {
            var seriesEl = baseEl.querySelector('.apexcharts-series[data\\:realIndex="' + seriesIndex + '"]');
            if (!seriesEl)
                continue;

            if (!notes) {
                cutLine(w, defs, seriesEl, seriesIndex);
                continue;
            }

            var indexes = partialIndexes(w, notes, seriesIndex);
            var type = (w.config.series[seriesIndex] && w.config.series[seriesIndex].type) || w.config.chart.type;
            // A chart of columns under lines names its columns 'column'.
            if (type === 'bar' || type === 'column') {
                restoreLastBar(seriesEl);
                if (indexes.length)
                    hatchBars(w, defs, seriesEl, seriesIndex, indexes, notes);
                continue;
            }

            // A line without a partial period is clipped too, or ApexCharts would leave its last stretch dashed.
            dashLine(w, defs, seriesEl, seriesIndex, indexes, marks.capped);
            if (type === 'line')
                hollowPoints(w, seriesEl, seriesIndex, indexes, notes.background, marks.capped);
        }
    }

    window.apexGlobals.onChartEvent('mounted', mark);
    window.apexGlobals.onChartEvent('updated', mark);
})();
