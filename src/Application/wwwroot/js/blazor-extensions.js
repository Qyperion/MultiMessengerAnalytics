(function () {
    window.blazorExtensions = {
        writeCookie: function (name, value, days) {
            const date = new Date();
            date.setTime(date.getTime() + (days * 24 * 60 * 60 * 1000));
            document.cookie = name + "=" + value + "; expires=" + date.toUTCString() + "; path=/";
        },
        timeZoneId: function () {
            return Intl.DateTimeFormat().resolvedOptions().timeZone || null;
        },
        downloadFileStream: async function (fileName, contentType, streamRef) {
            const arrayBuffer = await streamRef.arrayBuffer();
            const blob = new Blob([arrayBuffer], { type: contentType });

            // Waited for, unlike a link: the caller tells the user whether the file was saved.
            if (window.desktopWindow) {
                await window.desktopWindow.saveFile(fileName, blob);
                return;
            }

            const url = URL.createObjectURL(blob);
            const link = document.createElement('a');
            link.href = url;
            link.download = fileName;
            document.body.appendChild(link);
            link.click();
            document.body.removeChild(link);
            URL.revokeObjectURL(url);
        },
        prefersReducedMotion: function () {
            return window.matchMedia('(prefers-reduced-motion: reduce)').matches;
        },
        scrollToTop: function () {
            window.scrollTo(0, 0);
        },
        scrollIntoView: function (elementId, block) {
            var containerHeight = function (element) {
                for (var parent = element.parentElement; parent; parent = parent.parentElement) {
                    if (parent.scrollHeight > parent.clientHeight && /auto|scroll/.test(getComputedStyle(parent).overflowY)) {
                        return parent.clientHeight;
                    }
                }
                return window.innerHeight;
            };
            return new Promise(function (resolve) {
                var frames = 0;
                var attempt = function () {
                    var element = document.getElementById(elementId);
                    if (element) {
                        var tall = block === 'center' && element.offsetHeight > containerHeight(element);
                        element.scrollIntoView({ block: tall ? 'start' : block });
                        resolve();
                    } else if (++frames > 30) {
                        resolve();
                    } else {
                        requestAnimationFrame(attempt);
                    }
                };
                attempt();
            });
        }
    };
})();
