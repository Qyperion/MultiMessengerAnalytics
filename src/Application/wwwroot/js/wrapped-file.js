// Turns the slides of a saved deck, which has no app behind it: the page's own keys and buttons, done in the browser.
(function () {
    var page = document.querySelector('.wrapped-page');
    var deck = document.querySelector('.wrapped-deck');
    var slides = document.querySelectorAll('template');
    var sections = document.querySelectorAll('.wrapped-progress-section');
    var segments = Array.from(document.querySelectorAll('.wrapped-progress-segment'));
    var previous = document.querySelector('.wrapped-chevron--prev');
    var next = document.querySelector('.wrapped-chevron--next');
    var last = slides.length - 1;
    var current = -1;

    var show = function (index) {
        // The deck's keys go on after a button is pressed, the one that hides at either end included.
        page.focus();
        index = Math.max(0, Math.min(last, index));
        if (index === current) return;
        current = index;

        // A fresh copy each time, so its blocks rise and its numbers count up again, as in the app.
        var shown = deck.querySelector('.wrapped-slide');
        if (shown) shown.remove();
        deck.prepend(slides[index].content.cloneNode(true));

        segments.forEach(function (segment, position) {
            segment.classList.toggle('is-done', position < index);
            segment.classList.toggle('is-current', position === index);
        });
        sections.forEach(function (section) {
            section.classList.toggle('is-current', section.contains(segments[index]));
        });
        previous.hidden = index === 0;
        next.hidden = index === last;
    };
    var step = function (by) {
        return function () { show(current + by); };
    };

    previous.addEventListener('click', step(-1));
    next.addEventListener('click', step(1));
    document.querySelector('.wrapped-nav-zone--prev').addEventListener('click', step(-1));
    document.querySelector('.wrapped-nav-zone--next').addEventListener('click', step(1));
    sections.forEach(function (section) {
        var label = section.querySelector('button');
        if (label) label.addEventListener('click', function () {
            show(segments.indexOf(section.querySelector('.wrapped-progress-segment')));
        });
    });
    // The poster's only button replays the deck; it comes and goes with its slide.
    deck.addEventListener('click', function (event) {
        if (event.target.closest('.wrapped-poster__actions button')) show(0);
    });

    var keys = {
        ArrowLeft: step(-1),
        PageUp: step(-1),
        ArrowRight: step(1),
        PageDown: step(1),
        ' ': step(1),
        Enter: step(1),
        Home: function () { show(0); },
        End: function () { show(last); }
    };
    document.addEventListener('keydown', function (event) {
        var pressesControl = (event.key === 'Enter' || event.key === ' ') && event.target.closest('button, a');
        if (event.ctrlKey || event.altKey || event.metaKey || pressesControl || !keys[event.key]) return;
        event.preventDefault();
        keys[event.key]();
    });

    window.wrappedDeck.attach(page);
    show(0);
})();
