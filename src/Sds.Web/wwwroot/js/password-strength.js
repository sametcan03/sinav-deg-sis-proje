// Şifre değiştirme: kurallar (PasswordPolicy ile aynı) ve güç göstergesi anlık; kurallar sağlanmadan kaydedilemez.
(() => {
    const form = document.querySelector('[data-password-form]');
    if (!form) return;
    const current = form.querySelector('#GuncelSifre'); // yalnız şifre değiştirmede; kodla belirlemede yok
    const next = form.querySelector('#YeniSifre');
    const confirm = form.querySelector('#OnaylamaSifresi');
    const submit = form.querySelector('button[type=submit]');
    const bar = form.querySelector('[data-strength-bar]');
    const label = form.querySelector('[data-strength-label]');
    const special = c => !/[\p{L}\p{N}\s]/u.test(c);
    const rules = {
        length: p => p.length >= 12,
        upper: p => /\p{Lu}/u.test(p),
        digit: p => /\p{N}/u.test(p),
        special: p => [...p].some(special),
        match: p => p.length > 0 && p === confirm.value
    };
    const levels = [
        { text: 'Zayıf', color: '#dc3545', width: 25 },
        { text: 'Orta', color: '#fd7e14', width: 50 },
        { text: 'Güçlü', color: '#20c997', width: 75 },
        { text: 'Çok güçlü', color: '#198754', width: 100 }
    ];
    const strength = p => {
        const required = ['length', 'upper', 'digit', 'special'].filter(r => rules[r](p)).length;
        if (required < 4) return required <= 2 ? 0 : 1;
        return p.length >= 16 && /\p{Ll}/u.test(p) ? 3 : 2;
    };
    const update = () => {
        const p = next.value;
        let ok = true;
        for (const [name, test] of Object.entries(rules)) {
            const pass = test(p);
            ok &&= pass;
            const item = form.querySelector(`[data-rule="${name}"]`);
            item.classList.toggle('text-success', pass);
            item.classList.toggle('text-body-secondary', !pass);
            item.querySelector('i').className = pass ? 'bi bi-check-circle-fill me-1' : 'bi bi-circle me-1';
        }
        if (p.length === 0) {
            bar.style.width = '0';
            label.textContent = '';
        } else {
            const level = levels[strength(p)];
            bar.style.width = level.width + '%';
            bar.style.background = level.color;
            label.textContent = level.text;
            label.style.color = level.color;
        }
        submit.disabled = !ok || (current && current.value.length === 0);
    };
    [current, next, confirm].filter(Boolean).forEach(i => i.addEventListener('input', update));
    form.addEventListener('submit', e => { update(); if (submit.disabled) e.preventDefault(); });
    update();
})();
