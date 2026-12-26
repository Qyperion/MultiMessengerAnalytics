// One watch per element: its work runs now and then at most once a frame whenever the boxes it watches resize or the
// nodes it watches change, until the element is stopped or found gone from the page.
(function () {
    var watches = new Map();

    var stop = function (element) {
        var release = element && watches.get(element);
        if (!release) return;
        release();
        watches.delete(element);
    };

    // Releases the watches of elements that a lost circuit never stopped.
    var stopRemoved = function () {
        watches.forEach(function (_, element) {
            if (!element.isConnected) stop(element);
        });
    };

    // watch.resized and watch.changed list the elements to observe; a change that watch.isOwnChange(record) accepts for
    // every record schedules nothing, and watch.release runs when the watch stops.
    var start = function (element, work, watch) {
        var frame = 0;

        var run = function () {
            frame = 0;
            if (!element.isConnected) return stop(element);
            work();
        };

        var schedule = function () {
            if (!frame) frame = requestAnimationFrame(run);
        };

        var resizes = new ResizeObserver(schedule);
        watch.resized.forEach(function (target) { resizes.observe(target); });

        var mutations = new MutationObserver(function (records) {
            if (!watch.isOwnChange || records.some(function (record) { return !watch.isOwnChange(record); })) schedule();
        });
        watch.changed.forEach(function (target) {
            mutations.observe(target, { childList: true, subtree: true, characterData: true });
        });

        watches.set(element, function () {
            if (frame) cancelAnimationFrame(frame);
            resizes.disconnect();
            mutations.disconnect();
            if (watch.release) watch.release();
        });

        run();
    };

    window.elementWatch = { start: start, stop: stop, stopRemoved: stopRemoved };
})();
