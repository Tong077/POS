// Small helpers used on every page
// notify('success' | 'error' | 'warning' | 'info', 'message')
window.notify = function (type, message) {
    toastr.options = {
        closeButton: true,
        progressBar: true,
        newestOnTop: true,
        preventDuplicates: true,
        escapeHtml: true,
        positionClass: 'toast-top-right',
        timeOut: type === 'error' || type === 'warning' ? 6000 : 3000
    };
    toastr[type](message);
};

window.escapeHtml = function (text) {
    const div = document.createElement('div');
    div.textContent = text == null ? '' : text;
    return div.innerHTML.replace(/"/g, '&quot;');
};

// POST JSON with the security token. Always gives back { success, message, ... }
window.postJson = async function (url, data) {
    try {
        const response = await fetch(url, {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
                'RequestVerificationToken': document.querySelector('input[name="__RequestVerificationToken"]').value
            },
            body: JSON.stringify(data)
        });
        if (response.redirected || response.status === 401) return { success: false, message: 'Please log in again, or ask Admin for permission.' };
        if (!response.ok) return { success: false, message: 'Something went wrong. Please refresh the page and try again.' };
        return await response.json();
    } catch {
        return { success: false, message: 'No connection to the server. Check the sale list before you try again.' };
    }
};

// Run now, or when the page is ready. Works on a full page and inside the drawer.
window.onPageReady = function (run) {
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', run);
    else run();
};

// Forms with many rows (categories, suppliers, stock): add, remove and keep the numbers in order.
// If a number is missing, the server ignores every row after it.
window.setupRows = function (containerId, rowSelector, addButtonId, onAdd) {
    const container = document.getElementById(containerId);
    const renumber = () => container.querySelectorAll(rowSelector).forEach(function (row, i, all) {
        row.querySelectorAll('[name]').forEach(function (el) {
            el.name = el.name.replace(/\[\d+\]/, '[' + i + ']');
            if (el.name === '__Invariant') el.value = el.value.replace(/\[\d+\]/, '[' + i + ']');
        });
        row.querySelectorAll('[id]').forEach(el => el.id = el.id.replace(/\d+(?=__)/, i));
        row.querySelectorAll('label[for]').forEach(el => el.htmlFor = el.htmlFor.replace(/\d+(?=__)/, i));
        row.querySelector('.remove-row').style.display = all.length > 1 ? '' : 'none';
    });
    document.getElementById(addButtonId).addEventListener('click', function () {
        const row = container.querySelector(rowSelector).cloneNode(true);
        row.querySelectorAll('input:not([type="hidden"])').forEach(el => el.value = '');
        row.querySelectorAll('small, .text-danger').forEach(el => el.textContent = '');
        container.appendChild(row);
        renumber();
        setupFields(row);
        if (onAdd) onAdd(row);
        row.querySelector('select, input:not([type="hidden"])').focus();
    });
    container.addEventListener('click', function (e) {
        const button = e.target.closest('.remove-row');
        if (button && container.querySelectorAll(rowSelector).length > 1) { button.closest(rowSelector).remove(); renumber(); }
    });
    renumber();
};

// Show the toast that the server put in the page (Views/Shared/_Toast.cshtml)
function showPageToast(page) {
    const toast = page.getElementById('pageToast');
    if (!toast) return;
    notify(toast.dataset.type, toast.dataset.message);
    window.lastToast = { type: toast.dataset.type, message: toast.dataset.message };
}

// Reload, but still show the last message
window.reloadPage = function () {
    if (window.lastToast) sessionStorage.setItem('toast', JSON.stringify(window.lastToast));
    location.reload();
};

function setupFields(root) {
    // Hide the red star when a field has a value
    root.querySelectorAll('.form-group .form-control').forEach(function (input) {
        const star = input.closest('.form-group').querySelector('.required-star');
        if (!star) return;
        const update = () => star.style.display = input.value.trim() ? 'none' : 'inline';
        input.addEventListener('input', update);
        input.addEventListener('change', update);
        update();
    });

    // Show the chosen file name
    root.querySelectorAll('.custom-file-input').forEach(function (input) {
        input.addEventListener('change', function () {
            if (input.files.length) input.nextElementSibling.innerText = input.files.length > 1 ? input.files.length + ' pictures' : input.files[0].name;
        });
    });

    // Show the picture before it is saved
    root.querySelectorAll('input[type="file"][data-preview]').forEach(function (input) {
        input.addEventListener('change', function () {
            const image = document.getElementById(input.dataset.preview);
            if (!input.files.length) return;
            image.src = URL.createObjectURL(input.files[0]);
            image.hidden = false;
        });
    });

    root.querySelectorAll('[data-library]').forEach(button => button.addEventListener('click', () => openLibrary(button)));
}

// "Choose from pictures": shows the uploaded pictures under the button
async function openLibrary(button) {
    const old = button.parentElement.querySelector('.library');
    if (old) { old.remove(); return; }
    const box = document.createElement('div');
    box.className = 'library';
    button.after(box);
    box.textContent = 'Loading...';
    try {
        const response = await fetch(button.dataset.library);
        if (!response.ok || response.redirected) throw new Error();
        const images = await response.json();
        box.innerHTML = images.map(i => `<button type="button" data-file="${escapeHtml(i.fileName)}" title="${escapeHtml(i.usedBy || 'Not used')}"><img src="${escapeHtml(i.url)}" alt="${escapeHtml(i.usedBy || 'Picture')}" loading="lazy"></button>`).join('') || 'No pictures yet.';
    } catch {
        box.textContent = 'The pictures could not be loaded.';
    }
    box.addEventListener('click', function (e) {
        const item = e.target.closest('[data-file]');
        if (!item) return;
        const input = document.getElementById(button.dataset.targetInput), image = document.getElementById(button.dataset.preview);
        input.value = item.dataset.file;
        input.dispatchEvent(new Event('input', { bubbles: true })); // the drawer knows something changed
        image.src = item.querySelector('img').src;
        image.hidden = false;
        const file = button.parentElement.querySelector('input[type="file"]');
        file.value = '';
        file.nextElementSibling.innerText = 'Choose file';
        box.remove();
    });
}

// Quick search box above long tables
function setupSearch(root) {
    root.querySelectorAll('.table-responsive').forEach(function (box) {
        const rows = box.querySelectorAll('tbody tr');
        if (rows.length < 6 || box.hasAttribute('data-no-search')) return;
        const input = document.createElement('input');
        input.type = 'search';
        input.className = 'form-control table-search';
        input.placeholder = 'Search in this list...';
        input.setAttribute('aria-label', 'Search in this list');
        input.addEventListener('input', function () {
            const text = input.value.toLowerCase();
            rows.forEach(r => r.style.display = r.textContent.toLowerCase().includes(text) ? '' : 'none');
        });
        box.before(input);
    });
}

document.addEventListener('DOMContentLoaded', function () {
    showPageToast(document);
    const waiting = JSON.parse(sessionStorage.getItem('toast') || 'null');
    sessionStorage.removeItem('toast');
    if (waiting) notify(waiting.type, waiting.message);
    setupFields(document);
    document.querySelectorAll('.content-body').forEach(setupSearch);

    // Stop double click on Save
    document.querySelectorAll('form[method="post"]').forEach(function (form) {
        form.addEventListener('submit', function (e) {
            if (e.defaultPrevented) return;
            form.querySelectorAll('button[type="submit"]').forEach(b => setTimeout(() => b.disabled = true, 0));
        });
    });

    // Bell icon: products to reorder
    const list = document.getElementById('notificationList');
    if (list) {
        fetch(list.dataset.url).then(r => r.ok && !r.redirected ? r.json() : []).then(function (items) {
            document.getElementById('notificationCount').textContent = items.length || '';
            list.innerHTML = items.length ? items.slice(0, 6).map(i => `
                <li><a href="${list.dataset.reorderUrl}" class="notify-item">
                    ${i.imageUrl ? `<img class="thumb" src="${escapeHtml(i.imageUrl)}" alt="">` : '<span class="thumb"><i class="fa-solid fa-box"></i></span>'}
                    <div class="notification-content">
                        <h6 class="notification-heading">${escapeHtml(i.productName)}</h6>
                        <span class="notification-text">${i.stockQuantity <= 0 ? 'Out of stock' : 'Only ' + i.stockQuantity + ' left'}${i.daysLeft != null && i.stockQuantity > 0 ? ', about ' + i.daysLeft + ' day(s)' : ''}</span>
                    </div></a></li>`).join('')
                : '<li><div class="notification-content p-3">All products have enough stock.</div></li>';
        }).catch(() => { });
    }
});
