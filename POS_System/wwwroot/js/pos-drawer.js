// Side drawer: opens the normal Create / Edit / Delete / Details pages in a panel on the right,
// so the user stays on the list. Views and controllers do not change.
// If this script does not run, the links still open the full page.
(function () {
    const FORM_PAGE = /\/(Create|Edit|Delete|Register|Details)(\/|$)/i;
    let drawer, body, foot, title, opener, busy = false, changed = false, listIsOld = false, request = 0;

    const isFormLink = a => a.origin === location.origin && !a.target && FORM_PAGE.test(a.pathname);
    const parse = html => new DOMParser().parseFromString(html, 'text/html');

    function build() {
        document.body.insertAdjacentHTML('beforeend', `
            <div class="drawer-back" id="drawerBack"></div>
            <aside class="drawer" id="drawer" role="dialog" aria-modal="true" aria-labelledby="drawerTitle" tabindex="-1">
                <div class="drawer-head">
                    <h4 id="drawerTitle"></h4>
                    <button type="button" class="drawer-close" aria-label="Close"><i class="fa-solid fa-xmark"></i></button>
                </div>
                <div class="drawer-body"></div>
                <div class="drawer-foot"></div>
            </aside>`);
        drawer = document.getElementById('drawer');
        body = drawer.querySelector('.drawer-body');
        foot = drawer.querySelector('.drawer-foot');
        title = document.getElementById('drawerTitle');
        drawer.querySelector('.drawer-close').addEventListener('click', close);
        document.getElementById('drawerBack').addEventListener('click', softClose);
        body.addEventListener('input', () => changed = true);
        body.addEventListener('submit', save);
        drawer.addEventListener('click', function (e) {
            const a = e.target.closest('a[href]');
            if (!a || e.ctrlKey || e.metaKey || e.shiftKey) return;
            if (isFormLink(a)) { e.preventDefault(); open(a.href); }
            else if (a.dataset.cancel !== undefined || a.textContent.trim() === 'Cancel') { e.preventDefault(); close(); }
        });
    }

    // Click outside or Esc: do not lose what the user typed
    function softClose() {
        if (changed) notify('info', 'Your changes are not saved. Press Save, or Cancel to close.');
        else close();
    }

    function close() {
        if (busy) return;
        request++;
        document.body.classList.remove('drawer-open');
        document.getElementById('main-wrapper').inert = false;
        body.innerHTML = foot.innerHTML = '';
        changed = false;
        if (listIsOld) refreshList();
        if (opener && opener.isConnected) opener.focus();
    }

    // Put a page inside the drawer
    function show(page) {
        const content = page.querySelector('.content-body .container-fluid');
        const heading = content.querySelector('h4');
        title.textContent = heading ? heading.textContent.trim() : page.title;
        if (heading) heading.remove();
        const scripts = [...content.querySelectorAll('script')];
        scripts.forEach(s => s.remove());
        body.replaceChildren(...content.childNodes);
        // The buttons (_FormButtons) always stay at the bottom of the drawer
        const actions = body.querySelector('.form-actions'), form = actions && actions.closest('form');
        if (form) {
            form.id = form.id || 'drawerForm';
            actions.querySelectorAll('button').forEach(b => b.setAttribute('form', form.id)); // they still belong to the form
        }
        foot.replaceChildren(...(actions ? [actions] : []));
        scripts.forEach(function (old) { // scripts only run when they are created again
            const s = document.createElement('script');
            s.textContent = old.textContent;
            body.appendChild(s);
        });
        setupFields(body);
        changed = false;
        body.scrollTop = 0;
        const first = [...body.querySelectorAll('input:not([type="hidden"]):not([type="file"]):not([type="checkbox"]):not([readonly]), select, textarea')].find(f => f.offsetParent);
        (first || drawer).focus();
    }

    // false = this answer is not a form (no permission, logged out, server error)
    function canShow(response, page) {
        return response.ok && FORM_PAGE.test(new URL(response.url).pathname) && page.querySelector('.content-body .container-fluid');
    }

    async function open(url) {
        if (busy) return;
        if (!drawer) build();
        const mine = ++request;
        document.body.classList.add('drawer-open');
        document.getElementById('main-wrapper').inert = true;
        title.textContent = 'Loading...';
        foot.innerHTML = '';
        body.innerHTML = '<div class="empty-state"><i class="fa-solid fa-spinner fa-spin"></i></div>';
        drawer.focus();
        try {
            const response = await fetch(url);
            const page = parse(await response.text());
            if (mine !== request) return; // closed, or another form was opened
            if (!canShow(response, page)) { location.href = response.redirected ? response.url : url; return; }
            show(page);
            showPageToast(page);
        } catch {
            if (mine !== request) return;
            close();
            notify('error', 'No connection to the server. Please try again.');
        }
    }

    async function save(e) {
        e.preventDefault();
        if (busy) return;
        busy = true;
        const form = e.target;
        const buttons = [...form.elements].filter(b => b.type === 'submit'); // also the ones in the footer
        const data = new FormData(form);
        buttons.forEach(b => b.disabled = true);
        try {
            const response = await fetch(form.action, { method: 'POST', body: data });
            const page = parse(await response.text());
            busy = false;
            const path = new URL(response.url).pathname;
            if (/\/Account\/(Login|AccessDenied)/i.test(path)) { location.href = response.url; return; }
            if (!response.ok) { notify('error', 'Something went wrong. Please try again.'); return; }

            if (!response.redirected) show(page);                       // a mistake in the form: show it again
            else if (canShow(response, page)) { listIsOld = true; show(page); } // next step, e.g. new product -> add stock
            else { listIsOld = true; close(); }
            showPageToast(page);
        } catch {
            busy = false;
            notify('error', 'No connection to the server. Check the list before you try again.');
        } finally {
            buttons.forEach(b => b.disabled = false);
        }
    }

    async function refreshList() {
        listIsOld = false;
        try {
            const response = await fetch(location.href);
            const fresh = parse(await response.text()).querySelector('.content-body .container-fluid');
            const here = document.querySelector('.content-body .container-fluid');
            if (!response.ok || response.redirected || !fresh || fresh.querySelector('script')) { reloadPage(); return; }
            here.replaceWith(fresh);
            setupFields(fresh);
        } catch { reloadPage(); }
    }

    document.addEventListener('click', function (e) {
        const a = e.target.closest('.content-body a[href]');
        if (!a || e.defaultPrevented || e.button !== 0 || e.ctrlKey || e.metaKey || e.shiftKey || e.altKey || !isFormLink(a)) return;
        e.preventDefault();
        opener = a;
        open(a.href);
    });
    document.addEventListener('keydown', function (e) {
        if (e.key === 'Escape' && document.body.classList.contains('drawer-open')) softClose();
    });
})();
