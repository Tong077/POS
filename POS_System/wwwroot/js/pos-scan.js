// Read a barcode with the camera of the phone or laptop. The reader itself is in wwwroot/lib/html5-qrcode.
// Usage: scanBarcode(code => 'text to show' or false to close)   or   <button data-scan="#Barcode"> to fill one field
(function () {
    const lib = new URL('../lib/html5-qrcode/html5-qrcode.min.js', document.currentScript.src).href;
    let loading;
    const load = () => loading = loading || new Promise(function (resolve, reject) {
        const s = document.createElement('script');
        s.src = lib;
        s.onload = resolve;
        s.onerror = () => { loading = null; reject(); };
        document.head.append(s);
    });

    let audio;
    function beep() {
        try {
            audio = audio || new AudioContext();
            const o = audio.createOscillator(), g = audio.createGain();
            o.frequency.value = 1200; g.gain.value = 0.08;
            o.connect(g).connect(audio.destination);
            o.start(); o.stop(audio.currentTime + 0.09);
        } catch { }
        if (navigator.vibrate) navigator.vibrate(60);
    }

    window.scanBarcode = async function (onCode) {
        if (document.querySelector('.scan-window')) return;
        const box = document.createElement('dialog');
        box.className = 'scan-window';
        box.setAttribute('aria-label', 'Scan with the camera');
        box.innerHTML = `<h4>Scan with the camera</h4>
            <div id="scanView"></div>
            <p id="scanText" role="status">Starting the camera...</p>
            <div class="add-buttons">
                <label class="btn btn-light">Take a photo<input type="file" accept="image/*" capture="environment" hidden></label>
                <button type="button" class="btn btn-primary">Close</button>
            </div>`;
        document.body.append(box);
        box.showModal();
        const text = box.querySelector('#scanText'), view = box.querySelector('#scanView');
        let reader, live = false, last = '', lastTime = 0, closed = false;

        function found(code) {
            const now = Date.now();
            if (closed || (code === last && now - lastTime < 2000)) { if (code === last) lastTime = now; return; } // still the same item in front of the camera
            last = code; lastTime = now;
            beep();
            const answer = onCode(code);
            if (answer === false || answer === undefined) box.close();
            else { text.textContent = answer; text.className = 'ok'; }
        }
        async function stop() {
            if (!live) return;
            live = false;
            try { await reader.stop(); } catch { }
        }
        box.addEventListener('keydown', e => e.stopPropagation()); // Escape closes only this window
        box.addEventListener('close', () => { closed = true; stop(); box.remove(); });
        box.querySelector('.btn-primary').addEventListener('click', () => box.close());
        box.querySelector('input').addEventListener('change', async function () {
            if (!this.files.length || !reader) return;
            await stop();
            view.hidden = true;
            text.className = '';
            text.textContent = 'Reading the photo...';
            try { last = ''; found((await reader.scanFileV2(this.files[0], false)).decodedText); }
            catch { text.textContent = 'No barcode found in the photo. Go closer and try again.'; }
            this.value = '';
        });

        try { await load(); } catch { text.textContent = 'No connection to the server. Please try again.'; return; }
        if (closed) return;
        const F = Html5QrcodeSupportedFormats;
        reader = new Html5Qrcode('scanView', {
            formatsToSupport: [F.EAN_13, F.EAN_8, F.UPC_A, F.UPC_E, F.CODE_128, F.CODE_39, F.ITF, F.QR_CODE],
            experimentalFeatures: { useBarCodeDetectorIfSupported: true }, verbose: false
        });
        // Browsers give the camera only to https pages. A photo always works
        if (!isSecureContext || !navigator.mediaDevices) { view.hidden = true; text.textContent = 'The live camera needs an https address. Please use "Take a photo".'; return; }
        try {
            await reader.start({ facingMode: 'environment' }, { fps: 12, qrbox: (w, h) => ({ width: Math.max(60, Math.floor(w * .9)), height: Math.max(60, Math.floor(h * .55)) }) }, found, () => { });
            live = true;
            if (closed) stop();
            else if (!text.className) text.textContent = 'Hold the barcode in front of the camera.';
        } catch {
            view.hidden = true;
            text.textContent = 'The camera did not start. Allow the camera in your browser, or use "Take a photo".';
        }
    };

    document.addEventListener('click', function (e) {
        const button = e.target.closest('[data-scan]');
        if (!button) return;
        scanBarcode(function (code) {
            const input = document.querySelector(button.dataset.scan);
            input.value = code;
            input.dispatchEvent(new Event('input', { bubbles: true }));
            return false;
        });
    });
})();
