(function () {
    var tag = document.documentElement.getAttribute('data-regional-format');
    var locale;
    try {
        locale = tag ? Intl.getCanonicalLocales(tag)[0] : undefined;
    } catch (e) {
        locale = undefined;
    }

    // U+2212 whatever the locale's own sign, as NumberFormat writes it on the server.
    var MINUS = '\u2212';
    var withMinus = function (text) {
        return text.replace('-', MINUS);
    };
    var unsignedZero = function (value) {
        var number = Number(value);
        return number === 0 ? 0 : number;
    };

    window.regionalFormat = {
        // The counterpart of .NET "N<decimals>".
        number: function (value, decimals) {
            var digits = decimals || 0;
            return withMinus(unsignedZero(value).toLocaleString(locale, { minimumFractionDigits: digits, maximumFractionDigits: digits }));
        },
        // The counterpart of NumberFormat.Average.
        average: function (value) {
            var number = Number(value);
            if (number === 0)
                return window.regionalFormat.number(0, 0);
            if (Math.abs(number) < 0.01)
                return (number < 0 ? MINUS : '') + '<' + window.regionalFormat.number(0.01, 2);
            return window.regionalFormat.number(number, 2);
        },
        numberUpTo: function (value, maxDecimals) {
            return withMinus(unsignedZero(value).toLocaleString(locale, { maximumFractionDigits: maxDecimals || 0 }));
        },
        // As numberUpTo, but a value too small for its last decimal reads "<0,1", so it never passes for a zero.
        numberUpToFloored: function (value, maxDecimals) {
            var number = Number(value);
            var smallest = Math.pow(10, -(maxDecimals || 0));
            if (number !== 0 && Math.abs(number) < smallest)
                return (number < 0 ? MINUS : '') + '<' + window.regionalFormat.number(smallest, maxDecimals);
            return window.regionalFormat.numberUpTo(number, maxDecimals);
        },
        // As number, but a value too small for its last decimal reads "<0,1", so it never passes for a zero; a zero
        // carries no decimals, as NumberFormat writes it.
        numberFloored: function (value, decimals) {
            var number = Number(value);
            if (number === 0) return window.regionalFormat.number(0, 0);
            var smallest = Math.pow(10, -(decimals || 0));
            if (Math.abs(number) < smallest)
                return (number < 0 ? MINUS : '') + '<' + window.regionalFormat.number(smallest, decimals);
            return window.regionalFormat.number(number, decimals);
        },
        tooltipValue: function (value) {
            return Number(value) % 1 === 0 ? window.regionalFormat.number(value, 0) : window.regionalFormat.average(value);
        },
        // The counterpart of DurationFormat.FromSeconds: the two largest of d / h / m / s, the rest cut off.
        duration: function (seconds) {
            var total = Math.round(Number(seconds));
            if (total < 0) return MINUS + window.regionalFormat.duration(-total);
            var twoUnits = function (major, majorUnit, minor, minorUnit) {
                return minor === 0 ? major + majorUnit : major + majorUnit + ' ' + minor + minorUnit;
            };
            if (total < 60) return total + 's';
            if (total < 3600) return twoUnits(Math.floor(total / 60), 'm', total % 60, 's');
            if (total < 86400) return twoUnits(Math.floor(total / 3600), 'h', Math.floor(total % 3600 / 60), 'm');
            return twoUnits(Math.floor(total / 86400), 'd', Math.floor(total % 86400 / 3600), 'h');
        },
        // The counterpart of FormatTurnGap(toTheSecond: false), for a value already in whole minutes.
        durationToTheMinute: function (minutes) {
            var whole = Math.floor(Number(minutes));
            return whole < 1 ? '<1m' : window.regionalFormat.duration(whole * 60);
        },
        // The counterpart of .NET short date "d".
        date: function (value) {
            return value.toLocaleDateString(locale);
        }
    };
})();
