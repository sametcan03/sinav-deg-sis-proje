// Tema, mobil menü ve onay pencereleri.
(function () {
    document.querySelectorAll('[data-toggle-theme]').forEach(btn => btn.addEventListener('click', () => {
        const next = document.documentElement.getAttribute('data-bs-theme') === 'dark' ? 'light' : 'dark';
        document.documentElement.setAttribute('data-bs-theme', next);
        try { localStorage.setItem('sds-theme', next); } catch (e) { }
        document.dispatchEvent(new CustomEvent('sds:theme', { detail: next }));
    }));

    document.querySelectorAll('[data-toggle-sidebar]').forEach(btn => btn.addEventListener('click', () => {
        document.getElementById('sidebar')?.classList.toggle('show');
    }));

    // Şifre alanını göster/gizle.
    document.querySelectorAll('[data-toggle-password]').forEach(btn => btn.addEventListener('click', () => {
        const input = document.getElementById(btn.getAttribute('data-toggle-password'));
        const show = input.type === 'password';
        input.type = show ? 'text' : 'password';
        btn.querySelector('i').className = show ? 'bi bi-eye-slash' : 'bi bi-eye';
        btn.title = show ? 'Şifreyi gizle' : 'Şifreyi göster';
    }));

    // data-confirm="..." olan formlar gönderilmeden önce onay ister.
    document.addEventListener('submit', e => {
        const message = e.target.getAttribute('data-confirm');
        if (message && !confirm(message)) e.preventDefault();
    });

    // Cevap anahtarı kutuları: yazınca sonrakine geç.
    document.querySelectorAll('[data-autonext]').forEach((input, i, all) => input.addEventListener('input', () => {
        input.value = input.value.toUpperCase();
        if (input.value.length >= 1 && !input.hasAttribute('data-multi') && all[i + 1]) all[i + 1].focus();
    }));
})();

// Form değerlerinin korunması: gönderilen form hata ile geri dönerse değerler yeniden doldurulur,
// yalnızca hatalı alan (sunucu bildirdiyse) temizlenip işaretlenir. Başarılı gönderimde kayıt silinir.
(function () {
    const key = form => 'sds-form:' + location.pathname + ':' + (form.getAttribute('action') || '');
    const store = (() => { try { return window.sessionStorage; } catch (e) { return null; } })();
    if (!store) return;

    document.addEventListener('submit', e => {
        const form = e.target;
        if (e.defaultPrevented || (form.method || '').toLowerCase() !== 'post' || form.enctype === 'multipart/form-data') return;
        const values = [];
        form.querySelectorAll('input, select, textarea').forEach(el => {
            if (!el.name || el.type === 'hidden' || el.type === 'password' || el.type === 'file' || el.name === '__RequestVerificationToken') return;
            values.push([el.name, el.type === 'checkbox' || el.type === 'radio' ? (el.checked ? '1' : '0') : el.value, el.type, el.value]);
        });
        try { store.setItem(key(form), JSON.stringify(values)); } catch (err) { }
    }, true);

    const flash = document.querySelector('[data-flash]');
    const failed = flash && flash.getAttribute('data-flash') === 'Error';
    const badFields = (flash?.getAttribute('data-flash-fields') || '').split(',').filter(Boolean);
    document.querySelectorAll('form[method="post"], form[method="POST"]').forEach(form => {
        let saved = null;
        try { saved = JSON.parse(store.getItem(key(form)) || 'null'); store.removeItem(key(form)); } catch (err) { }
        if (!saved || !failed) return;
        saved.forEach(([name, value, type, original]) => {
            form.querySelectorAll(`[name="${CSS.escape(name)}"]`).forEach(el => {
                if (el.type === 'hidden') return;
                if (type === 'checkbox' || type === 'radio') { if (el.value === original) el.checked = value === '1'; }
                else el.value = value;
            });
        });
        badFields.forEach(name => form.querySelectorAll(`[name="${CSS.escape(name)}"]`).forEach(el => {
            if (el.type === 'hidden') return;
            if (el.tagName !== 'SELECT') el.value = '';
            el.classList.add('is-invalid');
            el.focus();
        }));
    });
})();
