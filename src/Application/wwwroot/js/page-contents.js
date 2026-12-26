// Reads the sections from the rendered pane: tabs draw them in many shapes, some later than the tab itself.
// Blazor renders only the empty <nav>; everything inside it is drawn here.
(function () {
    var minSections = 3;
    var maxTitleLength = 42;
    var longTitleSeparator = ' — ';
    var rowTitleSeparator = ' / ';
    var pathSeparator = ' › ';
    var currentSectionSlack = 40;
    var scrollGap = 12;
    var menuGap = 6;
    var menuHoverDelay = 120;

    var titleControls = '.ant-radio-group, .ant-radio-wrapper, .ant-segmented, .ant-select, .ant-select-dropdown, .ant-dropdown, '
        + '.ant-popover, .ant-switch, button, input, .anticon, svg, .ant-tooltip, .hide-common-words';
    var opaqueBlocks = '.ant-tabs, .ant-drawer, .ant-modal-root, .page-contents';

    var arrowIcon = '<svg class="page-contents__path-arrow" viewBox="64 64 896 896" width="10" height="10" fill="currentColor" aria-hidden="true"><path d="M884 256h-75c-5.1 0-9.9 2.5-12.9 6.6L512 654.2 227.9 262.6c-3-4.1-7.8-6.6-12.9-6.6h-75c-6.5 0-10.3 7.4-6.5 12.7l352.6 486.1c12.8 17.6 39 17.6 51.7 0l352.6-486.1c3.9-5.3.1-12.7-6.4-12.7z"/></svg>';
    var listIcon = '<svg viewBox="64 64 896 896" width="14" height="14" fill="currentColor" aria-hidden="true"><path d="M912 192H328c-4.4 0-8 3.6-8 8v56c0 4.4 3.6 8 8 8h584c4.4 0 8-3.6 8-8v-56c0-4.4-3.6-8-8-8zm0 284H328c-4.4 0-8 3.6-8 8v56c0 4.4 3.6 8 8 8h584c4.4 0 8-3.6 8-8v-56c0-4.4-3.6-8-8-8zm0 284H328c-4.4 0-8 3.6-8 8v56c0 4.4 3.6 8 8 8h584c4.4 0 8-3.6 8-8v-56c0-4.4-3.6-8-8-8zM104 228a56 56 0 10112 0 56 56 0 10-112 0zm0 284a56 56 0 10112 0 56 56 0 10-112 0zm0 284a56 56 0 10112 0 56 56 0 10-112 0z"/></svg>';

    var isShown = function (element) {
        return element.getClientRects().length > 0;
    };

    // A title too long for the strip names its entry by a shorter one of its own, given on any element inside it.
    var titleOf = function (heading) {
        if (!heading) return '';
        var shortTitle = heading.querySelector('[data-contents-title]');
        if (shortTitle) return shortTitle.getAttribute('data-contents-title');
        var copy = heading.cloneNode(true);
        copy.querySelectorAll(titleControls).forEach(function (control) { control.remove(); });
        return copy.textContent.replace(/\s+/g, ' ').trim();
    };

    var cardTitleOf = function (card) {
        return titleOf(card.querySelector(':scope > .ant-card-head .ant-card-head-title'));
    };

    var nonEmpty = function (title) {
        return title.length > 0;
    };

    var stacksBlocks = function (wrapper) {
        var style = getComputedStyle(wrapper);
        if (style.display === 'block') return true;
        return (style.display === 'flex' || style.display === 'inline-flex') && style.flexDirection.indexOf('column') === 0;
    };

    // A column's cards: its own, and those of an untitled wrapper that stacks them.
    var columnCardsOf = function (column) {
        var cards = [];
        Array.prototype.forEach.call(column.children, function (child) {
            if (child.matches('.ant-card')) cards.push(child);
            else if (child.matches('div') && stacksBlocks(child)) cards.push.apply(cards, child.querySelectorAll(':scope > .ant-card'));
        });
        return cards;
    };

    var rowColumnsOf = function (row) {
        return Array.prototype.map.call(row.querySelectorAll(':scope > .ant-col'), columnCardsOf);
    };

    // Null for a block that is no section itself; undefined for an untitled wrapper, which is looked through.
    var titlesOf = function (block) {
        if (block.matches('.ant-card')) return [cardTitleOf(block)];
        if (block.matches('.ant-row')) return [].concat.apply([], rowColumnsOf(block)).map(cardTitleOf);
        if (block.matches('section')) {
            var heading = block.querySelector(':scope > .stat-section-title, :scope > h2, :scope > header, :scope > div > .stat-section-title');
            return heading ? [titleOf(heading)] : undefined;
        }
        if (block.matches('h2.stat-section-title')) return [titleOf(block)];
        if (block.matches('.ant-table-wrapper')) return [titleOf(block.querySelector('.ant-table-title'))];
        if (block.matches('div') && stacksBlocks(block)) return undefined;
        return null;
    };

    // A row flex or grid wrapper is one block under a heading of its own; without one, each titled card in it is a section.
    var collectCards = function (block, sections) {
        if (!block.matches('div')) return;
        var heading = block.previousElementSibling;
        if (heading && heading.matches('h2.stat-section-title')) return;
        Array.prototype.forEach.call(block.querySelectorAll(':scope > .ant-card'), function (card) {
            var title = cardTitleOf(card);
            if (isShown(card) && title) sections.push({ element: card, titles: [title] });
        });
    };

    // A row whose column stacks cards is no one line of cards: each card is a section, in reading order, so the current
    // section still moves down the page.
    var collectStackedRow = function (row, sections) {
        var columns = rowColumnsOf(row);
        if (!columns.some(function (cards) { return cards.length > 1; })) return false;
        [].concat.apply([], columns)
            .filter(function (card) { return isShown(card) && cardTitleOf(card); })
            .map(function (card) { return { card: card, box: card.getBoundingClientRect() }; })
            .sort(function (left, right) { return Math.round(left.box.top) - Math.round(right.box.top) || left.box.left - right.box.left; })
            .forEach(function (placed) { sections.push({ element: placed.card, titles: [cardTitleOf(placed.card)] }); });
        return true;
    };

    var collectSections = function (container, sections) {
        Array.prototype.forEach.call(container.children, function (block) {
            if (!isShown(block) || block.matches(opaqueBlocks)) return;
            if (block.matches('.ant-row') && collectStackedRow(block, sections)) return;
            var titles = titlesOf(block);
            if (titles === undefined) {
                collectSections(block, sections);
            } else if (titles) {
                titles = titles.filter(nonEmpty);
                if (titles.length) sections.push({ element: block, titles: titles });
            } else {
                collectCards(block, sections);
            }
        });
        return sections;
    };

    var headOf = function (title) {
        var separator = title.indexOf(longTitleSeparator);
        return separator > 0 ? title.slice(0, separator) : title;
    };

    // A long entry drops the part after " — " from its titles, unless two titles would then read the same.
    var nameSections = function (sections) {
        var headCounts = {};
        sections.forEach(function (section) {
            section.titles.forEach(function (title) { headCounts[headOf(title)] = (headCounts[headOf(title)] || 0) + 1; });
        });
        sections.forEach(function (section) {
            var full = section.titles.join(rowTitleSeparator);
            section.title = full.length <= maxTitleLength ? full : section.titles
                .map(function (title) { return headCounts[headOf(title)] === 1 ? headOf(title) : title; })
                .join(rowTitleSeparator);
        });
        return sections;
    };

    var tabTitle = function (tab) {
        return (tab.querySelector('.ant-tabs-tab-btn') || tab).textContent.replace(/\s+/g, ' ').trim();
    };

    var pathTitlesOf = function (pane) {
        var titles = [];
        for (var current = pane; current; current = current.parentElement && current.parentElement.closest('.ant-tabs-tabpane')) {
            var tabs = current.closest('.ant-tabs');
            var activeTab = tabs && tabs.querySelector(':scope > .ant-tabs-nav .ant-tabs-tab-active');
            if (activeTab) titles.unshift(tabTitle(activeTab));
        }
        return titles;
    };

    // Over the page's last screen the line slides down to the window bottom, so the sections there still take turns.
    var currentLineOf = function (bar) {
        var line = bar.bottom + currentSectionSlack;
        var maxScroll = document.documentElement.scrollHeight - window.innerHeight;
        var slideRange = Math.min(window.innerHeight, maxScroll);
        var scrollLeft = Math.max(maxScroll - window.scrollY, 0);
        if (slideRange <= 0 || scrollLeft >= slideRange) return line;
        return line + (window.innerHeight - line) * (1 - scrollLeft / slideRange);
    };

    var sameSections = function (left, right) {
        return left.length === right.length && left.every(function (section, index) {
            return section.element === right[index].element && section.title === right[index].title;
        });
    };

    // The list of the page's tabs under the stuck strip's tab name: a copy of the hidden list Blazor renders beside the
    // strip, with the open tab and sub-tab marked. Its sub-tabs open beside it.
    var tabMenu = function (nav, pane, path) {
        var menu = null;
        var expandTimer = 0;

        var sourceOf = function () {
            var next = nav.nextElementSibling;
            return next && next.classList.contains('page-tab-menu') ? next : null;
        };

        var tabsOf = function () {
            return Array.prototype.slice.call(menu.querySelectorAll(':scope > .page-tab-menu__tab'));
        };

        var tabLinkOf = function (tab) {
            return tab.querySelector(':scope > .page-tab-menu__link');
        };

        var subLinksOf = function (tab) {
            return Array.prototype.slice.call(tab.querySelectorAll(':scope > .page-tab-menu__sub-tabs > .page-tab-menu__link'));
        };

        var isTabLink = function (link) {
            return link.parentElement.classList.contains('page-tab-menu__tab');
        };

        var markCurrent = function (link) {
            link.classList.add('page-tab-menu__link--current');
            link.setAttribute('aria-current', 'page');
        };

        var currentIn = function (links) {
            return links.filter(function (link) { return link.classList.contains('page-tab-menu__link--current'); })[0] || links[0];
        };

        // A tab without sub-tabs closes the open column.
        var expand = function (tab) {
            clearTimeout(expandTimer);
            tabsOf().forEach(function (other) {
                other.classList.toggle('page-tab-menu__tab--open', other === tab && subLinksOf(other).length > 0);
            });
        };

        var close = function (returnFocus) {
            if (!menu) return;
            clearTimeout(expandTimer);
            menu.remove();
            menu = null;
            path.setAttribute('aria-expanded', 'false');
            document.removeEventListener('pointerdown', onPointerDown, true);
            if (returnFocus) path.focus();
        };

        var onPointerDown = function (event) {
            if (!nav.contains(event.target)) close(false);
        };

        // Crossing another tab on the way to the open column must not swap the column at once.
        var onPointerOver = function (event) {
            var tab = event.target.closest('.page-tab-menu__tab');
            if (!tab) return;
            clearTimeout(expandTimer);
            if (tab.classList.contains('page-tab-menu__tab--open')) return;
            expandTimer = setTimeout(function () { if (menu) expand(tab); }, menuHoverDelay);
        };

        var focusIn = function (links, index) {
            var link = links[(index + links.length) % links.length];
            link.focus();
            if (isTabLink(link)) expand(link.parentElement);
        };

        var onKeyDown = function (event) {
            var link = event.target.closest('.page-tab-menu__link');
            if (!link) return;
            var tab = link.closest('.page-tab-menu__tab');
            var links = isTabLink(link) ? tabsOf().map(tabLinkOf) : subLinksOf(tab);
            var index = links.indexOf(link);
            switch (event.key) {
                case 'ArrowDown': focusIn(links, index + 1); break;
                case 'ArrowUp': focusIn(links, index - 1); break;
                case 'Home': focusIn(links, 0); break;
                case 'End': focusIn(links, links.length - 1); break;
                case 'ArrowRight':
                    if (!isTabLink(link) || subLinksOf(tab).length === 0) return;
                    expand(tab);
                    currentIn(subLinksOf(tab)).focus();
                    break;
                case 'ArrowLeft':
                    if (isTabLink(link)) return;
                    tabLinkOf(tab).focus();
                    break;
                case ' ': link.click(); break;
                case 'Escape': close(true); break;
                // Tab leaves from the strip's button, as if the list had never opened.
                case 'Tab': close(true); return;
                default: return;
            }
            event.preventDefault();
        };

        // Blazor follows the link on the same click, so the list goes only after it.
        var onClick = function (event) {
            if (event.target.closest('.page-tab-menu__link')) setTimeout(function () { close(false); });
        };

        var open = function (focusList) {
            var source = sourceOf();
            if (menu || !source) return;
            menu = source.cloneNode(true);
            menu.hidden = false;
            menu.style.left = path.offsetLeft + 'px';
            menu.style.top = path.offsetTop + path.offsetHeight + menuGap + 'px';
            nav.appendChild(menu);

            var titles = pathTitlesOf(pane);
            tabsOf().forEach(function (tab) {
                if (tabLinkOf(tab).dataset.title !== titles[0]) return;
                markCurrent(tabLinkOf(tab));
                subLinksOf(tab).forEach(function (subLink) {
                    if (subLink.dataset.title === titles[1]) markCurrent(subLink);
                });
                expand(tab);
            });

            menu.addEventListener('pointerover', onPointerOver);
            menu.addEventListener('keydown', onKeyDown);
            menu.addEventListener('click', onClick);
            document.addEventListener('pointerdown', onPointerDown, true);
            path.setAttribute('aria-expanded', 'true');
            if (focusList) currentIn(tabsOf().map(tabLinkOf)).focus();
        };

        // A click from the keyboard (Enter, Space) has no pointer detail and takes the focus into the list.
        path.addEventListener('click', function (event) {
            if (menu) close(false);
            else open(event.detail === 0);
        });
        path.addEventListener('keydown', function (event) {
            if (event.key === 'ArrowDown') {
                event.preventDefault();
                if (menu) currentIn(tabsOf().map(tabLinkOf)).focus();
                else open(true);
            } else if (event.key === 'Escape' || event.key === 'Tab') {
                close(event.key === 'Escape');
            }
        });

        return { close: close };
    };

    // A pane of a tab strip names its tab in the stuck strip and lists the page's tabs; a page without tabs has neither.
    var attach = function (nav) {
        window.elementWatch.stopRemoved();
        window.elementWatch.stop(nav);
        var tabPane = nav.closest('.ant-tabs-tabpane');
        var pane = tabPane || nav.parentElement;
        if (!pane) return;

        var sections = [];
        var links = [];
        // A section clicked near the page end may never reach the strip, so it stays current until the page moves.
        var clicked = null;

        var path = null;
        var pathText = null;
        var menu = null;
        if (tabPane) {
            path = document.createElement('button');
            path.type = 'button';
            path.className = 'page-contents__path';
            path.setAttribute('aria-haspopup', 'menu');
            path.setAttribute('aria-expanded', 'false');
            pathText = document.createElement('span');
            path.appendChild(pathText);
            path.insertAdjacentHTML('beforeend', arrowIcon);
            menu = tabMenu(nav, pane, path);
        }
        var label = document.createElement('span');
        label.className = 'page-contents__label';
        label.innerHTML = listIcon + '<span>On this page</span>';

        var update = function () {
            if (!nav.isConnected) return window.elementWatch.stop(nav);
            if (nav.hidden || !isShown(pane)) return;
            var bar = nav.getBoundingClientRect();
            var isStuck = bar.top <= 0.5 && window.scrollY > 0;
            if (pathText && isStuck && !nav.classList.contains('page-contents--stuck')) pathText.textContent = pathTitlesOf(pane).join(pathSeparator);
            if (menu && !isStuck) menu.close(false);
            nav.classList.toggle('page-contents--stuck', isStuck);

            var line = currentLineOf(bar);
            // Of sections side by side, the first one in the row is the current one.
            var current = -1;
            var currentTop = -Infinity;
            sections.forEach(function (section, index) {
                var top = Math.round(section.element.getBoundingClientRect().top);
                if (top <= line && top > currentTop) {
                    current = index;
                    currentTop = top;
                }
            });
            if (clicked && clicked.scrollY === window.scrollY) current = clicked.index;
            else clicked = null;
            links.forEach(function (link, index) {
                link.classList.toggle('page-contents__link--current', index === current);
            });
        };

        var render = function () {
            clicked = null;
            if (menu) menu.close(false);
            links = sections.map(function (section, index) {
                var link = document.createElement('button');
                link.type = 'button';
                link.className = 'page-contents__link';
                link.textContent = section.title;
                link.addEventListener('click', function () {
                    var top = section.element.getBoundingClientRect().top + window.scrollY - nav.offsetHeight - scrollGap;
                    window.scrollTo({ top: top });
                    clicked = { index: index, scrollY: window.scrollY };
                    update();
                });
                return link;
            });
            nav.replaceChildren.apply(nav, (path ? [path, label] : [label]).concat(links));
        };

        var rebuild = function () {
            if (!isShown(pane)) return;
            var found = nameSections(collectSections(pane, []));
            if (found.length < minSections) {
                sections = [];
                if (menu) menu.close(false);
                nav.hidden = true;
                nav.replaceChildren();
                return;
            }
            if (nav.hidden || !sameSections(found, sections)) {
                sections = found;
                render();
                nav.hidden = false;
            }
            update();
        };

        window.addEventListener('scroll', update, { passive: true });
        window.addEventListener('resize', update, { passive: true });

        window.elementWatch.start(nav, rebuild, {
            resized: [pane],
            changed: [pane],
            isOwnChange: function (record) { return nav.contains(record.target); },
            release: function () {
                if (menu) menu.close(false);
                window.removeEventListener('scroll', update);
                window.removeEventListener('resize', update);
            }
        });
    };

    window.pageContents = { attach: attach, detach: window.elementWatch.stop };
})();
