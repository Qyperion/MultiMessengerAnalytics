// Ctrl+K belongs to the address bar in Chrome, so the page takes it while the finder's field is on screen; by its key
// code, so a Cyrillic layout gives it too. The arrows, Enter and Esc in the field go to the finder instead of the caret.
// The server never writes the field, so a slow round trip cannot drop a letter: this module empties it when the search
// ends — Esc, a chat or a list opened by Enter, a click on a chat or on a list's button.
(function () {
    var finderKeys = ['ArrowDown', 'ArrowUp', 'Enter', 'Escape'];

    // A confirmation comes as a modal or as a Popconfirm, the one popover with a row of buttons.
    var dialogIsOpen = function () {
        var modalIsOpen = Array.prototype.some.call(document.querySelectorAll('.ant-modal-wrap'), function (wrap) {
            return getComputedStyle(wrap).display !== 'none';
        });
        return modalIsOpen || Array.prototype.some.call(document.querySelectorAll('.ant-popover-buttons'), function (buttons) {
            return buttons.getClientRects().length > 0;
        });
    };

    var revealActive = function (root) {
        requestAnimationFrame(function () {
            var active = root.querySelector('.chat-finder__hit--active, .chat-finder__more--active');
            if (active) active.scrollIntoView({ block: 'nearest' });
        });
    };

    window.chatFinder = {
        attach: function (root, finder) {
            var field = root.querySelector('.chat-finder__input');

            var letGo = function () {
                field.value = '';
                field.blur();
            };

            var onDocumentKeyDown = function (event) {
                if (event.code !== 'KeyK' || !(event.ctrlKey || event.metaKey) || event.altKey || event.shiftKey) return;
                // Hidden with the top bar on the Wrapped deck, disabled until the chat list arrives.
                if (field.offsetParent === null || field.disabled || dialogIsOpen()) return;
                event.preventDefault();
                field.focus();
                field.select();
            };

            var onFieldKeyDown = function (event) {
                if (finderKeys.indexOf(event.key) < 0 || event.isComposing) return;
                event.preventDefault();
                // Esc lets go at once: the answer can come after the next letters are typed.
                var dropped = event.key === 'Escape';
                if (dropped) letGo();
                finder.invokeMethodAsync('OnFinderKey', event.key)
                    .then(function (searchEnded) {
                        if (!searchEnded) revealActive(root);
                        else if (!dropped) letGo();
                    })
                    .catch(function () { });
            };

            var onRootClick = function (event) {
                if (event.target.closest('.chat-finder__hit, .chat-finder__more')) letGo();
            };

            var onDocumentMouseDown = function (event) {
                if (!root.classList.contains('chat-finder--open') || root.contains(event.target)) return;
                finder.invokeMethodAsync('CloseFinder').catch(function () { });
            };

            // Tab gives the focus to the page, which the open list would cover. A click on a row gives it to nothing
            // (no related target) and is left to its own handler.
            var onRootFocusOut = function (event) {
                if (!root.classList.contains('chat-finder--open') || !event.relatedTarget || root.contains(event.relatedTarget)) return;
                finder.invokeMethodAsync('CloseFinder').catch(function () { });
            };

            document.addEventListener('keydown', onDocumentKeyDown);
            document.addEventListener('mousedown', onDocumentMouseDown);
            field.addEventListener('keydown', onFieldKeyDown);
            root.addEventListener('click', onRootClick);
            root.addEventListener('focusout', onRootFocusOut);
            return {
                stop: function () {
                    document.removeEventListener('keydown', onDocumentKeyDown);
                    document.removeEventListener('mousedown', onDocumentMouseDown);
                    field.removeEventListener('keydown', onFieldKeyDown);
                    root.removeEventListener('click', onRootClick);
                    root.removeEventListener('focusout', onRootFocusOut);
                }
            };
        }
    };
})();
