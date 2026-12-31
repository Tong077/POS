// The screen for the customer. The Sell page in the same browser sends the cart (Views/Pos/postscript.cshtml)
(function () {
    const $id = id => document.getElementById(id);
    const channel = new BroadcastChannel('customer-screen-' + document.body.dataset.user);
    let thanksTimer = 0;
    const show = name => ['hello', 'order', 'thanks'].forEach(id => $id(id).hidden = id !== name);

    channel.onmessage = function ({ data }) {
        if (data.type === 'thanks') {
            $id('thanksText').textContent = data.label;
            $id('thanksMoney').textContent = data.money;
            show('thanks');
            clearTimeout(thanksTimer);
            thanksTimer = setTimeout(() => { thanksTimer = 0; show('hello'); }, 15000);
            return;
        }
        if (data.type !== 'cart') return;
        if (!data.items.length) { if (!thanksTimer) show('hello'); return; } // let the customer read the change
        clearTimeout(thanksTimer);
        thanksTimer = 0;
        $id('lines').innerHTML = data.items.map(i => `<li><span>${escapeHtml(i.name)}<small>${escapeHtml(i.detail)}</small></span><b>${escapeHtml(i.total)}</b></li>`).join('');
        $id('lines').lastElementChild.scrollIntoView({ block: 'nearest' });
        $id('less').innerHTML = data.extra.map(([label, money]) => `<p><span>${escapeHtml(label)}</span><b translate="no">${escapeHtml(money)}</b></p>`).join('');
        $id('total').textContent = data.total;
        $id('other').textContent = data.other;
        $id('qr').hidden = !data.khqr;
        $id('qrCode').innerHTML = data.khqr || '';
        show('order');
    };
    channel.postMessage({ type: 'hello' }); // ask the Sell page for the cart
    $id('bigScreen').addEventListener('click', () => document.documentElement.requestFullscreen());
    document.addEventListener('fullscreenchange', () => $id('bigScreen').hidden = !!document.fullscreenElement);
})();
