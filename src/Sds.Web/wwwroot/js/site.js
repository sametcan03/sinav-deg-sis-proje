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

    const unlock = b => {
        b.disabled = false; b.removeAttribute('aria-busy');
        if (b.dataset.label !== undefined) { b.innerHTML = b.dataset.label; delete b.dataset.label; }
    };
    // Çift gönderimi önle: sunucu yanıt verene kadar aynı form yeniden gönderilmez.
    // data-loading="…" olan formlarda (yapay zekâ, 1–2 dk sürebilir) düğmede bu yazı ve dönen simge görünür, kilit uzun tutulur.
    // (Girişe iki kez basmak, ilk istek oturumu açtıktan sonra ikincinin geçersiz sayılmasına yol açıyordu.)
    document.addEventListener('submit', e => {
        const form = e.target;
        if (e.defaultPrevented || form.target || form.hasAttribute('data-allow-resubmit')) return;
        const now = Date.now();
        const lockMs = form.hasAttribute('data-loading') ? 360000 : 15000;
        if (form.dataset.sentAt && now - Number(form.dataset.sentAt) < lockMs) { e.preventDefault(); return; }
        form.dataset.sentAt = String(now);
        const buttons = [...form.querySelectorAll('button[type=submit], button:not([type]), input[type=submit]')];
        // Başka bir betik gönderimi kendisi üstlendiyse (fetch ile) kilitleme.
        setTimeout(() => {
            if (e.defaultPrevented) { delete form.dataset.sentAt; return; }
            buttons.forEach(b => { b.disabled = true; b.setAttribute('aria-busy', 'true'); });
            const msg = form.getAttribute('data-loading'), main = e.submitter || buttons[buttons.length - 1];
            if (msg && main) {
                main.dataset.label = main.innerHTML;
                main.innerHTML = '<span class="spinner-border spinner-border-sm me-1" aria-hidden="true"></span>';
                main.append(msg);
            } else if (msg) {
                // Düğmesiz, dosya seçilince gönderilen form: etiketin yanında bekleme yazısı.
                const note = document.createElement('span');
                note.className = 'small text-body-secondary ms-2';
                note.setAttribute('data-loading-note', '');
                note.innerHTML = '<span class="spinner-border spinner-border-sm me-1" aria-hidden="true"></span>';
                note.append(msg);
                form.querySelectorAll('label.btn').forEach(l => l.classList.add('disabled'));
                form.append(note);
            }
        }, 0);
        setTimeout(() => { delete form.dataset.sentAt; buttons.forEach(unlock); }, lockMs);
    });
    // Geri tuşuyla dönülen sayfada düğmeler yeniden etkin olsun.
    window.addEventListener('pageshow', ev => {
        if (!ev.persisted) return;
        document.querySelectorAll('form[data-sent-at]').forEach(f => {
            delete f.dataset.sentAt;
            f.querySelectorAll('[aria-busy]').forEach(unlock);
            f.querySelectorAll('[data-loading-note]').forEach(n => n.remove());
            f.querySelectorAll('label.btn.disabled').forEach(l => l.classList.remove('disabled'));
        });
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

    // Bütün uyarı mesajları 5 sn sonra kendiliğinden kapanır (soluklaşıp gizlenir).
    document.querySelectorAll('[data-flash]').forEach(el => setTimeout(() => {
        el.style.transition = 'opacity .4s';
        el.style.opacity = '0';
        setTimeout(() => el.style.setProperty('display', 'none', 'important'), 400);
    }, 5000));

    const flash = document.querySelector('[data-flash]');
    const failed = flash && flash.getAttribute('data-flash') === 'Hata';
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

// Sayfa etkileşimleri: dosya seçince gönderme, arama, tablo sıralama, tümünü seçme.
(function () {
    // data-autosubmit: içindeki dosya seçilince form gönderilir.
    document.querySelectorAll('form[data-autosubmit] input[type=file]').forEach(input =>
        input.addEventListener('change', () => { if (input.files.length) input.form.requestSubmit ? input.form.requestSubmit() : input.form.submit(); }));

    // Dosya seçilince etikette dosya adı gösterilir.
    document.querySelectorAll('label input[type=file]').forEach(input => input.addEventListener('change', () => {
        const target = input.closest('label').querySelector('[data-file-name]');
        if (target && input.files.length) target.textContent = input.files[0].name;
    }));

    // data-filter="seçici": yazılan metni içermeyen öğeler gizlenir (data-filter-text ya da metin).
    document.querySelectorAll('input[data-filter]').forEach(input => input.addEventListener('input', () => {
        const q = input.value.toLocaleLowerCase('tr');
        document.querySelectorAll(input.dataset.filter).forEach(el => {
            const text = (el.dataset.filterText || el.textContent).toLocaleLowerCase('tr');
            el.classList.toggle('d-none', q.length > 0 && !text.includes(q));
        });
    }));

    // Seçilebilir satırlar: satıra tıklamak içindeki radyo düğmesini seçer.
    document.querySelectorAll('[data-pick-row]').forEach(row => row.addEventListener('click', e => {
        const radio = row.querySelector('input[type=radio]');
        if (!radio || radio.disabled) return;
        if (e.target !== radio) radio.checked = true;
        row.closest('table').querySelectorAll('[data-pick-row]').forEach(r => r.classList.toggle('selected', r.querySelector('input')?.checked));
    }));

    // Sıralanabilir tablolar: başlığa tıklayınca artan/azalan sıralar.
    document.querySelectorAll('table[data-sortable]').forEach(table => {
        table.querySelectorAll('th[data-sort]').forEach((th, _, all) => th.addEventListener('click', () => {
            const index = Array.from(th.parentNode.children).indexOf(th);
            const asc = th.dataset.dir !== 'asc';
            all.forEach(h => delete h.dataset.dir);
            th.dataset.dir = asc ? 'asc' : 'desc';
            const tbody = table.tBodies[0];
            const value = row => {
                const cell = row.children[index];
                return th.dataset.sort === 'num' ? parseFloat(cell.dataset.value ?? cell.textContent.replace(',', '.')) || -1 : cell.textContent.trim();
            };
            Array.from(tbody.rows).sort((a, b) => {
                const x = value(a), y = value(b);
                const r = typeof x === 'number' ? x - y : x.localeCompare(y, 'tr');
                return asc ? r : -r;
            }).forEach(r => tbody.appendChild(r));
        }));
    });

    // Tümünü seç ve seçim sayısı.
    document.querySelectorAll('[data-check-all]').forEach(all => all.addEventListener('change', () => {
        all.closest('table').querySelectorAll('tbody tr:not(.d-none) input[type=checkbox]:not(:disabled)').forEach(c => c.checked = all.checked);
    }));
    document.getElementById('bonus-modal')?.addEventListener('show.bs.modal', () => {
        const n = document.querySelectorAll('input[name=ogrenciIdler]:checked').length;
        const el = document.querySelector('[data-selected-count]');
        if (el) el.textContent = n > 0 ? `${n} seçili öğrenciye eklenecek.` : 'Seçim yok: sınava giren tüm öğrencilere eklenecek.';
    });

    // Tablo düzeni: sayı/tarih sütunları eşit ve ortalı, işlem sütunu dar; metin sütunları kalan genişliği paylaşır.
    // Sayfaların yapısını değiştirmez, yalnızca sütunlara sınıf ekler (data-plain olan tablolar atlanır).
    const numRe = /^[%#+\-−]?\s*[%]?\d[\d.,\s/%:+\-−]*(?:\s*(?:puan|soru|öğr\.?))?$/i;
    const dateRe = /^(?:\d{1,2}[.\/]\d{1,2}[.\/]\d{4}(?:\s+\d{1,2}:\d{2}(?::\d{2})?)?|\d{4}-\d{4}(?:\s+\S+)?(?:\s+\(bu dönem\))?)$/;
    const empty = t => t === '' || t === '—' || t === '-' || t === '–';
    window.sdsPolishTables = root => (root || document).querySelectorAll('main table.table').forEach(table => {
        if (table.matches('[data-plain], .matrix, .map-grid') || table.dataset.polished) return;
        table.dataset.polished = '1';
        const head = table.tHead?.rows[table.tHead.rows.length - 1];
        const rows = [...table.tBodies].flatMap(b => [...b.rows]).filter(r => !r.querySelector('td[colspan]'));
        if (!head || !rows.length) return;
        [...head.cells].forEach((th, i) => {
            if (th.colSpan > 1) return;
            const cells = rows.map(r => r.cells[i]).filter(Boolean);
            if (!cells.length || cells.some(c => c.querySelector('input:not([type=hidden]), select, textarea'))) return;
            const texts = cells.map(c => c.innerText.replace(/\s+/g, ' ').trim());
            const filled = texts.filter(t => !empty(t));
            let cls = null;
            if (cells.every(c => c.innerText.trim() === '' && c.querySelector('a.btn, button, form'))) cls = 'col-act';
            else if (filled.length && filled.every(t => dateRe.test(t))) cls = 'col-date';
            else if (filled.length && filled.every(t => t.length <= 14 && numRe.test(t))) cls = 'col-num';
            else if (filled.length && filled.every(t => t.length <= 3)) cls = 'col-num';
            if (!cls) return;
            th.classList.add(cls); cells.forEach(c => c.classList.add(cls));
        });
    });
    window.sdsPolishTables();

    // data-confirm-click: düğmeye özel onay (aynı formda farklı işlem için).
    document.querySelectorAll('[data-confirm-click]').forEach(btn => btn.addEventListener('click', e => {
        if (!confirm(btn.dataset.confirmClick)) e.preventDefault();
    }));
})();
