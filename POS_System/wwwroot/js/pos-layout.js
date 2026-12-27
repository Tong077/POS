// The frame around every page: side menu, search window and the loading line at the top.
(function () {
    const body = document.body, wrapper = document.getElementById('main-wrapper');

    // ---- Side menu. Big screen: with names, can be made small. Phone and tablet: hidden until it is opened
    const big = () => innerWidth >= 992;
    const sellPage = !!document.getElementById('productGrid');
    function setMenu() {
        body.setAttribute('data-sidebar-style', big() ? 'full' : 'overlay');
        // The selling page needs space for the products
        const small = sellPage && innerWidth < 1400 ? true : localStorage.getItem('menu') === 'small';
        wrapper.classList.toggle('menu-toggle', big() && small);
    }
    let wasBig = big();
    setMenu();
    setTimeout(() => body.classList.add('menu-ready'), 300); // no sliding while the page opens
    addEventListener('resize', () => { if (big() !== wasBig) { wasBig = big(); setMenu(); } });
    document.querySelector('.nav-control').addEventListener('click', function () { // the template opens and closes it
        if (big() && !sellPage) localStorage.setItem('menu', wrapper.classList.contains('menu-toggle') ? 'small' : 'full');
    });
    document.getElementById('openMenu')?.addEventListener('click', e => { e.stopPropagation(); wrapper.classList.toggle('menu-toggle'); });
    document.addEventListener('click', function (e) { // click outside closes it
        if (!big() && wrapper.classList.contains('menu-toggle') && !e.target.closest('.nk-sidebar, .nav-control')) wrapper.classList.remove('menu-toggle');
    });
    // The template marks the menu item of this page when the page is ready. Scroll the menu to show it
    $(function () {
        const nav = document.querySelector('.nk-nav-scroll'), active = nav && nav.querySelector('#menu li.active > a');
        if (!active) return;
        const item = active.getBoundingClientRect(), box = nav.getBoundingClientRect();
        if (item.bottom > box.bottom) nav.scrollTop += item.top - box.top - box.height / 2;
    });
    // Names for the small menu
    document.querySelectorAll('#menu a').forEach(a => a.title = a.textContent.trim());

    // ---- Search window
    const dialog = document.getElementById('searchDialog');
    if (dialog) {
        const input = document.getElementById('globalSearch'), box = document.getElementById('searchResults');
        let number = 0, timer;
        const items = () => [...box.querySelectorAll('a')];
        function select(link) {
            items().forEach(a => a.setAttribute('aria-selected', a === link));
            if (link) { link.scrollIntoView({ block: 'nearest' }); input.setAttribute('aria-activedescendant', link.id); }
            else input.removeAttribute('aria-activedescendant');
        }
        async function search() {
            const mine = ++number, text = input.value.trim();
            try {
                const response = await fetch(dialog.dataset.url + '?q=' + encodeURIComponent(text));
                if (mine !== number) return; // a newer search was started
                if (!response.ok || response.redirected) { location.reload(); return; } // logged out
                let group = '';
                box.innerHTML = (await response.json()).map(function (r, i) {
                    const title = r.group === group ? '' : `<div class="search-group">${escapeHtml(group = r.group)}</div>`;
                    return `${title}<a href="${escapeHtml(r.url)}" id="found${i}" role="option"><i class="${escapeHtml(r.icon)}"></i><span>${escapeHtml(r.text)}</span><small>${escapeHtml(r.note)}</small></a>`;
                }).join('') || `<div class="empty-state">Nothing found for "${escapeHtml(text)}".</div>`;
                select(items()[0]);
            } catch {
                if (mine === number) box.innerHTML = '<div class="empty-state">No connection to the server. Please try again.</div>';
            }
        }
        function open() {
            if (dialog.open || document.querySelector('.modal.show') || body.classList.contains('drawer-open')) return;
            input.value = '';
            dialog.showModal();
            input.focus();
            search();
        }
        document.querySelectorAll('[data-open-search]').forEach(b => b.addEventListener('click', open));
        document.getElementById('closeSearch').addEventListener('click', () => dialog.close());
        dialog.addEventListener('click', e => { if (e.target === dialog) dialog.close(); });
        input.addEventListener('input', () => { clearTimeout(timer); timer = setTimeout(search, 200); });
        input.addEventListener('keydown', function (e) {
            const all = items(), now = all.findIndex(a => a.getAttribute('aria-selected') === 'true');
            if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
                e.preventDefault();
                if (all.length) select(all[(now + (e.key === 'ArrowDown' ? 1 : all.length - 1)) % all.length]);
            } else if (e.key === 'Enter') {
                e.preventDefault();
                if (all[now]) all[now].click();
            }
        });
        document.addEventListener('keydown', function (e) {
            if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') { e.preventDefault(); open(); }
        });
    }

    // ---- Thin line at the top while the next page is loading
    addEventListener('beforeunload', function () {
        body.classList.add('page-loading');
        setTimeout(() => body.classList.remove('page-loading'), 5000); // a file download does not leave the page
    });
    addEventListener('pageshow', () => body.classList.remove('page-loading'));
})();
