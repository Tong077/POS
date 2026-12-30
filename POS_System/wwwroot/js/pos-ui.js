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
    root.querySelectorAll('form[data-steps]').forEach(setupSteps);
}

// A long form in small steps. Usage: <form data-steps="new"> with <div data-step="Name of the step"> inside.
// "new": Save comes at the last step. "edit": Save is always there, so 1 change is fast.
function setupSteps(form) {
    const steps = [...form.querySelectorAll('[data-step]')], last = steps.length - 1;
    const save = [...form.elements].find(b => b.type === 'submit'); // in the drawer it is outside the form
    const isNew = form.dataset.steps === 'new';
    let now = 0;

    const head = document.createElement('ol');
    head.className = 'steps';
    head.innerHTML = steps.map((s, i) => `<li><button type="button"><b>${i + 1}</b>${escapeHtml(s.dataset.step)}</button></li>`).join('');
    steps[0].before(head);
    const marks = [...head.querySelectorAll('button')];
    const button = (text, look) => {
        const b = document.createElement('button');
        b.type = 'button';
        b.className = 'btn ' + look;
        b.textContent = text;
        save.before(b);
        return b;
    };
    const back = button('Back', 'btn-light'), next = button('Next', 'btn-go');

    function show(i, focus) {
        now = i;
        steps.forEach((s, n) => s.hidden = n !== i);
        marks.forEach((m, n) => {
            m.classList.toggle('done', n <= i);
            if (n === i) m.setAttribute('aria-current', 'step'); else m.removeAttribute('aria-current');
        });
        back.hidden = i === 0;
        next.hidden = i === last;
        if (i < last) next.textContent = 'Next: ' + steps[i + 1].dataset.step.toLowerCase();
        save.hidden = isNew && i !== last;
        if (focus) steps[i].querySelector('input:not([type="hidden"]):not([type="file"]), select')?.focus();
    }
    // Going forward: the fields before must be correct. checkValidity shows the mistake under the field
    function go(i) {
        for (let n = now; n < i; n++) {
            const wrong = [...steps[n].querySelectorAll('input, select, textarea')].find(f => !f.validity.valid);
            if (wrong) { show(n); wrong.checkValidity(); return; }
        }
        show(i, true);
    }
    back.addEventListener('click', () => show(now - 1, true));
    next.addEventListener('click', () => go(now + 1));
    marks.forEach((m, i) => m.addEventListener('click', () => go(i)));
    form.addEventListener('keydown', function (e) {
        if (e.key !== 'Enter' || e.defaultPrevented || !isNew || now === last || !e.target.matches('input')) return;
        e.preventDefault();
        go(now + 1);
    });
    form.addEventListener('invalid', function (e) { // Save was pressed, but the mistake is in another step
        const step = steps.indexOf(e.target.closest('[data-step]'));
        if (step >= 0 && step < now) show(step);
    }, true);
    show(Math.max(0, steps.findIndex(s => s.querySelector('.input-validation-error, .field-validation-error')))); // the server found a mistake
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

// Cash drawer and "Correct stock": shows the difference while you type
document.addEventListener('input', function (e) {
    const input = e.target, was = input.dataset?.expected ?? input.dataset?.was;
    if (was === undefined) return;
    const box = input.closest('.form-group').querySelector('[data-difference]');
    const difference = Math.round((input.value - was) * 100) / 100, size = Math.abs(difference);
    const isCash = input.dataset.expected !== undefined;
    const text = !isCash ? size.toLocaleString('en-US')
        : input.dataset.currency === 'USD' ? '$' + size.toLocaleString('en-US', { minimumFractionDigits: 2 }) : size.toLocaleString('en-US') + ' ៛';
    box.classList.toggle('bad', difference !== 0);
    box.textContent = input.value === '' ? ''
        : isCash ? (difference === 0 ? 'Correct!' : text + (difference > 0 ? ' too much' : ' missing'))
        : difference === 0 ? 'Same as now' : text + (difference > 0 ? ' more than now (' : ' less than now (') + +was + ')';
});

// Exchange rate page: dollars <-> riel
document.addEventListener('input', function (e) {
    const box = e.target.closest('.rate-calc');
    if (!box) return;
    const usd = document.getElementById('calcUsd'), khr = document.getElementById('calcKhr'), rate = +box.dataset.rate;
    if (e.target === usd) khr.value = usd.value === '' ? '' : Math.round(usd.value * rate);
    else usd.value = khr.value === '' ? '' : (khr.value / rate).toFixed(2);
});

// Settings: the small receipt follows the form
onPageReady(function () {
    const receipt = document.getElementById('receiptPreview');
    if (!receipt) return;
    const draw = function () {
        receipt.querySelectorAll('[data-from]').forEach(el => el.textContent = document.getElementById(el.dataset.from).value);
        const tax = +document.getElementById('TaxPercent').value || 0, row = receipt.querySelector('[data-tax]');
        row.hidden = !tax;
        row.children[0].textContent = 'Tax';
        row.children[1].textContent = '$' + (3 * tax / 100).toFixed(2);
        receipt.querySelector('[data-total]').textContent = '$' + (3 + 3 * tax / 100).toFixed(2);
    };
    document.addEventListener('input', e => { if (e.target.closest('#shop')) draw(); });
    draw();
});
