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
    root.querySelectorAll('.custom-file-input:not([multiple])').forEach(function (input) {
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

    root.querySelectorAll('[data-pictures]').forEach(setupPictures);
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

// The pictures of one product: add many, choose the main one, remove. The first one is the main picture.
// The form sends "pictures" (the order) and "files" (the new ones). "new:0" is the first new file.
const pictureTools = new WeakMap();
function setupPictures(box) {
    const input = box.querySelector('input[type="file"]'), list = box.querySelector('.upload-list'), max = +box.dataset.max;
    const preview = document.getElementById(box.dataset.preview);
    const MAX_SIZE = 5 * 1024 * 1024, MAX_TOGETHER = 25 * 1024 * 1024; // the server refuses a very big form
    let items = JSON.parse(box.dataset.items || '[]'); // { file: name, url } or { upload: File, url }

    function draw() {
        const files = new DataTransfer();
        list.replaceChildren(...items.map(function (item, i) {
            const card = document.createElement('div');
            card.className = 'upload-item' + (i === 0 ? ' main' : '');
            let value = item.file;
            if (item.upload) { value = 'new:' + files.files.length; files.items.add(item.upload); }
            card.innerHTML = `<img src="${escapeHtml(item.url)}" alt="Picture ${i + 1}">
                <input type="hidden" name="pictures" value="${escapeHtml(value)}">
                ${i === 0 ? '<em>Main picture</em>' : '<button type="button" class="make-main">Make main</button>'}
                <button type="button" class="remove" aria-label="Remove picture ${i + 1}" title="Remove"><i class="fa-solid fa-xmark"></i></button>`;
            card.querySelector('.remove').addEventListener('click', () => change(items.filter(p => p !== item)));
            card.querySelector('.make-main')?.addEventListener('click', () => change([item, ...items.filter(p => p !== item)]));
            return card;
        }));
        list.insertAdjacentHTML('beforeend', '<input type="hidden" name="picturesReady" value="true">');
        input.files = files.files;
        preview.hidden = items.length === 0;
        if (items.length) preview.src = items[0].url;
        box.dispatchEvent(new Event('pictures-changed'));
    }
    function change(now) {
        items = now;
        draw();
        list.dispatchEvent(new Event('input', { bubbles: true })); // the drawer knows something changed
    }
    function add(more) {
        const free = max - items.length;
        if (more.length > free) notify('warning', 'One product can have ' + max + ' pictures.');
        if (free > 0 && more.length) change([...items, ...more.slice(0, free)]);
    }

    input.addEventListener('change', function () {
        const good = [], problems = [];
        let size = items.reduce((sum, p) => sum + (p.upload ? p.upload.size : 0), 0);
        for (const file of input.files) {
            if (!/^image\/(jpeg|png|gif|webp)$/.test(file.type)) problems.push(file.name + ': only JPG, PNG, GIF or WEBP.');
            else if (file.size > MAX_SIZE) problems.push(file.name + ': bigger than 5MB.');
            else if (size + file.size > MAX_TOGETHER) problems.push(file.name + ': too many big pictures together. Save first, then add more.');
            else { size += file.size; good.push({ upload: file, url: URL.createObjectURL(file) }); }
        }
        if (problems.length) notify('warning', problems.slice(0, 3).join(' '));
        draw(); // puts the earlier files back
        add(good);
    });
    pictureTools.set(box, {
        has: file => items.some(p => p.file === file),
        toggle: (file, url) => items.some(p => p.file === file) ? change(items.filter(p => p.file !== file)) : add([{ file, url }])
    });
    draw();
}

// "Choose from pictures": shows the uploaded pictures under the button. Click to add, click again to take away
async function openLibrary(button) {
    const parent = button.closest('[data-pictures]'), old = parent.querySelector('.library');
    if (old) { old.remove(); return; }
    const box = document.createElement('div'), tools = pictureTools.get(parent);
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
    const mark = () => box.querySelectorAll('[data-file]').forEach(b => b.setAttribute('aria-pressed', tools.has(b.dataset.file)));
    mark();
    parent.addEventListener('pictures-changed', mark);
    box.addEventListener('click', function (e) {
        const item = e.target.closest('[data-file]');
        if (item) tools.toggle(item.dataset.file, item.querySelector('img').getAttribute('src'));
    });
}

// A small window that adds something new without leaving the page. Gives back the saved item, or null.
// Next to a select: <div class="with-add"><select ...></select><button data-quick-add="category" data-url="/Category/QuickAdd">
const quickKinds = {
    category: { title: 'New category', fields: [['name', 'Category name', 'text', true]] },
    supplier: { title: 'New supplier', fields: [['name', 'Supplier name', 'text', true], ['phone', 'Phone', 'tel']] },
    product: {
        title: 'New product',
        fields: [['name', 'Product name', 'text', true], ['barcode', 'Barcode', 'scan'], ['price', 'Selling price', 'number', true], ['currency', 'Currency', ['USD', 'KHR']]],
        stock: [['quantity', 'How many do you have?', 'number', true], ['cost', 'Cost of 1 item', 'number']]
    }
};
window.quickAdd = function (kind, url, start = {}, withStock = false) {
    const { title, fields, stock } = quickKinds[kind], box = document.createElement('dialog');
    box.className = 'add-window';
    box.setAttribute('aria-label', title);
    box.innerHTML = `<form novalidate><h4>${title}</h4><div class="add-fields">${[...fields, ...(withStock ? stock : [])].map(([name, label, type, required]) =>
        `<div class="add-field"><label for="add-${name}">${label}${required ? ' <span class="required-star" style="color:red">*</span>' : ''}</label>${Array.isArray(type)
            ? `<select id="add-${name}" name="${name}" class="form-control">${type.map(o => `<option>${o}</option>`).join('')}</select>`
            : (type === 'scan' ? `<button type="button" class="btn btn-soft scan-in" data-scan="#add-${name}" aria-label="Scan with the camera"><i class="fa-solid fa-camera"></i></button>` : '') + `<input id="add-${name}" name="${name}" type="${type === 'scan' ? 'text' : type}" class="form-control" ${type === 'number' ? 'min="0" step="any" inputmode="decimal"' : 'maxlength="200"'} value="${escapeHtml(start[name] ?? '')}" autocomplete="off">`}</div>`).join('')}</div>
        <p class="add-error" role="alert"></p>
        <div class="add-buttons"><button type="button" class="btn btn-light">Cancel</button><button type="submit" class="btn btn-primary">Save</button></div></form>`;
    return new Promise(function (resolve) {
        const form = box.querySelector('form'), error = box.querySelector('.add-error'), save = box.querySelector('[type=submit]');
        let saved = null;
        form.addEventListener('submit', async function (e) {
            e.preventDefault();
            e.stopPropagation();
            if (save.disabled) return;
            const empty = [...fields, ...(withStock ? stock : [])].find(([name, , , required]) => required && !form.elements[name].value.trim());
            const wrong = empty ? form.elements[empty[0]] : [...form.elements].find(f => f.type === 'number' && !f.validity.valid);
            if (wrong) { error.textContent = empty ? 'Please fill in: ' + empty[1] : 'Please check the numbers.'; wrong.focus(); return; }
            const data = { ...start };
            for (const [name, , type] of [...fields, ...(withStock ? stock : [])]) {
                const value = form.elements[name].value.trim();
                data[name] = type === 'number' ? (value === '' ? null : +value) : value;
            }
            save.disabled = true;
            const result = await postJson(url, data);
            save.disabled = false;
            if (!result.success) { error.textContent = result.message; return; }
            saved = result;
            box.close();
            notify(result.warning ? 'warning' : 'success', result.warning || result.name + ' was added.');
        });
        box.querySelector('.btn-light').addEventListener('click', () => box.close());
        box.addEventListener('keydown', e => e.stopPropagation()); // Escape closes only this window, not the form behind it
        box.addEventListener('close', () => { box.remove(); resolve(saved); });
        document.body.append(box);
        box.showModal();
        [...form.elements].find(f => f.name && !f.value).focus();
    });
};
document.addEventListener('click', async function (e) {
    const button = e.target.closest('[data-quick-add]');
    if (!button) return;
    const select = button.closest('.with-add').querySelector('select');
    const item = await quickAdd(button.dataset.quickAdd, button.dataset.url);
    if (!item) { button.focus(); return; }
    // The other rows of the same form can choose it too
    const last = name => name.split('.').pop();
    select.form.querySelectorAll('select').forEach(s => { if (last(s.name) === last(select.name)) s.add(new Option(item.name, item.id)); });
    select.value = item.id;
    select.dispatchEvent(new Event('input', { bubbles: true }));
    select.dispatchEvent(new Event('change', { bubbles: true }));
    select.focus();
});

// Look at all pictures of a product. Usage: <button data-gallery='["url", "url"]' data-title="Name">
document.addEventListener('click', function (e) {
    const opener = e.target.closest('[data-gallery]');
    if (!opener) return;
    const urls = JSON.parse(opener.dataset.gallery), box = document.createElement('dialog');
    let now = 0;
    box.className = 'gallery';
    box.setAttribute('aria-label', 'Pictures of ' + opener.dataset.title);
    box.innerHTML = `<div class="gallery-head"><h4>${escapeHtml(opener.dataset.title)}</h4><button type="button" class="btn btn-light" data-close>Close</button></div>
        <img class="gallery-big" alt="">
        ${urls.length > 1 ? `<div class="gallery-row">${urls.map((url, i) => `<button type="button" data-index="${i}" aria-label="Picture ${i + 1}"><img src="${escapeHtml(url)}" alt=""></button>`).join('')}</div>` : ''}`;
    const show = function (i) {
        now = (i + urls.length) % urls.length;
        box.querySelector('.gallery-big').src = urls[now];
        box.querySelectorAll('[data-index]').forEach((b, n) => b.setAttribute('aria-pressed', n === now));
    };
    box.addEventListener('click', function (event) {
        const small = event.target.closest('[data-index]');
        if (small) show(+small.dataset.index);
        else if (event.target === box || event.target.closest('[data-close]')) box.close();
    });
    box.addEventListener('keydown', event => { if (event.key === 'ArrowRight') show(now + 1); if (event.key === 'ArrowLeft') show(now - 1); });
    box.addEventListener('close', () => { box.remove(); opener.focus(); });
    document.body.append(box);
    show(0);
    box.showModal();
});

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

// 4.5, 'USD' -> $4.50
window.formatMoney = (amount, currency) => currency === 'KHR'
    ? Math.round(amount).toLocaleString('en-US') + ' ៛'
    : '$' + amount.toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 });

// Buttons that fill a field. Usage: <div data-pick="Type"><button type="button" value="Rent">Rent</button></div>
document.addEventListener('click', function (e) {
    const button = e.target.closest('[data-pick] button');
    if (!button) return;
    const input = document.getElementById(button.parentElement.dataset.pick);
    input.value = button.value;
    input.dispatchEvent(new Event('input', { bubbles: true }));
    const next = input.form.querySelector('.big-input');
    if (next) next.focus();
});

// The debt form (Views/Customer/Details.cshtml): what is left after this payment
function debtLeft(form) {
    const currency = form.elements.currency.value, all = +form.dataset[currency.toLowerCase()], paid = +form.elements.amount.value || 0;
    const left = Math.round((all - paid) * 100) / 100;
    form.querySelector('[role=status]').textContent = !paid ? '' : left < 0 ? 'More than the debt' : left === 0 ? 'Everything is paid' : 'Still owes ' + formatMoney(left, currency);
}
document.addEventListener('input', e => { const form = e.target.closest('form[data-debt]'); if (form) debtLeft(form); });
document.addEventListener('click', function (e) {
    const form = e.target.closest('[data-all]') && e.target.closest('form[data-debt]');
    if (!form) return;
    form.elements.amount.value = form.dataset[form.elements.currency.value.toLowerCase()];
    form.elements.amount.dispatchEvent(new Event('input', { bubbles: true }));
});
