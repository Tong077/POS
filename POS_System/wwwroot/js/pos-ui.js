// Small helpers used on every page
// notify('success' | 'error' | 'warning' | 'info', 'message')
window.notify = function (type, message) {
    toastr.options = {
        closeButton: true,
        progressBar: true,
        newestOnTop: true,
        preventDuplicates: true,
        escapeHtml: true,
        positionClass: innerWidth >= 992 ? 'toast-bottom-center' : 'toast-top-right',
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

// A friendly "Are you sure?" window. Usage: if (await askConfirm('Clear the cart?', 'More text', 'Clear cart')) { ... }
// For a form no script is needed: <form data-confirm="Delete all pictures?" data-confirm-button="Delete">
window.askConfirm = function (title, text, button) {
    return new Promise(function (resolve) {
        const box = document.createElement('dialog');
        box.className = 'confirm-dialog';
        box.innerHTML = `<form method="dialog"><h4>${escapeHtml(title)}</h4>${text ? `<p>${escapeHtml(text)}</p>` : ''}
            <div class="form-actions"><button value="no" class="btn btn-light">Cancel</button><button value="yes" class="btn btn-danger">${escapeHtml(button || 'Yes')}</button></div></form>`;
        box.addEventListener('close', () => { box.remove(); resolve(box.returnValue === 'yes'); });
        box.addEventListener('click', e => { if (e.target === box) box.close('no'); });
        document.body.append(box);
        box.showModal();
    });
};
document.addEventListener('submit', async function (e) {
    const form = e.target;
    if (!form.dataset.confirm || form.dataset.confirmed) return;
    e.preventDefault();
    e.stopImmediatePropagation();
    if (!await askConfirm(form.dataset.confirm, '', form.dataset.confirmButton)) return;
    form.dataset.confirmed = 'yes';
    form.requestSubmit(e.submitter);
}, true);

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
        row.querySelectorAll('.is-invalid').forEach(el => el.classList.remove('is-invalid'));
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

    // Button to see the password
    root.querySelectorAll('input[type="password"]').forEach(function (input) {
        if (input.parentElement.classList.contains('password-box')) return;
        const focused = document.activeElement === input;
        const box = document.createElement('div');
        box.className = 'password-box';
        input.before(box);
        box.append(input);
        box.insertAdjacentHTML('beforeend', '<button type="button" aria-label="Show password"><i class="fa-regular fa-eye"></i></button>');
        if (focused) input.focus();
        const button = box.querySelector('button');
        button.addEventListener('click', function () {
            const show = input.type === 'password';
            input.type = show ? 'text' : 'password';
            button.setAttribute('aria-label', show ? 'Hide password' : 'Show password');
            button.firstElementChild.className = show ? 'fa-regular fa-eye-slash' : 'fa-regular fa-eye';
        });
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

// Simple error text under the field, in place of the small browser message
function errorText(input) {
    const v = input.validity;
    if (v.valueMissing) return input.type === 'file' ? 'Please choose a file.' : input.tagName === 'SELECT' ? 'Please select one.' : 'Please fill in this field.';
    if (v.typeMismatch && input.type === 'email') return 'The email should look like name@example.com.';
    if (v.badInput) return 'Please type a number.';
    if (v.rangeUnderflow) return 'This must be ' + input.min + ' or more.';
    if (v.rangeOverflow) return 'This must be ' + input.max + ' or less.';
    if (v.stepMismatch) return +input.step >= 1 ? 'Please type a full number, without a dot.' : 'Too many numbers after the dot.';
    if (v.tooShort) return 'Please type ' + input.minLength + ' letters or more.';
    return input.validationMessage;
}
function showFieldError(input, text) {
    const box = input.closest('.custom-file, .password-box') || input;
    let error = box.nextElementSibling;
    if (!error || !error.classList.contains('field-error')) {
        if (!text) { input.classList.remove('is-invalid'); return; }
        error = document.createElement('span');
        error.className = 'field-error text-danger';
        error.setAttribute('role', 'alert');
        box.after(error);
    }
    error.textContent = text;
    input.classList.toggle('is-invalid', !!text);
    if (text) input.setAttribute('aria-invalid', 'true'); else input.removeAttribute('aria-invalid');
}
let firstInvalid = null;
document.addEventListener('invalid', function (e) {
    e.preventDefault();
    showFieldError(e.target, errorText(e.target));
    if (firstInvalid) return;
    firstInvalid = e.target; // go to the first mistake
    setTimeout(() => { firstInvalid.focus(); firstInvalid = null; }, 0);
}, true);
['input', 'change'].forEach(name => document.addEventListener(name, function (e) {
    if (e.target.classList.contains('is-invalid')) showFieldError(e.target, e.target.validity.valid ? '' : errorText(e.target));
}));

// Number fields: click to replace the number, and the mouse wheel does not change it by mistake
document.addEventListener('focusin', e => { if (e.target.type === 'number') e.target.select(); });
document.addEventListener('wheel', e => { if (e.target.type === 'number' && e.target === document.activeElement) e.target.blur(); }, { passive: true });

// Tables: search, page numbers and rows per page change only the table, not the whole page.
// Without this script they still work as normal links and forms.
let listRequest = 0, searchTimer;
async function loadList(url, newPage) {
    const mine = ++listRequest;
    const box = document.querySelector('[data-list]');
    box.classList.add('loading');
    try {
        const response = await fetch(url);
        const fresh = new DOMParser().parseFromString(await response.text(), 'text/html').querySelector('[data-list]');
        if (mine !== listRequest) return; // a newer search was started
        if (!response.ok || response.redirected || !fresh) { location.href = url; return; }
        box.replaceWith(fresh);
        history[newPage ? 'pushState' : 'replaceState'](null, '', url);
        if (newPage) {
            fresh.tabIndex = -1;
            fresh.focus({ preventScroll: true });
            const top = fresh.getBoundingClientRect().top;
            if (top < 90) scrollBy(0, top - 160); // go back to the first row
        }
    } catch {
        if (mine !== listRequest) return;
        box.classList.remove('loading');
        notify('error', 'No connection to the server. Please try again.');
    }
}
function formUrl(form) {
    const query = new URLSearchParams(new FormData(form));
    [...query].forEach(([name, value]) => { if (!value.trim()) query.delete(name); });
    return form.getAttribute('action') + (query.size ? '?' + query : '');
}
document.addEventListener('input', function (e) {
    const form = e.target.closest('[data-list-search]');
    if (!form) return;
    clearTimeout(searchTimer);
    searchTimer = setTimeout(() => loadList(formUrl(form)), 300);
});
document.addEventListener('submit', function (e) {
    if (!e.target.matches('[data-list-search]')) return;
    e.preventDefault();
    clearTimeout(searchTimer);
    loadList(formUrl(e.target));
});
document.addEventListener('change', function (e) {
    const form = e.target.closest('[data-list-size]');
    if (!form) return;
    const url = formUrl(form);
    const search = document.querySelector('[data-list-search]');
    if (search) { // the next search keeps this size
        let size = search.querySelector('[name="size"]');
        if (!size) { size = document.createElement('input'); size.type = 'hidden'; size.name = 'size'; search.append(size); }
        size.value = e.target.value;
    }
    loadList(url, true);
});
document.addEventListener('click', function (e) {
    const a = e.target.closest('[data-list] .pagination a');
    if (!a || e.ctrlKey || e.metaKey || e.shiftKey) return;
    e.preventDefault();
    loadList(a.href, true);
});
window.addEventListener('popstate', () => { if (document.querySelector('[data-list]')) location.reload(); });

document.addEventListener('DOMContentLoaded', function () {
    showPageToast(document);
    const waiting = JSON.parse(sessionStorage.getItem('toast') || 'null');
    sessionStorage.removeItem('toast');
    if (waiting) notify(waiting.type, waiting.message);
    setupFields(document);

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
