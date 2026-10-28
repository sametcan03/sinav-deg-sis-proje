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
