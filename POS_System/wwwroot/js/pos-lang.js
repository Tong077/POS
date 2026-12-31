// English and Khmer. The pages are written in English; for Khmer this script changes the text on the screen.
// The words are in wwwroot/js/lang-km.js. New text on a page: add one line there.
// Names of products, customers... are not changed: put translate="no" on them.
(function () {
    const words = window.khmerWords;
    document.addEventListener('click', function (e) {
        const button = e.target.closest('[data-lang]');
        if (!button) return;
        document.cookie = 'lang=' + button.dataset.lang + '; path=/; max-age=31536000; samesite=lax';
        location.reload();
    });
    if (!words) { window.t = text => text; return; }
    document.documentElement.lang = 'km';

    const exact = new Map(), patterns = [], memory = new Map();
    for (const [english, khmer] of Object.entries(words)) {
        if (!/\{\d\}/.test(english)) { exact.set(english, khmer); continue; }
        const order = [];
        const source = english.replace(/[.*+?^$()|[\]\\]/g, '\\$&').replace(/\{(\d)\}/g, (_, n) => { order.push(n); return '(.+?)'; });
        patterns.push({ test: new RegExp('^' + source + '$'), order, khmer, size: english.length });
    }
    patterns.sort((a, b) => b.size - a.size); // the most exact one first

    const months = { Jan: 'មករា', Feb: 'កុម្ភៈ', Mar: 'មីនា', Apr: 'មេសា', May: 'ឧសភា', Jun: 'មិថុនា', Jul: 'កក្កដា', Aug: 'សីហា', Sep: 'កញ្ញា', Oct: 'តុលា', Nov: 'វិច្ឆិកា', Dec: 'ធ្នូ' };
    const days = { Mon: 'ចន្ទ', Tue: 'អង្គារ', Wed: 'ពុធ', Thu: 'ព្រហស្បតិ៍', Fri: 'សុក្រ', Sat: 'សៅរ៍', Sun: 'អាទិត្យ' };
    const monthName = '(Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Oct|Nov|Dec)[a-z]*';
    const dates = text => text
        .replace(/\b(Mon|Tue|Wed|Thu|Fri|Sat|Sun)[a-z]*, (?=\d)/g, (_, d) => 'ថ្ងៃ' + days[d] + ' ')
        .replace(new RegExp('\\b(\\d{1,2}) ' + monthName + '\\b', 'g'), (_, d, m) => d + ' ' + months[m])
        .replace(new RegExp('^' + monthName + '( \\d{4})?$'), (_, m, y) => months[m] + (y || ''))
        .replace(/^(Mon|Tue|Wed|Thu|Fri|Sat|Sun)(day|sday|nesday|rsday|urday)?$/, (_, d) => days[d]);

    function one(text) {
        if (exact.has(text)) return exact.get(text);
        for (const p of patterns) {
            const found = p.test.exec(text);
            if (!found) continue;
            const values = {};
            p.order.forEach((n, i) => values[n] = exact.get(found[i + 1]) || dates(found[i + 1]));
            return p.khmer.replace(/\{(\d)\}/g, (_, n) => values[n]);
        }
        return null;
    }
    function change(text) {
        const whole = one(text);
        if (whole !== null) return whole;
        // "Today · Cash" or "First sentence. Second sentence."
        for (const cut of [/( · )/, / (- )/, /(?<=[.!?])( )/]) {
            const parts = text.split(cut);
            if (parts.length < 2) continue;
            let some = false;
            const changed = parts.map(p => { const k = one(p.trim()); if (k !== null) some = true; return k ?? dates(p); });
            if (some) return cut.source === ' (- )' ? changed.join('').replace(/- /g, ' - ') : changed.join('');
        }
        return dates(text);
    }
    window.t = function (text) {
        const clean = String(text).replace(/\s+/g, ' ').trim();
        if (!/[A-Za-z]/.test(clean)) return text;
        if (!memory.has(clean)) { if (memory.size > 5000) memory.clear(); memory.set(clean, change(clean)); }
        const khmer = memory.get(clean);
        if (khmer === clean) return text;
        return (/^\s/.test(text) ? ' ' : '') + khmer + (/\s$/.test(text) ? ' ' : '');
    };

    const attributes = ['placeholder', 'title', 'aria-label', 'data-original-title'];
    const skip = 'script, style, textarea, code, [translate="no"]';
    function text(node) {
        const parent = node.parentElement;
        if (!parent || parent.closest(skip)) return;
        // <select name="ProductId">: the choices are names from the shop
        if (parent.tagName === 'OPTION' && parent.value && parent.closest('select[name$="Id"], select[name="SelectedRole"]')) return;
        const khmer = t(node.data);
        if (khmer === node.data) return;
        // The form must still send the English word
        if (parent.tagName === 'OPTION' && !parent.hasAttribute('value')) parent.setAttribute('value', node.data.trim());
        node.data = khmer;
    }
    function attribute(element, name) {
        const value = element.getAttribute(name);
        if (!value || element.closest(skip)) return;
        const khmer = t(value);
        if (khmer !== value) element.setAttribute(name, khmer);
    }
    function all(root) {
        if (root.nodeType === 3) { text(root); return; }
        if (root.nodeType !== 1) return;
        const walk = document.createTreeWalker(root, NodeFilter.SHOW_TEXT), nodes = [];
        while (walk.nextNode()) nodes.push(walk.currentNode);
        nodes.forEach(text);
        const list = attributes.map(a => '[' + a + ']').join();
        [root, ...root.querySelectorAll(list)].forEach(el => attributes.forEach(a => attribute(el, a)));
    }
    // Runs before the browser draws, so nobody sees the English text first
    new MutationObserver(changes => changes.forEach(function (c) {
        if (c.type === 'childList') c.addedNodes.forEach(all);
        else if (c.type === 'characterData') text(c.target);
        else attribute(c.target, c.attributeName);
    })).observe(document, { childList: true, subtree: true, characterData: true, attributes: true, attributeFilter: attributes });
    all(document.documentElement);
})();
