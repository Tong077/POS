// Pictures page: choose one or many pictures, see them first, then upload them together
(function () {
    const $id = id => document.getElementById(id);
    const MAX_SIZE = 5 * 1024 * 1024, TYPES = ['image/jpeg', 'image/png', 'image/gif', 'image/webp'], TOGETHER = 3;
    const form = $id('uploadForm'), input = $id('files'), list = $id('uploadList'), button = $id('uploadButton'),
        clear = $id('uploadClear'), text = $id('uploadText'), bar = $id('uploadBar');
    let pictures = [], sending = false; // { file, url, state: ready | sending | saved | bad, message }

    const count = n => n + (n === 1 ? ' picture' : ' pictures');
    const ready = () => pictures.filter(p => p.state === 'ready');

    function draw() {
        list.replaceChildren(...pictures.map(function (p) {
            const box = document.createElement('div');
            box.className = 'upload-item ' + p.state;
            box.innerHTML = `<img src="${p.url}" alt=""><span>${escapeHtml(p.file.name)}</span>${p.message ? `<small>${escapeHtml(p.message)}</small>` : ''}
                ${p.state === 'sending' ? '<b><i class="fa-solid fa-spinner fa-spin"></i></b>' : p.state === 'saved' ? '<b><i class="fa-solid fa-check"></i></b>' : ''}
                ${sending ? '' : `<button type="button" aria-label="Remove ${escapeHtml(p.file.name)}" title="Remove"><i class="fa-solid fa-xmark"></i></button>`}`;
            box.querySelector('button')?.addEventListener('click', () => remove(p));
            return box;
        }));
        const n = ready().length;
        button.disabled = sending || n === 0;
        button.textContent = n > 0 && !sending ? 'Upload ' + count(n) : sending ? 'Uploading...' : 'Upload';
        clear.hidden = sending || pictures.length === 0;
        input.disabled = sending;
    }

    function add(files) {
        for (const file of files) {
            if (pictures.some(p => p.file.name === file.name && p.file.size === file.size && p.file.lastModified === file.lastModified)) continue; // chosen two times
            const message = !TYPES.includes(file.type) ? 'Only JPG, PNG, GIF or WEBP.' : file.size > MAX_SIZE ? 'Bigger than 5MB.' : file.size === 0 ? 'This file is empty.' : '';
            pictures.push({ file, url: URL.createObjectURL(file), state: message ? 'bad' : 'ready', message });
        }
        text.textContent = '';
        draw();
    }

    function remove(p) {
        URL.revokeObjectURL(p.url);
        pictures = pictures.filter(x => x !== p);
        draw();
    }

    async function send(p) {
        p.state = 'sending';
        draw();
        const data = new FormData();
        data.append('file', p.file);
        data.append('__RequestVerificationToken', form.querySelector('[name="__RequestVerificationToken"]').value);
        try {
            const response = await fetch(form.dataset.one, { method: 'POST', body: data });
            const answer = response.ok && !response.redirected ? await response.json() : { success: false, message: response.redirected ? 'Please log in again.' : 'The server did not accept it.' };
            p.state = answer.success ? 'saved' : 'bad';
            p.message = answer.success ? '' : answer.message;
        } catch {
            p.state = 'ready'; // it can be tried again
            p.message = 'No connection. Try again.';
        }
    }

    form.addEventListener('submit', async function (e) {
        e.preventDefault();
        e.stopImmediatePropagation(); // the button is controlled here
        const waiting = ready(), total = waiting.length;
        if (sending || total === 0) return;
        sending = true;
        waiting.forEach(p => p.message = '');
        let done = 0;
        const step = () => {
            text.textContent = done + ' of ' + total;
            bar.firstElementChild.style.width = done / total * 100 + '%';
        };
        bar.hidden = false;
        step();
        const work = async () => { while (waiting.length) { await send(waiting.shift()); done++; step(); draw(); } };
        await Promise.all(Array.from({ length: TOGETHER }, work));
        sending = false;

        const saved = pictures.filter(p => p.state === 'saved');
        saved.forEach(p => URL.revokeObjectURL(p.url));
        pictures = pictures.filter(p => p.state !== 'saved'); // only the ones with a problem stay
        bar.hidden = true;
        text.textContent = '';
        draw();
        const failed = total - saved.length;
        if (failed) notify('warning', (saved.length ? count(saved.length) + ' saved. ' : '') + count(failed) + ' not saved. Look at the message under the picture.');
        else notify('success', count(saved.length) + ' saved.');
        if (saved.length) refreshPictures();
    }, true);

    input.required = false; // the list decides, not the field
    input.addEventListener('change', () => { const files = [...input.files]; input.value = ''; add(files); });
    clear.addEventListener('click', () => { pictures.forEach(p => URL.revokeObjectURL(p.url)); pictures = []; draw(); });
    document.addEventListener('paste', function (e) { // Ctrl + V
        const files = [...(e.clipboardData?.files || [])];
        if (files.length && !sending) add(files);
    });
    window.addEventListener('beforeunload', e => { if (sending) e.preventDefault(); });
    draw();

    // The pictures that are already uploaded
    async function refreshPictures() {
        try {
            const page = new DOMParser().parseFromString(await (await fetch(location.href)).text(), 'text/html');
            $id('allPictures').replaceWith(page.getElementById('allPictures'));
            setupPictures();
        } catch { location.reload(); }
    }

    function setupPictures() {
        const boxes = [...document.querySelectorAll('input[name="selected"]')], askDelete = $id('askDelete');
        if (!askDelete) return;
        const update = () => {
            const selected = boxes.filter(b => b.checked).length;
            askDelete.disabled = selected === 0;
            $id('deleteCount').textContent = selected;
        };
        $id('removeForm').addEventListener('change', update);
        $id('selectAll').addEventListener('click', () => {
            const all = boxes.every(b => b.checked);
            boxes.forEach(b => b.checked = !all);
            update();
        });
        $id('showUnused').addEventListener('click', function () {
            const on = document.querySelector('.picture-grid').classList.toggle('only-unused');
            this.setAttribute('aria-pressed', on);
            this.classList.toggle('active', on);
        });
        update();
    }
    setupPictures();
})();
