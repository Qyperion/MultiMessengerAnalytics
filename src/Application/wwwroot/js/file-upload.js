// Sends the chosen files to the server, each as the body of one request, so a file of hundreds of megabytes never crosses the
// SignalR circuit. The step is told of the choice and asks for each file by its place in it, with the address to post it to.
(function () {
    window.fileUpload = {
        attach: function (input, step) {
            var controller = null;
            var chosen = [];

            var post = async function (file, address) {
                controller = new AbortController();
                var delivered = false;
                try {
                    var response = await fetch(address, {
                        method: 'POST',
                        body: file,
                        headers: { 'Content-Type': 'application/octet-stream' },
                        signal: controller.signal
                    });
                    delivered = response.ok;
                } catch (e) {
                    delivered = false;
                }
                controller = null;
                return delivered;
            };

            var onChange = async function () {
                var files = input.files ? Array.prototype.slice.call(input.files) : [];
                // Emptied so that choosing the same file again is a change too.
                input.value = '';
                if (files.length === 0) return;

                var before = chosen;
                chosen = files;
                var taken = false;
                try {
                    taken = await step.invokeMethodAsync('ChooseFiles', files.map(function (file) {
                        return { name: file.name, size: file.size };
                    }));
                } catch (e) {
                    taken = false;
                }
                if (!taken) chosen = before;
            };
            input.addEventListener('change', onChange);
            return {
                // Answers at once: the request ends only once the step has read the file.
                send: function (index, address) {
                    var file = chosen[index];
                    if (!file) return false;
                    post(file, address).then(function (delivered) {
                        step.invokeMethodAsync('ChosenFileEnded', address, delivered).catch(function () { });
                    });
                    return true;
                },
                abort: function () {
                    if (controller) controller.abort();
                },
                stop: function () {
                    input.removeEventListener('change', onChange);
                    chosen = [];
                    if (controller) controller.abort();
                }
            };
        }
    };
})();
