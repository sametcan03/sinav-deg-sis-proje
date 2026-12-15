// Hızlı tur: seçili panelin adımlarını (_Layout'taki #tour-steps) sırayla gösterir, gerekirse sayfa değiştirir.
// Adım sayfalar arası sessionStorage'da taşınır; kapatılan tur kullanıcı ve panel için bir daha kendiliğinden açılmaz.
(function () {
    const data = document.getElementById('tour-steps');
    if (!data) return;
    const steps = JSON.parse(data.textContent);
    const seenKey = `sds-tour-seen-${data.dataset.user}-${data.dataset.panel}`;
    const stepKey = `sds-tour-step-${data.dataset.user}-${data.dataset.panel}`; // panel değişince başka panelin adımı taşınmaz
    const courseKey = 'sds-tour-course';
    const store = {
        get: (s, k) => { try { return s.getItem(k); } catch (e) { return null; } },
        set: (s, k, v) => { try { v === null ? s.removeItem(k) : s.setItem(k, v); } catch (e) { /* depolama kapalı */ } }
    };
    const norm = p => {
        const x = (p || '/').toLowerCase().replace(/\/+$/, '');
        return x === '' || x === '/anasayfa' ? '/anasayfa/liste' : x;
    };

    // Ana sayfadaki ilk dersin adresi "ders" adımları için saklanır.
    const firstCourse = document.querySelector('a.course-card');
    if (firstCourse) store.set(sessionStorage, courseKey, firstCourse.getAttribute('href'));

    const pageOf = step => {
        if (!step.sayfa) return null;
        if (step.sayfa === 'ders') return store.get(sessionStorage, courseKey);
        return step.sayfa;
    };

    let card = null, marks = [], timer = null, index = 0;

    const clearMarks = () => { marks.forEach(m => m.remove()); marks = []; };
    const place = (scroll) => {
        const targets = (steps[index].hedefler || [])
            .map(s => document.querySelector(s))
            .filter(el => el && el.getBoundingClientRect().width > 4);
        if (scroll && targets[0]) targets[0].scrollIntoView({ block: 'center' });
        clearMarks();
        let coversCard = false;
        targets.forEach((el, k) => {
            const r = el.getBoundingClientRect();
            const m = document.createElement('div');
            m.className = 'tour-mark' + (k === 0 ? ' tour-mark-first' : '');
            m.setAttribute('aria-hidden', 'true');
            Object.assign(m.style, { left: `${r.left - 4}px`, top: `${r.top - 4}px`, width: `${r.width + 8}px`, height: `${r.height + 8}px` });
            document.body.appendChild(m);
            marks.push(m);
            if (r.left < 460 && r.bottom > window.innerHeight - 340) coversCard = true;
        });
        card.classList.toggle('tour-right', coversCard);
    };

    const close = () => {
        store.set(sessionStorage, stepKey, null);
        store.set(localStorage, seenKey, '1');
        clearMarks();
        clearInterval(timer);
        window.removeEventListener('scroll', onMove, true);
        window.removeEventListener('resize', onMove);
        card?.remove();
        card = null;
    };
    const onMove = () => card && place(false);

    const go = k => {
        store.set(sessionStorage, stepKey, String(k));
        const target = pageOf(steps[k]);
        if (target && norm(new URL(target, location.href).pathname) !== norm(location.pathname)) {
            location.assign(target);
            return;
        }
        show(k);
    };

    const show = k => {
        index = Math.max(0, Math.min(k, steps.length - 1));
        const step = steps[index];
        const last = index === steps.length - 1;
        if (!card) {
            card = document.createElement('div');
            card.id = 'tour';
            card.className = 'tour-card no-print';
            card.setAttribute('role', 'dialog');
            card.setAttribute('aria-label', 'Hızlı tur');
            document.body.appendChild(card);
            timer = setInterval(onMove, 400);
            window.addEventListener('scroll', onMove, true);
            window.addEventListener('resize', onMove);
        }
        card.innerHTML = `
            <div class="d-flex align-items-start justify-content-between gap-3 mb-2">
                <div>
                    <div class="small text-body-secondary" data-tour-count>Hızlı tur · ${index + 1}/${steps.length}</div>
                    <h3 class="h6 fw-bold mb-0" data-tour-title></h3>
                </div>
                <button type="button" class="btn-close" data-tour-close aria-label="Turu kapat"></button>
            </div>
            <p class="tour-text small mb-0" data-tour-text></p>
            <div class="d-flex justify-content-end gap-2 mt-3">
                <button type="button" class="btn btn-sm btn-soft" data-tour-close>Kapat</button>
                <button type="button" class="btn btn-sm btn-soft" data-tour-back ${index === 0 ? 'disabled' : ''}>Geri</button>
                <button type="button" class="btn btn-sm btn-primary tour-next" data-tour-next>${last ? 'Bitir' : 'İleri'}</button>
            </div>`;
        card.querySelector('[data-tour-title]').textContent = step.baslik;
        card.querySelector('[data-tour-text]').textContent = step.metin;
        card.querySelectorAll('[data-tour-close]').forEach(b => b.addEventListener('click', close));
        card.querySelector('[data-tour-back]').addEventListener('click', () => go(index - 1));
        card.querySelector('[data-tour-next]').addEventListener('click', () => (last ? close() : go(index + 1)));
        place(true);
    };

    document.getElementById('tour-start')?.addEventListener('click', () => go(0));

    // Panel seçimi ekranında tur kendiliğinden açılmaz (seçimden önce sayfayı değiştirmesin); panel seçilince başlar.
    if (norm(location.pathname).startsWith('/anasayfa/panelsec')) return;

    const stored = Number(store.get(sessionStorage, stepKey));
    if (store.get(sessionStorage, stepKey) !== null && Number.isInteger(stored)) show(stored);
    else if (store.get(localStorage, seenKey) !== '1' && store.get(localStorage, 'sds-tour-auto') !== 'off') go(0); // ilk adımın sayfası açılır
})();
