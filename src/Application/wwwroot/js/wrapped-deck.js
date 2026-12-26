// The count-up only rewrites the text node Blazor owns and ends on the server's exact text, so a later render finds
// the node it left.
(function () {
    var duration = 900;
    var reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)');

    var easeOut = function (progress) {
        return 1 - Math.pow(1 - progress, 3);
    };

    // Mutations can name one element twice (as itself and inside its parent).
    var counted = new WeakSet();

    var countUp = function (element) {
        if (counted.has(element)) return;
        counted.add(element);

        var target = Number(element.getAttribute('data-wr-count'));
        var text = Array.prototype.find.call(element.childNodes, function (node) {
            return node.nodeType === Node.TEXT_NODE && node.nodeValue.trim().length > 0;
        });
        if (!text || !isFinite(target) || target <= 0 || reducedMotion.matches) return;

        var finalText = text.nodeValue;
        var start = performance.now();
        var step = function (now) {
            if (!text.isConnected) return;
            var progress = Math.min(1, (now - start) / duration);
            text.nodeValue = progress < 1 ? window.regionalFormat.number(Math.round(target * easeOut(progress)), 0) : finalText;
            if (progress < 1) requestAnimationFrame(step);
        };
        text.nodeValue = window.regionalFormat.number(0, 0);
        requestAnimationFrame(step);
    };

    var countWithin = function (node) {
        if (node.nodeType !== Node.ELEMENT_NODE) return;
        if (node.matches('[data-wr-count]')) countUp(node);
        node.querySelectorAll('[data-wr-count]').forEach(countUp);
    };

    window.wrappedDeck = {
        attach: function (deck) {
            countWithin(deck);
            new MutationObserver(function (mutations) {
                mutations.forEach(function (mutation) {
                    mutation.addedNodes.forEach(countWithin);
                });
            }).observe(deck, { childList: true, subtree: true });

            deck.addEventListener('click', function (event) {
                if (!event.target.closest('.wrapped-calendar__day, .wrapped-clock__sector')) return;
                var zone = document.elementsFromPoint(event.clientX, event.clientY).find(function (element) {
                    return element.classList.contains('wrapped-nav-zone');
                });
                if (zone) zone.click();
            });

            // The deck's key handler cancels every key that reaches it; these go back to the browser.
            deck.addEventListener('keydown', function (event) {
                if (event.ctrlKey || event.altKey || event.metaKey || /^F\d{1,2}$/.test(event.key)) event.stopPropagation();
            });
        }
    };
})();
