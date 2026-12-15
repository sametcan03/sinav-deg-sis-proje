// Optik şablon formu: satır önizlemesi.
// Her alan, örnek optik satırının üstünde renkli bir blok olarak çizilir. Blok kenarından sürüklenince
// boyutlanır, ortasından sürüklenince kayar; formdaki başlangıç/bitiş kutuları da birlikte değişir.
// Kutulara sayı yazınca bloklar anında güncellenir. Konumlar 1'den başlar, bitiş dahildir.
(() => {
    const root = document.getElementById('opt-ruler');
    if (!root) return;

    const FIELDS = [
        { key: 'student', label: 'Öğrenci no', s: 'OgrenciNoBaslangic', e: 'OgrenciNoBitis', cls: 'f-student' },
        { key: 'name', label: 'Ad soyad', s: 'TamAdBaslangic', e: 'TamAdBitis', cls: 'f-name' },
        { key: 'booklet', label: 'Kitapçık', s: 'KitapcikBaslangic', e: 'KitapcikBitis', cls: 'f-booklet' },
        { key: 'examType', label: 'Sınav türü', s: 'SinavTurBaslangic', e: 'SinavTurBitis', cls: 'f-exam' },
    ];
    const MAX_POS = 1000;

    const byId = (id) => document.getElementById(id);
    const sampleInput = byId('opt-sample');
    const questionInput = byId('opt-questions');
    const zoomInput = byId('opt-zoom');
    const track = root.querySelector('.opt-track');
    const warn = byId('opt-warn');
    const values = byId('opt-values');

    const num = (id) => {
        const v = parseInt(byId(id)?.value ?? '', 10);
        return Number.isFinite(v) ? v : null;
    };
    const setNum = (id, v) => {
        const el = byId(id);
        if (!el || String(el.value) === String(v)) return;
        el.value = v;
        el.dispatchEvent(new Event('input', { bubbles: true }));
    };
    const esc = (ch) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[ch] ?? ch);
    const clamp = (v, lo, hi) => Math.min(hi, Math.max(lo, v));
    const firstLine = () => (sampleInput.value || '').split(/\r?\n/)[0];
    const questionCount = () => clamp(parseInt(questionInput.value, 10) || 1, 1, 200);

    function ranges() {
        const list = FIELDS
            .map((f) => ({ ...f, start: num(f.s), end: num(f.e) }))
            .filter((f) => f.start !== null && f.end !== null);
        const answersStart = num('CevaplarBaslangic');
        if (answersStart !== null) {
            list.push({
                key: 'answers', label: 'Cevaplar', s: 'CevaplarBaslangic', cls: 'f-answers', answers: true,
                start: answersStart, end: answersStart + questionCount() - 1,
            });
        }
        return list;
    }

    function overlaps(list) {
        const problems = [];
        const bad = new Set();
        for (let i = 0; i < list.length; i++) {
            const a = list[i];
            if (a.end < a.start) {
                problems.push(`${a.label}: bitiş, başlangıçtan önce olamaz.`);
                bad.add(a.key);
            }
            for (let j = i + 1; j < list.length; j++) {
                const b = list[j];
                if (a.start <= b.end && b.start <= a.end) {
                    problems.push(`${a.label} ile ${b.label} aynı karakterleri kullanıyor.`);
                    bad.add(a.key);
                    bad.add(b.key);
                }
            }
        }
        return { problems, bad };
    }

    function render() {
        const cell = parseInt(zoomInput.value, 10) || 18;
        const line = firstLine();
        const list = ranges();
        const { problems, bad } = overlaps(list);
        const total = Math.max(line.length, ...list.map((r) => r.end), 20) + 4;

        // Her karakter konumunun hangi alana ait olduğu (renklendirme için).
        const owner = new Array(total + 1).fill(null);
        for (const r of list) for (let p = r.start; p <= Math.min(r.end, total); p++) owner[p] ??= r.cls;

        let ticks = '';
        let chars = '';
        for (let p = 1; p <= total; p++) {
            ticks += `<span>${p === 1 || p % 5 === 0 ? p : ''}</span>`;
            const ch = line[p - 1];
            const shown = ch === undefined ? '' : ch === ' ' ? '·' : esc(ch);
            const cls = [owner[p] ?? '', ch === ' ' ? 'sp' : '', owner[p] ? 'own' : ''].join(' ');
            chars += `<span class="${cls}" title="${p}. karakter">${shown}</span>`;
        }

        let bands = '';
        for (const r of list) {
            const width = (r.end - r.start + 1) * cell;
            const span = r.start === r.end ? `${r.start}` : `${r.start}–${r.end}`;
            const text = r.answers ? `${r.label} · ${r.end - r.start + 1} soru · ${span}` : `${r.label} · ${span}`;
            let qTicks = '';
            if (r.answers) for (let i = 1; i < r.end - r.start + 1; i++) qTicks += `<i class="q" style="left:${i * cell}px"></i>`;
            bands += `<div class="opt-band ${r.cls}${bad.has(r.key) ? ' bad' : ''}" data-key="${r.key}"
                        style="left:${(r.start - 1) * cell}px;width:${width}px" title="${text}">
                        ${qTicks}<span class="h l" data-mode="left"></span><span class="lbl">${text}</span><span class="h r" data-mode="right"></span>
                      </div>`;
        }

        track.style.setProperty('--cell', `${cell}px`);
        track.style.width = `${total * cell}px`;
        track.innerHTML = `<div class="opt-row opt-ticks">${ticks}</div>
                           <div class="opt-row opt-chars">${chars}</div>
                           <div class="opt-bands">${bands}</div>`;

        warn.classList.toggle('d-none', problems.length === 0);
        warn.innerHTML = problems.map((p) => `<div><i class="bi bi-exclamation-triangle me-1"></i>${p}</div>`).join('');

        renderValues(list, line);
    }

    function renderValues(list, line) {
        if (!line) {
            values.innerHTML = '<div class="small text-body-secondary">Okunan değerleri görmek için yukarıya optik dosyanızdan bir satır yapıştırın.</div>';
            return;
        }
        const blank = byId('BosIsaret')?.value ?? ' ';
        const multi = byId('CokluIsaret')?.value ?? '*';
        let html = '';
        for (const r of list) {
            if (r.answers) continue;
            const v = line.slice(r.start - 1, r.end).trim();
            html += `<div class="opt-val ${r.cls}"><div class="k">${r.label}</div><div class="v">${v ? [...v].map(esc).join('') : '<span class="text-body-secondary">(boş)</span>'}</div></div>`;
        }
        const answers = list.find((r) => r.answers);
        if (answers) {
            let chips = '';
            for (let i = 0; i <= answers.end - answers.start; i++) {
                const ch = line[answers.start - 1 + i];
                let label, cls = '';
                if (ch === undefined) { label = '—'; cls = 'none'; }
                else if (ch === multi) { label = 'çok'; cls = 'multi'; }
                else if (ch === blank || ch === ' ') { label = 'boş'; cls = 'blank'; }
                else label = esc(ch);
                chips += `<span class="${cls}"><b>${i + 1}</b>${label}</span>`;
            }
            html += `<div class="opt-val f-answers wide"><div class="k">Cevaplar</div><div class="opt-ans">${chips}</div></div>`;
        }
        values.innerHTML = html;
    }

    // ---- Sürükleme: kenardan boyutlandır, ortadan taşı ----
    let drag = null;

    track.addEventListener('pointerdown', (e) => {
        const band = e.target.closest('.opt-band');
        if (!band) return;
        const r = ranges().find((x) => x.key === band.dataset.key);
        if (!r) return;
        drag = {
            key: r.key, s: r.s, e: r.e, answers: !!r.answers,
            mode: e.target.dataset.mode ?? 'move',
            x: e.clientX, start: r.start, end: r.end,
            cell: parseInt(zoomInput.value, 10) || 18,
        };
        track.setPointerCapture(e.pointerId);
        track.classList.add('dragging');
        e.preventDefault();
    });

    track.addEventListener('pointermove', (e) => {
        if (!drag) return;
        const d = Math.round((e.clientX - drag.x) / drag.cell);
        let start = drag.start, end = drag.end;
        if (drag.mode === 'left') start = clamp(drag.start + d, 1, drag.end);
        else if (drag.mode === 'right') end = clamp(drag.end + d, drag.start, MAX_POS);
        else {
            const shift = clamp(d, 1 - drag.start, MAX_POS - drag.end);
            start = drag.start + shift;
            end = drag.end + shift;
        }
        if (drag.answers) {
            setNum('CevaplarBaslangic', start);
            if (drag.mode !== 'move') questionInput.value = end - start + 1;
        } else {
            setNum(drag.s, start);
            setNum(drag.e, end);
        }
        render();
    });

    const endDrag = () => {
        drag = null;
        track.classList.remove('dragging');
    };
    track.addEventListener('pointerup', endDrag);
    track.addEventListener('pointercancel', endDrag);

    // ---- Formdaki değişiklikleri izle ----
    const watched = [...FIELDS.flatMap((f) => [f.s, f.e]), 'CevaplarBaslangic', 'BosIsaret', 'CokluIsaret'];
    for (const id of watched) {
        byId(id)?.addEventListener('input', () => { if (!drag) render(); });
        byId(id)?.addEventListener('change', () => { if (!drag) render(); });
    }
    questionInput.addEventListener('input', render);
    zoomInput.addEventListener('input', render);
    sampleInput.addEventListener('input', () => {
        // Soru sayısını yapıştırılan satırın uzunluğundan tahmin et.
        const answersStart = num('CevaplarBaslangic');
        const line = firstLine();
        if (answersStart !== null && line.length >= answersStart) questionInput.value = line.length - answersStart + 1;
        render();
    });

    if (!sampleInput.value && root.dataset.sample) {
        sampleInput.value = root.dataset.sample;
        sampleInput.dispatchEvent(new Event('input'));
    } else {
        render();
    }
})();
