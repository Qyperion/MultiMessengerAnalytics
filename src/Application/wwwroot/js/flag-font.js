// The flag font of fonts.css first in the chart libraries' stacks too. A canvas chart draws with what is loaded at that
// moment and does not redraw when a font arrives, so the font is loaded before the first chart.
(function () {
    var family = '"Twemoji Country Flags"';
    if (document.fonts && document.fonts.load)
        document.fonts.load('12px ' + family, String.fromCodePoint(0x1F1FA, 0x1F1E6));

    // ApexCharts' own stack after the flags.
    window.apexGlobals.setChart('fontFamily', family + ', Helvetica, Arial, sans-serif');
})();
