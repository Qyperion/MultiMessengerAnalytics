// What the desktop app's window needs from its page, as its browser control does not tell or do it. In a browser there is
// no such window, and the script does nothing.
(function () {
    if (!window.external || typeof window.external.sendMessage !== 'function') return;

    // The window takes its title from here.
    let told = null;
    const tell = function () {
        if (document.title === told) return;
        told = document.title;
        window.external.sendMessage('title:' + told);
    };
    new MutationObserver(tell).observe(document.head, { childList: true, subtree: true, characterData: true });
    tell();

    // On macOS WebKit leaves saving a file to the window, and the window has no code for it: a link to a file would open
    // the file in the app's place or do nothing. There the page hands the file to the app, which puts it into Downloads.
    if (!navigator.platform.startsWith('Mac')) return;

    const saveFile = async function (name, content) {
        const answer = await fetch('/window/save', { method: 'POST', headers: { 'File-Name': encodeURIComponent(name) }, body: content });
        if (!answer.ok) throw new Error(name + ' was not saved: ' + answer.status);
    };
    window.desktopWindow = { saveFile: saveFile };

    // The page's policy lets a script read no address but the app's own, so what a link leads to is not fetched: a blob is
    // remembered when it gets its address, and data: is taken apart here.
    const blobs = new Map();
    const createObjectURL = URL.createObjectURL;
    const revokeObjectURL = URL.revokeObjectURL;
    URL.createObjectURL = function (object) {
        const address = createObjectURL.call(URL, object);
        blobs.set(address, object);
        return address;
    };
    URL.revokeObjectURL = function (address) {
        blobs.delete(address);
        revokeObjectURL.call(URL, address);
    };
    const contentOf = function (address) {
        if (!address.startsWith('data:')) return blobs.get(address);

        const comma = address.indexOf(',');
        const body = decodeURIComponent(address.slice(comma + 1));
        return new Blob([/;\s*base64$/i.test(address.slice(0, comma)) ? Uint8Array.from(atob(body), c => c.charCodeAt(0)) : body]);
    };

    // The chart libraries save through a link of their own that nobody sees: ApexCharts calls its click(), ECharts sends
    // it the event.
    const saves = function (link) {
        const content = link.hasAttribute('download') && contentOf(link.href);
        if (!content) return false;

        saveFile(link.download, content).catch(function (error) {
            console.error(error);
            window.alert('The file was not saved to Downloads.');
        });
        return true;
    };
    const link = HTMLAnchorElement.prototype;
    const click = link.click;
    const dispatchEvent = link.dispatchEvent;
    link.click = function () {
        if (!saves(this)) click.call(this);
    };
    link.dispatchEvent = function (event) {
        return event.type === 'click' && saves(this) ? true : dispatchEvent.call(this, event);
    };
})();
