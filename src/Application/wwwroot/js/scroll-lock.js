// AntDesign locks the page's scroll under a modal, a drawer and an image preview with rules such as
// body:has(.ant-modal-open .ant-modal-mask). Chrome checks such a rule against the whole page on every change of it, so on
// a chat with many open tabs each chart update grew many times slower. app.css locks the scroll with rules that look
// only at body's children; the image preview is not used. A script waits for the style sheets above it, so the rules
// are there to remove.
(function () {
    for (var i = 0; i < document.styleSheets.length; i++) {
        var sheet = document.styleSheets[i];
        if (!sheet.href || sheet.href.indexOf('/_content/AntDesign/css/ant-design-blazor.css') < 0)
            continue;

        for (var j = sheet.cssRules.length - 1; j >= 0; j--) {
            var selector = sheet.cssRules[j].selectorText;
            if (selector && selector.indexOf('body:has(') === 0)
                sheet.deleteRule(j);
        }
    }
})();
