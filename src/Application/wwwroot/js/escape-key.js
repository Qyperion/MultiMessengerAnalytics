// The maskless panel drawer never gets its own Esc. The window hears a key after Blazor's document handlers,
// so an Esc a page handler already took (defaultPrevented) is left alone.
(function () {
    window.escapeKey = {
        listen: function (panel) {
            var onKeyDown = function (event) {
                if (event.key !== 'Escape' || event.defaultPrevented) return;
                // The panel may already be released while the page is being left.
                panel.invokeMethodAsync('CloseOnEscape').catch(function () { });
            };
            window.addEventListener('keydown', onKeyDown);
            return {
                stop: function () {
                    window.removeEventListener('keydown', onKeyDown);
                }
            };
        }
    };
})();
