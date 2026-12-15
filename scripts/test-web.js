#!/usr/bin/env node
// Web arayüzü uçtan uca testi (gerçek tarayıcı ile), yönergedeki rollerle:
//   Dekanlık Yönetimi → bölüm, dönem, not kuralları, bölüm başkanı, optik şablon
//   Bölüm Başkanlığı  → öğretim elemanı hesabı, Bologna'dan ders aktarımı, ders, atama
//   Öğretim Elemanı   → yardımcı atama/kaldırma, öğrenme çıktıları, vize sihirbazı (ornek-veri/ dosyalarıyla), rapor, dönem analizi
//   Şifremi unuttum   → bölüm başkanı talebi onaylar
// Gereksinim: npm i playwright && npx playwright install chromium
// Web uygulaması çalışıyor olmalı (dotnet run --project src/Sds.Web). Giriş sınırı dakikada 10'dur; betik
// 7 giriş yapar, başka bir test betiğinden sonra bir dakika bekleyin.
// Kullanım (depo kökünden): node scripts/test-web.js <dekanlik-eposta> <dekanlik-sifre> [ekran-goruntusu-klasoru]
// Not: "TEST" adlı örnek kayıtlar ekler.

const { chromium } = require('playwright');
const fs = require('fs');
const path = require('path');

const BASE = process.env.WEB_URL || 'http://localhost:5180';
const [deanEmail, deanPassword, shotDir] = process.argv.slice(2);
if (!deanEmail || !deanPassword) {
  console.error('Kullanım: node scripts/test-web.js <dekanlik-eposta> <dekanlik-sifre> [ekran-goruntusu-klasoru]');
  process.exit(2);
}
const DATA = path.join(__dirname, '..', 'ornek-veri');
for (const f of ['optik-ayrik-matematik-vize.txt', 'sinif-listesi-ayrik-matematik.xlsx', 'ogrenme-ciktilari.txt'])
  if (!fs.existsSync(path.join(DATA, f))) { console.error('Örnek veri bulunamadı: ' + f); process.exit(2); }

const suf = Date.now().toString().slice(-8);
let pass = 0, fail = 0, shot = 0;
const consoleErrors = [];
const ok = (cond, label, detail = '') => {
  if (cond) { pass++; console.log('  OK    ' + label); }
  else { fail++; console.log('  HATA  ' + label + (detail ? ': ' + detail : '')); }
};

(async () => {
  const browser = await chromium.launch();
  const context = await browser.newContext({ viewport: { width: 1360, height: 900 }, acceptDownloads: true });
  // Hızlı tur ilk girişte kendiliğinden açılır; akış testlerinde kapalı, en sonda ayrı bağlamda denenir.
  await context.addInitScript(() => { try { localStorage.setItem('sds-tour-auto', 'off'); } catch (e) { } });
  const page = await context.newPage();
  page.on('console', m => { if (m.type() === 'error') consoleErrors.push(`${page.url()}: ${m.text()}`); });
  page.on('pageerror', e => consoleErrors.push(`${page.url()}: ${e.message}`));
  page.on('dialog', d => d.accept()); // data-confirm onayları

  const go = async p => { await page.goto(BASE + p); await page.waitForLoadState('networkidle'); };
  const snap = async name => {
    if (!shotDir) return;
    await page.screenshot({ path: path.join(shotDir, `${String(++shot).padStart(2, '0')}-${name}.png`), fullPage: true });
  };
  const flash = async () => ((await page.locator('[data-flash]').first().textContent().catch(() => '')) || '').trim().replace(/\s+/g, ' ');
  const main = async () => (await page.locator('main').innerText()).replace(/\s+/g, ' ');
  // type belirtilmemiş düğme de gönderme düğmesidir; type="button" olanlar hariç.
  const submit = async form => { await Promise.all([page.waitForLoadState('networkidle'), form.locator('button:not([type=button])').first().click()]); };
  // 6.2 Bir raporun PDF/Excel/Word bağlantılarını indirir; dosya imzası (PDF: %PDF, Excel/Word: PK) denetlenir.
  const downloads = async (id, what) => {
    const links = page.locator(`[data-downloads="${id}"] a[data-format]`);
    const results = [];
    for (let i = 0; i < await links.count(); i++) {
      const fmt = await links.nth(i).getAttribute('data-format');
      const res = await page.request.get(BASE + await links.nth(i).getAttribute('href'));
      const head = (await res.body()).subarray(0, 4).toString();
      results.push(res.ok() && (fmt === 'pdf' ? head === '%PDF' : head.startsWith('PK')) ? fmt : `${fmt}:${res.status()}`);
    }
    ok(results.join(',') === 'pdf,excel,word', `${what} PDF, Excel ve Word indirildi (6.2)`, results.join(','));
  };
  const pick = async (select, text) => {
    const value = await page.locator(`${select} option`, { hasText: text }).first().getAttribute('value');
    await page.selectOption(select, value);
  };
  const login = async (email, password) => {
    await go('/Hesap/Giris');
    await page.fill('#Eposta', email);
    await page.fill('#Sifre', password);
    await Promise.all([page.waitForNavigation(), page.click('main button[type=submit]')]);
  };
  const logout = async () => {
    await page.click('button.app-user');
    await Promise.all([page.waitForNavigation(), page.click('form[action$="/Hesap/Cikis"] button')]);
  };
  const changePassword = async (current, next) => {
    await page.fill('#GuncelSifre', current);
    await page.fill('#YeniSifre', next);
    await page.fill('#OnaylamaSifresi', next);
    await submit(page.locator('main form').first());
  };
  /** Kullanıcı formunu doldurur; hesap şifresiz açılır (şifreyi sahibi e-posta koduyla belirler). */
  const createUser = async (email, name, department, roles) => {
    await go('/Kullanicilar/Olustur');
    await page.fill('#Eposta', email);
    await page.fill('#TamAd', name);
    if (department) await pick('#BolumId', department);
    for (const box of await page.locator('input[name=Roller]').all()) await box.setChecked(roles.includes(await box.getAttribute('value')));
    await submit(page.locator('main form'));
    return await flash();
  };
  // Geliştirme ortamında Web uygulaması e-postaları bu klasöre .eml olarak yazar (Email:PickupDirectory).
  const mailDir = path.join(__dirname, '..', 'src', 'Sds.Web', 'mail-outbox');
  const mailFiles = email => (fs.existsSync(mailDir) ? fs.readdirSync(mailDir) : []).filter(f => f.endsWith('.eml'))
    .map(f => path.join(mailDir, f)).filter(f => fs.readFileSync(f, 'utf8').split(/\r?\n/).includes('To: ' + email));
  /** Adrese gelen yeni kod e-postasını bekler (gönderim arka planda yapılır); konudaki 6 haneli kodu ve metni döner. */
  const waitCode = async (email, before) => {
    for (let i = 0; i < 50; i++) {
      const fresh = mailFiles(email).filter(f => !before.includes(f));
      if (fresh.length) { const text = fs.readFileSync(fresh[0], 'utf8'); return { code: (text.match(/kodunuz: (\d{6})/) || [])[1] || '', text }; }
      await page.waitForTimeout(200);
    }
    return { code: '', text: '' };
  };
  /** Kod iste ekranında e-postayı yazar, kodu e-postadan okuyup doğrular; "Yeni şifre belirle" ekranında kalır. */
  const requestAndVerify = async email => {
    const before = mailFiles(email);
    await page.fill('#Eposta', email);
    await Promise.all([page.waitForURL(/KodDogrula/), page.click('#send-code')]);
    const mail = await waitCode(email, before);
    if ((await page.inputValue('#Eposta')) !== email) await page.fill('#Eposta', email);
    await page.fill('#Kod', mail.code);
    await Promise.all([page.waitForNavigation(), page.click('#verify-code')]);
    return mail;
  };
  /** İlk giriş: giriş ekranından kodla şifre belirler ve o şifreyle girer. */
  const firstLogin = async (email, password) => {
    await go('/Hesap/KodIste');
    await requestAndVerify(email);
    await page.fill('#YeniSifre', password);
    await page.fill('#OnaylamaSifresi', password);
    await Promise.all([page.waitForURL(/Hesap\/Giris/), page.click('#save-password')]);
    await login(email, password);
  };

  try {
    console.log('Web adresi: ' + BASE);

    console.log('\n== Giriş');
    await go('/Dersler');
    ok(page.url().includes('/Hesap/Giris'), 'Girişsiz sayfa giriş ekranına yönlendirir');
    await snap('giris');
    await page.fill('#Eposta', deanEmail);
    await page.fill('#Sifre', 'yanlis-sifre');
    await Promise.all([page.waitForLoadState('networkidle'), page.click('main button[type=submit]')]);
    ok((await page.textContent('body')).includes('E-posta veya şifre hatalı'), 'Yanlış şifre mesajı');
    // Aynı formda (dönüş adresi gizli alanda korunur) doğru şifreyle giriş.
    await page.fill('#Sifre', deanPassword);
    await Promise.all([page.waitForNavigation(), page.click('main button[type=submit]')]);
    ok(page.url().includes('/Dersler'), 'Giriş sonrası istenen sayfaya döner');

    console.log('\n== Dekanlık Yönetimi: bölüm, dönem, bölüm başkanı, optik şablon');
    const nav = await page.locator('nav').first().innerText();
    ok(nav.includes('Yönetim') && (await page.locator('#nav-audit').count()) === 1, 'Dekanlık menüsü (Yönetim, İşlem kayıtları)');
    ok(nav.includes('Genel Bakış') && !nav.includes('Derslerim') && !nav.includes('Sınavlar'), 'Dekanlık ders görmez: menüde Genel Bakış var, Derslerim/Sınavlar yok');
    await go('/');
    ok(page.url().includes('/KurumRaporlari/Fakulte'), 'Dekanlığın açılış sayfası fakültenin genel bakışı', page.url());

    const department = `TEST Web Bölüm ${suf}`;
    await go('/Bolumler');
    await page.fill('form[action$="/Bolumler/Olustur"] [name=Ad]', department);
    await submit(page.locator('form[action$="/Bolumler/Olustur"]'));
    ok((await flash()).includes('eklendi'), 'Bölüm eklendi (Dekanlığın kendi fakültesine)');

    await go('/Donemler');
    if (!(await main()).includes('Açık')) {
      await submit(page.locator('form[action$="/Donemler/Olustur"]'));
      ok((await flash()).includes('açıldı'), 'Açık dönem yoktu, dönem açıldı');
    } else ok(true, 'Fakültede açık dönem var');
    await snap('donemler');

    // Not kuralları: sayfa ve doğrulama (yayımlama yapılmaz; açık dönemlerin kuralı değişmesin)
    await go('/NotKurallari');
    ok((await main()).includes('Sürüm 1') || (await main()).includes('Sürüm '), 'Not kuralları sürümleri listelenir');
    ok((await page.locator('#bands tbody tr').count()) >= 9, 'Harf aralıkları formda');
    await go('/Fakulteler');
    ok((await page.locator('tr:has([data-managed-faculty]) a[href*="/Fakulteler/Duzenle/"]').count()) === 1
        && (await page.locator('a[href*="/Fakulteler/Duzenle/"]').count()) === 1, 'Fakülte listesinde yalnız kendi fakültesi düzenlenir');
    if (!(await page.locator('[data-all-faculties]').count()))
      ok((await page.locator('main tbody tr').count()) === 1, 'Dekanlık yalnız kendi fakültesini görür');
    await go('/NotKurallari');
    ok((await page.inputValue('#GecerliTarih')).length === 10, 'Yürürlük tarihi formda (yönerge: tarih ve dönem)');
    await page.fill('#CiktiZayifEsik', '80');
    await page.fill('#CiktiIyiEsik', '70');
    await page.fill('#Not', 'Web testi (hatalı eşik)');
    await submit(page.locator('form[action$="/NotKurallari/Yayinla"]'));
    ok((await page.textContent('body')).includes('eşiğinden küçük olmalı'), 'Hatalı eşik reddedilir, sürüm yayımlanmaz');
    await snap('not-kurallari');

    const headEmail = `webbb.${suf}@test.local`;
    const headCreated = await createUser(headEmail, 'Web Bölüm Başkanı', department, ['OgretimElemani', 'BolumBaskani']);
    ok(headCreated.includes('hesabı açıldı') && headCreated.includes('İlk giriş'), 'Bölüm başkanı hesabı şifresiz açıldı: ilk giriş e-posta koduyla', headCreated);
    ok((await page.locator('#tempPassword').count()) === 0, 'Geçici şifre üretilmez/gösterilmez');
    await snap('sifresiz-hesap');

    // Dekanlık kullanıcı listesinde fakültenin yalnız öğretim elemanı olan hesapları da görünür; bölüm süzgeci çalışır.
    await go('/Kullanicilar');
    const satirlar = page.locator('tr[data-department]');
    const yalnizOe = await satirlar.evaluateAll(trs => trs.filter(tr => { const r = [...tr.querySelectorAll('td:nth-child(3) .badge')].map(b => b.textContent.trim()); return r.length === 1 && r[0] === 'Öğretim Elemanı'; }).length);
    ok(yalnizOe > 0, 'Dekanlık listesinde fakültenin öğretim elemanları da görünür', String(yalnizOe));
    if (await page.locator('[data-department-filter]').count()) {
      await Promise.all([page.waitForURL(/bolum=/), page.selectOption('[data-department-filter]', { label: department })]);
      await page.waitForLoadState('networkidle');
      const gorunen = await satirlar.evaluateAll(trs => trs.filter(tr => !tr.hidden).map(tr => tr.dataset.department));
      ok(gorunen.length > 0 && gorunen.every(d => d === department), 'Bölüm süzgeci yalnız seçilen bölümü gösterir', gorunen.slice(0, 3).join(','));
    }
    ok((await page.locator('tr[data-department]').count()) <= 100, 'Kullanıcı listesi sayfalıdır (en çok 100 satır)');

    await go('/Dersler/Olustur');
    ok((await main()).includes('Yetkiniz yok'), 'Dekanlık ders tanımlamaz (Bölüm Başkanlığının işi)');
    consoleErrors.length = 0; // bilinçli 403 denemesi konsola "Failed to load resource" yazar

    await go('/OptikSablonlar/Olustur');
    await page.fill('#Ad', `TEST Web Şablon ${suf}`);
    for (const [id, v] of [['OgrenciNoBaslangic', 1], ['OgrenciNoBitis', 12], ['TamAdBaslangic', 13], ['TamAdBitis', 30], ['KitapcikBaslangic', 31], ['KitapcikBitis', 31], ['CevaplarBaslangic', 32]])
      await page.fill('#' + id, String(v));
    await page.uncheck('#AktifMi'); // sınavlarda seçilmesin; yalnızca önizleme denenir
    await page.fill('#opt-sample', '123456789012' + 'ÖRNEK ÖĞRENCİ'.padEnd(18) + 'AAB*CD');
    await page.waitForTimeout(300);
    const cetvel = await page.locator('#opt-values').innerText();
    ok((await page.locator('#opt-ruler .f-student').count()) > 0 && cetvel.includes('123456789012') && cetvel.includes('ÖRNEK ÖĞRENCİ'),
      'Satır önizlemesi: alan blokları çizilir, alanlar okunur', cetvel.slice(0, 120));
    await submit(page.locator('main form'));
    ok(page.url().includes('/OptikSablonlar/Onizleme'), 'Şablon oluşturuldu, önizlemeye geçildi');
    await page.fill('textarea[name=dizeler]', `${'123456789012'}${'ÖRNEK ÖĞRENCİ'.padEnd(18)}AAB*CD`);
    await page.fill('#questionCount', '5');
    await submit(page.locator('main form'));
    ok((await page.textContent('table')).includes('AB*CD'), 'Şablon önizlemesi satırı okur');
    await snap('sablon-onizleme');
    await logout();

    console.log('\n== Bölüm Başkanlığı: öğretim elemanı, ders, atama');
    await login(headEmail, 'Herhangi1234.');
    ok(page.url().includes('/Hesap/Giris') && (await page.textContent('body')).includes('E-posta veya şifre hatalı'), 'Şifresi belirlenmemiş hesap şifreyle giremez');
    // İlk giriş (§3.6): e-posta → 6 haneli kod → yeni şifre belirle.
    await page.click('#first-login');
    await page.waitForURL(/KodIste/);
    await snap('kod-iste');
    await page.fill('#Eposta', 'biri@gmail.com');
    await Promise.all([page.waitForLoadState('networkidle'), page.click('#send-code')]);
    ok(page.url().includes('KodIste') && (await page.textContent('body')).includes('selcuk.edu.tr'), 'Kurum dışı adrese kod gönderilmez');
    let before = mailFiles(headEmail);
    await page.fill('#Eposta', headEmail);
    await Promise.all([page.waitForURL(/KodDogrula/), page.click('#send-code')]);
    ok((await page.textContent('body')).includes('6 haneli doğrulama kodu gönderildi'), 'Kod gönderildi, kod giriş ekranı açıldı');
    ok((await page.inputValue('#Eposta')) === headEmail, 'Adres kod ekranına taşındı (adres çubuğunda değil)');
    ok(!page.url().includes('@') && !page.url().toLowerCase().includes('eposta'), 'Adres URL\'de yok', page.url());
    const firstMail = await waitCode(headEmail, before);
    ok(firstMail.code.length === 6 && firstMail.text.includes('ilk giriş'), 'İlk giriş kodu e-postayla geldi (SMTP yokken mail-outbox klasörüne)');
    await snap('kod-dogrula');
    await page.fill('#Kod', firstMail.code === '000000' ? '111111' : '000000');
    await Promise.all([page.waitForLoadState('networkidle'), page.click('#verify-code')]);
    ok((await page.textContent('body')).includes('Kalan deneme: 4'), 'Hatalı kod: kalan deneme gösterilir');
    await page.fill('#Kod', firstMail.code);
    await Promise.all([page.waitForURL(/SifreBelirle/), page.click('#verify-code')]);
    ok((await main()).includes('ilk şifrenizi belirleyin') || (await page.textContent('body')).includes('ilk şifrenizi belirleyin'), 'Doğru kod: "Yeni şifre belirle" ekranı (ilk giriş)');
    ok(!/[A-Za-z0-9_-]{40,}/.test(page.url()), 'Şifre belirleme belirteci URL\'de yok');
    const headFirst = `WebIlk${suf}Sifre.`;
    // Şifre kuralı anlık: kurallar sağlanmadan "Şifreyi Kaydet" pasif, güç rengiyle gösterilir.
    ok(await page.locator('#save-password').isDisabled(), 'Şifre kuralları sağlanmadan Kaydet pasif');
    await page.fill('#YeniSifre', headFirst);
    await page.fill('#OnaylamaSifresi', headFirst);
    await snap('sifre-belirle');
    await Promise.all([page.waitForURL(/Hesap\/Giris/), page.click('#save-password')]);
    ok((await page.textContent('body')).includes('Şifreniz kaydedildi'), 'Şifre veritabanına kaydedildi, giriş ekranında bilgi');
    await go('/Hesap/SifreBelirle');
    ok(page.url().includes('KodIste'), 'Belirteç tek kullanımlık: şifre ekranı yeniden açılmaz');
    await login(headEmail, headFirst);
    ok(!page.url().includes('/Hesap/Giris'), 'Kendi belirlediği şifreyle giriş yapıldı', page.url());
    await go('/Hesap/SifreDegistir');
    const headPassword = `WebBb${suf}Sifre.`;
    // Şifre değiştirme ekranında da kurallar anlık: mevcut şifre silinmez.
    await page.fill('#GuncelSifre', headFirst);
    ok(await page.locator('main form button[type=submit]').first().isDisabled(), 'Yeni şifre girilmeden Kaydet pasif');
    await page.fill('#YeniSifre', 'abcdefgh');
    ok((await page.textContent('[data-strength-label]')).trim() === 'Zayıf', 'Zayıf şifre anlık gösterilir');
    await page.fill('#YeniSifre', 'Abcdefgh1234');
    ok((await page.textContent('[data-strength-label]')).trim() === 'Orta', 'Özel karakter yok: Orta');
    await page.fill('#OnaylamaSifresi', 'Abcdefgh1234');
    ok(await page.locator('main form button[type=submit]').first().isDisabled(), 'Özel karakter olmadan Kaydet pasif');
    ok(await page.locator('[data-rule=special].text-body-secondary').count() === 1 && await page.locator('[data-rule=upper].text-success').count() === 1, 'Kural listesi anlık işaretlenir');
    await page.fill('#YeniSifre', headPassword);
    ok(['Güçlü', 'Çok güçlü'].includes((await page.textContent('[data-strength-label]')).trim()), 'Kurallara uyan şifre: Güçlü/Çok güçlü');
    ok(await page.locator('main form button[type=submit]').first().isDisabled(), 'Tekrar eşleşmeden Kaydet pasif');
    await changePassword(headFirst, headPassword);
    ok((await flash()).includes('Şifreniz değiştirildi'), 'Şifre değiştirildi');
    ok(await page.locator('[data-flash]').first().isVisible(), 'Uyarı mesajı görünür');
    await page.waitForTimeout(5600);
    ok(!(await page.locator('[data-flash]').first().isVisible()), 'Uyarı mesajı 5 sn sonra kendiliğinden kapanır');

    await go('/Kullanicilar/Olustur');
    const roleText = await main();
    ok(roleText.includes('Öğretim Elemanı') && !roleText.includes('Bölüm Başkanlığı'), 'Bölüm başkanı yalnızca öğretim elemanı hesabı açar');
    const teacherEmail = `webhoca.${suf}@test.local`;
    const teacherName = `Web Test Hoca ${suf}`; // benzersiz: atama menüsünde önceki çalıştırmalarla karışmasın
    await go('/Kullanicilar/Olustur');
    ok((await page.locator('#no-password-note').count()) === 1, 'Hesap formunda "şifresiz açılır, kodla belirlenir" notu');
    ok((await createUser(teacherEmail, teacherName, null, ['OgretimElemani'])).includes('hesabı açıldı'), 'Öğretim elemanı hesabı şifresiz açıldı');

    // Bologna'dan dersleri getir: önce karşılaştırma, onayla uygulama
    await go('/Bologna');
    await page.setInputFiles('#file', path.join(DATA, 'bologna-dersler.xlsx'));
    await submit(page.locator('form[action$="/Bologna/Onizleme"]'));
    const diff = await main();
    ok(diff.includes('BM203'), 'Bologna dosyası mevcut derslerle karşılaştırıldı');
    if (await page.locator('form[action$="/Bologna/Uygula"] button:not([disabled])').count() === 1) {
      await submit(page.locator('form[action$="/Bologna/Uygula"]'));
      ok((await flash()).includes('Bologna aktarımı uygulandı'), 'Onaylanan Bologna değişiklikleri uygulandı', await flash());
    } else ok(diff.includes('başka bölümde'), 'Aynı kodlu dersler başka bölümde olduğu için atlandı');
    await snap('bologna');

    await go('/Dersler/Olustur');
    ok((await page.locator('#BolumId option').count()) === 1, 'Ders formunda yalnızca kendi bölümü');
    await page.fill('#Kod', `W${suf}`);
    await page.fill('#Ad', 'Web Ayrık Matematik');
    await submit(page.locator('main form'));
    ok(page.url().includes('/Dersler/Ayrinti'), 'Ders tanımlandı');
    const courseUrl = new URL(page.url()).pathname;
    ok((await page.locator('#content-hidden').count()) === 1 && (await page.locator('#type-cards').count()) === 0,
        'Bölüm başkanı, rapor gönderilmedikçe dersin içeriğini görmez (yalnız tanım ve atama)');
    ok((await page.locator('#report-status-badge').innerText()).includes('Taslak') && (await page.locator('#report-submit').count()) === 0,
        'Bölüm başkanı taslak durumunu görür, gönderemez');
    // Atama listesi: önce bu fakülte, sonra diğer fakültelerin öğretim elemanları; arama kutusu listeyi süzer.
    ok((await page.locator('#assign-instructor optgroup[label="Bu fakülte"]').count()) === 1
        && (await page.locator('#assign-instructor optgroup[label="Diğer fakülteler"] option').count()) > 0,
      'Atama listesinde diğer fakültelerin öğretim elemanları ayrı grupta');
    await page.fill('[data-filter-select="#assign-instructor"]', teacherName);
    const shown = await page.locator('#assign-instructor option:not([hidden]):not([value=""])').count();
    ok(shown === 1 && (await page.inputValue('#assign-instructor')) !== '', 'Arama kutusu listeyi süzer, tek eşleşme seçilir', String(shown));
    await page.fill('[data-filter-select="#assign-instructor"]', '');
    await pick('select[name=kullaniciId]', teacherName);
    await submit(page.locator('form[action*="OgretimElemaniEkle"]'));
    ok((await main()).includes(teacherName), 'Öğretim elemanı derse atandı');
    await snap('ders-bolum-baskani');
    await logout();

    console.log('\n== Öğretim elemanı: öğrenme çıktıları');
    const teacherPassword = `WebHoca${suf}Sifre.`;
    await firstLogin(teacherEmail, teacherPassword);
    const teacherCodeAt = Date.now(); // aynı adrese dakikada en fazla bir kod gider
    ok(!page.url().includes('/Hesap/Giris'), 'Öğretim elemanı ilk girişini kodla yaptı', page.url());
    ok(!(await page.locator('nav').first().innerText()).includes('Yönetim'), 'Öğretim elemanı yönetim menüsünü görmez');

    await go(courseUrl);
    ok((await page.locator('text=Dersi düzenle').count()) === 0, 'Öğretim elemanı dersin tanımını değiştiremez');
    ok((await page.locator('.list-group-item', { hasText: teacherName }).innerText()).includes('Sorumlu'), 'Sorumlu öğretim elemanı rozeti');

    console.log('\n== Sorumlu öğretim elemanı: yardımcı atama ve kaldırma');
    await pick('form[action*="YardimciEkle"] select[name=kullaniciId]', 'Web Bölüm Başkanı');
    await submit(page.locator('form[action*="YardimciEkle"]'));
    ok((await flash()).includes('Yardımcı öğretim elemanı atandı'), 'Yardımcı atandı', await flash());
    ok((await page.locator('.list-group-item', { hasText: 'Web Bölüm Başkanı' }).innerText()).includes('Yardımcı'), 'Yardımcı rozeti');
    await snap('yardimci');
    await submit(page.locator('.list-group-item', { hasText: 'Web Bölüm Başkanı' }).locator('form[action*="YardimciKaldir"]'));
    ok((await flash()).includes('yetkisi kaldırıldı'), 'Yardımcının yetkisi kaldırıldı', await flash());
    await page.click('button[data-bs-target="#oc-file"]');
    await page.setInputFiles('#oc-file input[type=file]', path.join(DATA, 'ogrenme-ciktilari.txt'));
    await submit(page.locator('#oc-file form'));
    ok((await flash()).includes('4 yeni'), 'Öğrenme çıktıları dosyadan aktarıldı', await flash());
    await snap('ders-detay');
    ok((await page.locator('#report-status').getAttribute('data-status')) === 'Taslak', 'Yeni dersin raporu taslak (§11)');
    await submit(page.locator('#report-submit'));
    ok((await flash()).includes('Bölüm Başkanlığına gönderildi'), 'Hoca "Bölüm Başkanlığına Gönder" dedi', await flash());
    ok((await page.locator('#report-status-badge').innerText()).includes('Gönderildi') && (await page.locator('#report-withdraw').count()) === 1,
        'Durum "Gönderildi", geri çekme düğmesi görünür');

    console.log('\n== Vize sihirbazı');
    await page.click('[data-type-card=Vize]');
    await page.click('#menu-Vize [data-new-exam=Vize]');
    await page.waitForSelector('#new-exam.show');
    await Promise.all([page.waitForURL(/Sihirbaz/), page.click('#new-exam form:first-of-type .choice')]);
    ok(page.url().includes('adim=1'), 'Sihirbaz 1. adım (dosya yükleme)');
    await page.setInputFiles('form[action*=OptikYukle] input[type=file]', path.join(DATA, 'optik-ayrik-matematik-vize.txt'));
    await page.waitForLoadState('networkidle');
    ok((await flash()).includes('20 soru, 2 kitapçık'), 'Optik dosya okundu (20 soru, 2 kitapçık)', await flash());
    await page.setInputFiles('form[action*=SinifListesiYukle] input[type=file]', path.join(DATA, 'sinif-listesi-ayrik-matematik.xlsx'));
    // Yükleme form gönderimini kendisi başlatır; networkidle yeni sayfadan önce dönebildiği için mesaj beklenir.
    await page.waitForSelector('[data-flash]:has-text("öğrenci")', { timeout: 15000 }).catch(() => {});
    ok((await flash()).includes('38 öğrenci'), 'Sınıf listesi yüklendi (38 öğrenci)', await flash());
    await snap('sihirbaz-1-dosyalar');

    // 2: cevap anahtarı (ornek-veri/cevap-anahtari.txt). A önce optikten seçilir, sonra düzeltilir.
    await Promise.all([page.waitForURL(/adim=2/), page.click('text=İleri')]);
    const keys = { A: 'ACEEABEEEDEEDEDBAEAA', B: 'DCEEAEEEAEAEABEBADED' };
    for (const [booklet, key] of Object.entries(keys)) {
      const box = page.locator(`[data-booklet=${booklet}]`);
      if (booklet === 'A') await box.locator('[data-key-pick]').selectOption({ index: 1 });
      const cards = box.locator('.q-card');
      for (let i = 0; i < key.length; i++) {
        const card = cards.nth(i);
        if (await card.locator(`[data-opt=${key[i]}].on`).count() === 0) await card.locator(`[data-opt=${key[i]}]`).click();
      }
      await submit(box.locator('form').filter({ has: page.locator('button:has-text("Kitapçığı Kaydet")') }));
      ok((await flash()).includes(`${booklet} kitapçığının cevap anahtarı kaydedildi`), `${booklet} kitapçığının anahtarı kaydedildi`);
    }
    await snap('sihirbaz-2-anahtar');

    // 3: veri eşleştirme (numarası hatalı okunan kayıt için öneri onaylanır)
    await go(new URL(page.url()).pathname + '?adim=3');
    await Promise.all([page.waitForLoadState('networkidle'), page.click('.pending-box button:has-text("Onayla")')]);
    ok((await page.locator('text=Tüm Kayıtlar İşlendi').count()) === 1, 'Tüm optik kayıtlar eşleşti', await flash());
    await snap('sihirbaz-3-eslestirme');
    // Optikte okunmayan öğrenci: cevaplar ekrandan girilir, puanlanır; sonra silinir (sonraki adımın sayıları değişmesin).
    const manualForm = page.locator('#manual-answers-form');
    await manualForm.locator('#manual-studentNo').fill(`EL${suf}`.slice(0, 20));
    await manualForm.locator('#manual-fullName').fill('Elle Girilen Öğrenci');
    if (await manualForm.locator('#manual-booklet').count()) await manualForm.locator('#manual-booklet').selectOption('A');
    await manualForm.locator('#manual-answers-input').fill('ab-');
    await submit(manualForm);
    ok((await flash()).includes('cevaplar girildi ve puanlandı'), 'Optikte okunmayan öğrencinin cevapları ekrandan girildi', await flash());
    ok((await page.locator('#manual-answers-list tbody tr').count()) === 1, 'Elle girilen kayıt listede');
    await snap('sihirbaz-3-elle-cevap');
    await submit(page.locator('#manual-answers-list form'));
    ok((await flash()).includes('ekrandan girilen cevaplar silindi') && (await page.locator('#manual-answers-list').count()) === 0, 'Elle girilen kayıt silindi', await flash());

    // 4: not düzenleme (iki öğrenciye bonus)
    await Promise.all([page.waitForURL(/adim=4/), page.click('text=İleri')]);
    const present = page.locator('[data-grade-row]:not(.is-absent) input[name=ogrenciIdler]');
    await present.nth(0).check();
    await present.nth(1).check();
    await page.click('text=Bonus Ekle');
    await page.fill('#bonus-amount', '5');
    await page.fill('#bonus-reason', 'Hatalı soru telafisi');
    await submit(page.locator('#bonus-modal form'));
    ok((await flash()).includes('2 öğrenciye 5 puan'), 'Bonus puan eklendi (gerekçeli)', await flash());
    ok((await page.locator('.is-absent').count()) === 2, 'Sınava girmeyen iki öğrenci devamsız');
    await snap('sihirbaz-4-notlar');

    // 5: B kitapçığının soru sırası ve soru–öğrenme çıktısı matrisi
    await Promise.all([page.waitForURL(/adim=5/), page.click('text=İleri')]);
    const order = [13, 2, 8, 3, 17, 18, 9, 12, 20, 14, 5, 7, 19, 6, 11, 16, 1, 15, 4, 10];
    const orderSelects = page.locator('form[action*=SiraKaydet] select[name=sira]');
    for (let i = 0; i < order.length; i++) await orderSelects.nth(i).selectOption(String(order[i]));
    await submit(page.locator('form[action*=SiraKaydet]'));
    ok((await flash()).includes('soru eşleştirmesi kaydedildi'), 'B kitapçığı soru sırası kaydedildi', await flash());
    ok((await page.locator('form[action*=SiraKaydet] input[name=secenek]').count()) === 20, 'Kitapçık şık sırası alanları (§9)');
    const matrixRows = page.locator('table.matrix tbody tr');
    for (let q = 1; q <= 20; q++) await matrixRows.nth(Math.floor((q - 1) / 5)).locator('input[type=checkbox]').nth(q - 1).check();
    await snap('sihirbaz-5-ciktilar');
    await Promise.all([page.waitForURL(/Sinavlar\/Rapor/), page.click('button:has-text("Kaydet ve Analizi Gör")')]);

    console.log('\n== Rapor ve dönem analizi');
    const report = await main();
    ok(report.includes('ÖÇ3') && report.includes('Yetersiz'), 'Analiz raporu açıldı (ÖÇ3 yetersiz)');
    ok(report.includes('Genel çıktı başarısı') && report.includes('her soru bir kez sayılır'), 'Raporda çıktı toplamı (çift sayım yok, 4.2)');
    ok(report.includes('Güvenirlik (KR-20)') && report.includes('Hesap: S'), 'Raporda KR-20 ve çıktı hesabının gösterimi (5.1, 5.2)');
    ok(/^0,\d+ (Çok zor|Zor|Orta|Kolay|Çok kolay)$/.test((await page.textContent('[data-difficulty="1"]')).trim())
      && /(Çok iyi|İyi|Düzeltilmeli|Zayıf|Negatif)$/.test((await page.textContent('[data-discrimination="1"]')).trim()),
      'Soru analizinde madde güçlük ve ayırt edicilik düzeyi (5.1)', await page.textContent('[data-difficulty="1"]'));
    ok(/^\d+$/.test((await page.locator('[data-outcome-students]').first().textContent()).trim()), 'Çıktı analizinde ilişkili öğrenci sayısı (5.2)');
    await page.fill('#own-evaluation input[name=metin]', 'Sayma konusu için ek uygulama yapılacak');
    await page.fill('#own-evaluation input[name=ciktiNumarasi]', '3');
    await submit(page.locator('#own-evaluation'));
    ok((await main()).includes('Öğretim elemanı değerlendirmesi') && (await main()).includes('Sayma konusu için ek uygulama'), 'Kendi değerlendirmesi kaydedildi (6.1)');
    // 6.1 Yapay zekâ önerileri: oran türü (yanlış şık) dayanakta yazılır; gerekçesi eksik öneri kabul edilemez.
    await submit(page.locator('form[action*="/Analiz/"]'));
    const wrongOpt = page.locator('[data-improvement]').filter({ has: page.locator('[data-rate-kind="wrongOption"]') });
    ok((await wrongOpt.count()) === 1 && (await wrongOpt.textContent()).includes('şıkkını seçen öğrenci') && (await wrongOpt.textContent()).includes('Sayılarla tutarlı'),
      'Yanlış şık oranına dayanan öneri dayanağıyla gösterildi (6.1)', (await wrongOpt.count()) ? await wrongOpt.textContent() : '');
    const general = page.locator('[data-improvement]').filter({ hasText: 'Genel tekrar yapılmalı' });
    ok((await general.textContent()).includes('Gerekçe eksik') && await general.locator('button[value=Accept]').isDisabled(),
      'Gerekçesi eksik öneri işaretli ve Kabul kapalı (6.1)', await general.textContent());
    // §10 Genel değerlendirme: yapay zekâ yorumu aktarılır, düzenlenir, kaydedilir.
    await page.click('#general-evaluation-from-ai');
    const aktarilan = await page.inputValue('#genel-degerlendirme');
    ok(aktarilan.length > 20 && aktarilan.includes('- '), 'Yapay zeka yorumu genel değerlendirmeye aktarıldı (§10)', aktarilan.slice(0, 80));
    await page.fill('#genel-degerlendirme', aktarilan + '\nÖğretim elemanı notu: sayma konusu tekrar edilecek.');
    await submit(page.locator('#general-evaluation form'));
    ok((await flash()).includes('Genel değerlendirme kaydedildi') && (await page.inputValue('#genel-degerlendirme')).includes('Öğretim elemanı notu'),
      'Düzenlenen genel değerlendirme kaydedildi (§10)', await flash());
    await downloads('improvements', 'İyileştirme raporu');
    await page.waitForTimeout(500);
    await snap('rapor');
    const reportPath = new URL(page.url()).pathname;
    await go(reportPath.replace('/Rapor/', '/Ogrenciler/') + '?anonim=true');
    const students = await main();
    ok(students.includes('Ö-001') && students.includes('Yüksek başarı örneği') && !students.includes('MERVE'), 'Öğrenci analizi: kimlik gizli, örnek kâğıtlar (5.2, 5.3)');
    await downloads('students', 'Öğrenci performansı raporu');
    const excel = await page.request.get(BASE + reportPath.replace('/Rapor/', '/RaporExcel/'));
    ok(excel.ok() && (await excel.body()).length > 5000, 'Excel analiz formu indirildi');
    // İçerik (kimliksiz/kimlikli) API betiğinde (test-ai.sh) doğrulanır; burada bağlantı ve indirme.
    const named = await page.request.get(BASE + reportPath.replace('/Rapor/', '/RaporExcel/') + '?kimlikli=true');
    ok(named.ok() && (await named.body()).length > 5000, 'Kimlikli Excel isteğe bağlı indirilebilir (5.3)');
    await go(reportPath.replace('/Rapor/', '/Sonuclar/'));
    await Promise.all([page.waitForNavigation(), page.locator('a[href*="/Sonuc/"]').first().click()]);
    ok((await page.locator('#student-outcomes [data-student-outcome]').count()) > 0 && /(Yeterli|Gelişmeli|Yetersiz)/.test(await page.textContent('#student-outcomes')),
      'Öğrenci sonucunda çıktı başarısı ve düzeyi (5.3)');
    const pdf = await page.request.get(BASE + reportPath.replace('/Rapor/', '/RaporPdf/'));
    ok(pdf.ok() && (await pdf.body()).subarray(0, 4).toString() === '%PDF', 'PDF rapor indirildi');

    await go(courseUrl);
    await Promise.all([page.waitForNavigation(), page.locator('#mudek-samples a').first().click()]);
    ok((await page.locator('[data-mudek-exam]').count()) > 0 && (await page.locator('[data-paper=EnIyi]').count()) > 0
      && (await page.locator('[data-paper=EnKotu]').count()) > 0, 'MÜDEK: en iyi / ortalama / en kötü kâğıt');
    ok((await page.locator('[data-paper-summary]').first().innerText()).includes('doğru'), 'MÜDEK kâğıdında doğru/yanlış özeti (§6)');
    await page.fill('#yuksek', '2'); await page.fill('#orta', '0'); await page.fill('#dusuk', '1');
    await submit(page.locator('#mudek-counts'));
    const firstExam = page.locator('[data-mudek-exam]').first();
    ok(page.url().includes('yuksek=2') && (await firstExam.locator('[data-paper=Ortalama]').count()) === 0
      && (await firstExam.locator('[data-paper=EnIyi]').count()) === Math.min(2, await firstExam.locator('[data-paper]').count()),
      'Öğretim elemanı grup başına öğrenci sayısını seçer (§6)', page.url());
    ok((await page.locator('[data-downloads="mudek"] a[data-format]').first().getAttribute('href')).includes('yuksek=2'), 'İndirme seçilen sayılarla yapılır');
    await downloads('mudek', 'MÜDEK örnek kâğıtları');
    await go('/DenetimKayitlari');
    const ownLog = await main();
    ok(ownLog.includes(teacherEmail) && !ownLog.includes(deanEmail), 'Öğretim elemanı yalnız kendi (ve yardımcılarının) işlem kayıtlarını görür (§8)');
    await go(courseUrl.replace('/Ayrinti/', '/Donem/'));
    ok(/Vize %\d+/.test(await main()), 'Dönem analizi açıldı (ağırlık dönemin not kurallarından)');
    await downloads('outcomes', 'Ders öğrenme çıktısı raporu');
    const termPdf = await page.request.get(BASE + await page.getAttribute('#term-pdf', 'href'));
    ok(termPdf.ok() && (await termPdf.body()).subarray(0, 4).toString() === '%PDF', 'Dönem raporu PDF indirildi (6.2)');
    // Kimlikli indirmeler ayrı satırda, düğme görünümünde; üçü de iner.
    ok((await page.locator('#identified-downloads a.btn').count()) === 3, 'Kimlikli PDF/Word/Excel düğme olarak ayrı satırda');
    for (const [id, magic] of [['#term-pdf-identified', '%PDF'], ['#term-word-identified', 'PK'], ['#term-excel-identified', 'PK']]) {
        const r = await page.request.get(BASE + await page.getAttribute(id, 'href'));
        ok(r.ok() && (await r.body()).subarray(0, magic.length).toString() === magic, `Kimlikli indirme çalışır (${id.slice(6, -11)})`);
    }
    ok((await page.locator('#course-failures').count()) === 0, 'Devamsızlık / imza eksikliği işaretleme yok (kaldırıldı)');
    await go(courseUrl.replace('/Ayrinti/', '/Karsilastir/'));
    ok((await main()).includes('Önceki Dönemlerle Karşılaştırma'), 'Önceki dönemlerle karşılaştırma sayfası (5.4)');
    ok(/Vize|Final/.test(await page.locator('[data-term-plan]').first().textContent()), 'Karşılaştırmada dönemin değerlendirme planı (5.4)');
    ok((await main()).includes('MÜDEK önlemleri'), 'Karşılaştırmada MÜDEK önlemleri (7.3)');
    const termOptions = await page.locator('#term-select select#termId option').allTextContents();
    ok(termOptions[0] === 'Bütün dönemler' && termOptions.slice(1).every(t => /^\d{4}-\d{4} (Güz|Bahar|Yaz)/.test(t)), 'Önceki dönemler: dönem seçici (veritabanındaki dönemler)');
    if (termOptions.length > 1) {
        await Promise.all([page.waitForNavigation(), page.selectOption('#term-select select#termId', { index: 1 })]);
        ok(/donemId=/.test(page.url()) && (await page.locator('#term-compare tbody tr').count()) <= 2, 'Dönem seçilince yalnız o dönem ve bu dönem gelir');
    }
    await go(courseUrl.replace('/Ayrinti/', '/Banka/'));
    ok((await main()).includes('Soru Bankası'), 'Soru bankası sayfası (7.4)');
    const word = await page.request.get(BASE + courseUrl.replace('/Ayrinti/', '/DonemWord/'));
    ok(word.ok() && (await word.body()).subarray(0, 2).toString() === 'PK', 'Dönem raporu Word indirildi (7.1)');
    await go(courseUrl);
    ok((await page.locator('#course-history tbody tr').count()) >= 1 && (await page.locator('#course-history').textContent()).includes('Bu dönem'), 'Ders sayfasında geçmiş dönemler özet tablosu');
    // Onay akışı: öğretim elemanı ders açma talebi gönderir (Bölüm Başkanlığı aşağıda onaylar/reddeder).
    await go('/Onaylar');
    for (const [code, name] of [[`TA${suf}`, 'Talep Edilen Ders'], [`TR${suf}`, 'Reddedilecek Ders']]) {
        await go('/Onaylar/DersTalebi');
        await page.fill('#Kod', code.slice(0, 30));
        await page.fill('#Ad', name);
        await page.fill('#requestNote', 'Web testi talebi');
        await submit(page.locator('#course-form'));
        ok((await flash()).includes('onayına gönderildi'), `Ders açma talebi gönderildi (${name})`, await flash());
    }
    ok((await page.locator('#approval-list [data-status=Bekleyen]').count()) >= 2, 'Taleplerim listesinde onay bekleyen talepler');
    await snap('onay-taleplerim');
    // 3.1–3.2 Değerlendirme planı ders sayfasında: vize ×2 %30, proje %20, final %50
    await go(courseUrl);
    await page.fill('#n-Vize', '2');
    await page.fill('#w-Vize', '30');
    await page.fill('#w-Proje', '20');
    await page.fill('#w-Final', '50');
    ok((await page.textContent('#plan-total')) === '100', 'Plan toplamı canlı hesaplanıyor');
    await Promise.all([page.waitForNavigation(), page.click('#plan-form button[type=submit]')]);
    ok((await flash()).includes('Vize (2) %30') && (await flash()).includes('Proje %20'), 'Değerlendirme planı kaydedildi (adet ve ağırlık)', await flash());
    ok((await page.textContent('[data-plan-part=Vize]')).includes('%30') && (await page.textContent('[data-plan-part=Proje]')).includes('%20'),
      'Bileşen kutucukları plana göre (vize %30, proje %20)');
    await go(courseUrl.replace('/Ayrinti/', '/Donem/'));
    const planned = await main();
    ok(planned.includes('Vize (2) %30') && planned.includes('Final %50') && planned.includes('Vize (ort. 2)'), 'Dönem raporu plana göre');
    ok(planned.includes('proje bileşeni için sınav yok') && planned.includes('Planda 2 vize var, 1 sınav girildi'), 'Eksik bileşen ve adet uyarıları');
    const termExcel = await page.request.get(BASE + courseUrl.replace('/Ayrinti/', '/DonemExcel/'));
    ok(termExcel.ok(), 'Dönem analizi Excel indirildi');
    // §7 Gruplu plan: yarıyıl içi %40 (vize %70, proje %20, kısa sınav %10), final %60.
    await go(courseUrl);
    await page.check('#plan-grouped');
    await page.fill('#plan-group-weight', '40');
    await page.fill('#w-Vize', '70');
    await page.fill('#w-Proje', '20');
    await page.fill('#w-KisaSinav', '10');
    ok((await page.inputValue('#w-Final')) === '60' && (await page.textContent('#plan-total')) === '100'
      && (await page.textContent('#plan-effective')).includes('%28'), 'Gruplu planda final kalan pay ve etkin ağırlık canlı (§7)', await page.textContent('#plan-effective'));
    await Promise.all([page.waitForNavigation(), page.click('#plan-form button[type=submit]')]);
    ok((await flash()).includes('Yarıyıl içi %40') && (await flash()).includes('Vize (2) %70') && (await flash()).includes('Final %60'),
      'Gruplu değerlendirme planı kaydedildi (§7)', await flash());
    ok((await page.textContent('[data-plan-part=Vize]')).includes('%28'), 'Vize kutucuğu etkin ağırlığı gösterir (%28)', await page.textContent('[data-plan-part=Vize]'));
    await page.uncheck('#plan-grouped');
    await page.fill('#w-Vize', '30');
    await page.fill('#w-Proje', '20');
    await page.fill('#w-KisaSinav', '0');
    await page.fill('#w-Final', '50');
    await Promise.all([page.waitForNavigation(), page.click('#plan-form button[type=submit]')]);
    ok((await flash()).includes('Vize (2) %30') && !(await flash()).includes('Yarıyıl içi'), 'Gruptan düz plana dönüldü', await flash());

    console.log('\n== Karma sınav, puan tablosu ve sürümler (3.3–3.5)');
    const wizardExamUrl = reportPath.replace('/Rapor/', '/Gecmis/');
    await go(wizardExamUrl);
    const hist = await main();
    await go(wizardExamUrl.replace('/Gecmis/', '/CevapAnahtari/'));
    ok((await main()).includes('Soru dosyasından anahtar'), 'Cevap anahtarı sayfasında yapay zekâ ile ayrıştırma (4.1)');
    if (await page.locator('form[action*="/AnahtarAyristir/"] button:not([disabled])').count() > 0) {
      const keyUrl = new URL(page.url()).pathname;
      await go(keyUrl.replace('/CevapAnahtari/', '/Eslestirme/'));
      if (await page.locator('form[action*="/Kagit/"] textarea[name=metin]').count() > 0) {
        await page.fill('form[action*="/Kagit/"] textarea[name=metin]', fs.readFileSync(path.join(DATA, 'sinav-kagidi-vize.txt'), 'utf8'));
        await submit(page.locator('form[action*="/Kagit/"]'));
      }
      // 4.2 Yapay zekâ önerisi: birincil/ikincil rozetleri, tek öneriyi sil / kabul et
      await submit(page.locator('form[action*="/Oner/"]'));
      ok((await page.locator('[data-role=primary]').count()) > 0 && (await main()).includes('birincil'), 'Eşleştirmede birincil rozeti ve gerekçe (4.2)');
      const rejectBtn = page.locator('[data-reject]').first();
      if (await rejectBtn.count() > 0) {
        const tag = await rejectBtn.getAttribute('data-reject');
        await Promise.all([page.waitForNavigation(), rejectBtn.click()]);
        ok((await flash()).includes('önerisi silindi') && (await page.locator(`[data-suggestion="${tag}"]`).count()) === 0, 'Tek öneri silindi (4.2)', await flash());
        const acceptBtn = page.locator('[data-accept]').first();
        if (await acceptBtn.count() > 0) {
          const acc = await acceptBtn.getAttribute('data-accept');
          await Promise.all([page.waitForNavigation(), acceptBtn.click()]);
          ok((await flash()).includes('kabul edildi') && (await page.locator(`[data-suggestion="${acc}"]`).getAttribute('data-status')) === 'Onayli', 'Tek öneri kabul edildi (4.2)', await flash());
        }
      } else ok(false, 'Onay bekleyen öneri yok (Sil düğmesi bekleniyordu)');
      await go(keyUrl);
      await submit(page.locator('form[action*="/AnahtarAyristir/"]'));
      const draft = await main();
      ok(draft.includes('Model:') && (await page.locator('[data-media=Denklem]').count()) > 0 && draft.includes('Onay bekliyor'),
        'Ayrıştırma ekranı: model, korunan denklem ve onay bekleyen taslak (4.1)', (await flash()) + ' | ' + draft.slice(draft.indexOf('Soru dosyasından'), draft.indexOf('Soru dosyasından') + 300));
      // 4.3 Taranmış (metni olmayan) PDF yapay zekâya ancak açık onayla gider.
      const scanned = path.join(require('os').tmpdir(), `tarama-${suf}.pdf`);
      const objs = ['<< /Type /Catalog /Pages 2 0 R >>', '<< /Type /Pages /Kids [3 0 R] /Count 1 >>', '<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] >>'];
      let pdf = '%PDF-1.4\n'; const offs = [];
      objs.forEach((o, i) => { offs.push(pdf.length); pdf += `${i + 1} 0 obj\n${o}\nendobj\n`; });
      const xref = pdf.length;
      pdf += `xref\n0 ${objs.length + 1}\n0000000000 65535 f \n` + offs.map(o => `${String(o).padStart(10, '0')} 00000 n \n`).join('')
        + `trailer\n<< /Size ${objs.length + 1} /Root 1 0 R >>\nstartxref\n${xref}\n%%EOF\n`;
      fs.writeFileSync(scanned, pdf, 'latin1');
      await go(keyUrl.replace('/CevapAnahtari/', '/Eslestirme/'));
      await page.setInputFiles('form[action*="/Kagit/"] input[type=file]', scanned);
      await submit(page.locator('form[action*="/Kagit/"]'));
      await submit(page.locator('form[action*="/Oner/"]'));
      ok((await flash()).includes('taranmış görünüyor') && (await page.locator('#scan-confirm').count()) === 1, 'Taranmış PDF: onay istendi, istek gönderilmedi (4.3)', await flash());
      await page.check('#confirmScanned');
      await submit(page.locator('form[action*="/Oner/"]'));
      ok((await flash()).includes('eşleştirme önerdi'), 'Onayla gönderildi (4.3)', await flash());
    }
    ok(hist.includes('Cevap anahtarı sürümleri') && /A\s+v1/.test(hist) && /B\s+v1/.test(hist), 'Sürümler sekmesi: A ve B anahtarlarının sürümleri');
    ok(/Puanlamada kullanılan: A v\d+, B v\d+ · optik şablon v\d+/.test(hist), 'Puanlamada kullanılan anahtar ve şablon sürümü görünür (3.5)', hist.match(/Puanlamada kullanılan[^·]*·?[^C]*/)?.[0]);
    await go(courseUrl);
    // Kısa sınav planda yok: kutucuğu gösterilmez, "plan dışı" bağlantısından açılır.
    ok((await page.locator('[data-type-card=KisaSinav]').count()) === 0, 'Planda olmayan türün kutucuğu yok');
    await page.click('button.btn-link[data-new-exam=KisaSinav]');
    await page.waitForSelector('#new-exam.show');
    await Promise.all([page.waitForURL(/\/Sinavlar\/Ayrinti\//), page.click('#new-exam form:nth-of-type(3) .choice')]);
    const mixed = await main();
    ok(mixed.includes('Karma') && mixed.includes('Puan tablosu') && mixed.includes('Cevap anahtarı'), 'Karma sınav oluşturuldu (optik + puan tablosu sekmeleri)');
    await go(new URL(page.url()).pathname.replace('/Ayrinti/', '/Puanlar/'));
    ok((await main()).includes('karma: 1–15 optikten, 16–20 bu tablodan'), 'Puan tablosu açık uçlu kısmı gösteriyor (16–20)');
    ok((await page.locator('#score-upload').count()) === 1 && (await main()).includes('S16, S17'), 'Puan tablosunda Excel yükleme (açık uçlu kısmın S sütunları)');

    console.log('\n== Tema ve yetki');
    await page.click('[data-toggle-theme]');
    ok((await page.getAttribute('html', 'data-bs-theme')) === 'dark', 'Koyu temaya geçildi');
    await snap('donem-koyu');
    await page.click('[data-toggle-theme]');
    // Aşağıdaki bilinçli 403/404 denemeleri konsola "Failed to load resource" yazar; kontrol onlardan önce yapılır.
    ok(consoleErrors.length === 0, 'Tarayıcı konsolunda hata yok', consoleErrors.slice(0, 5).join(' | '));
    await go('/Kullanicilar');
    ok((await main()).includes('Yetkiniz yok'), 'Öğretim elemanı hesap yönetimine giremez');
    await go('/Sinavlar/Ayrinti/00000000-0000-0000-0000-000000000001');
    ok((await main()).includes('bulunamadı'), 'Olmayan sınav: bulunamadı sayfası');

    console.log('\n== Şifremi unuttum: e-postaya kod');
    await logout();
    const waitMs = teacherCodeAt + 61000 - Date.now();
    if (waitMs > 0) { console.log(`  (aynı adrese yeni kod için ${Math.ceil(waitMs / 1000)} sn bekleniyor)`); await page.waitForTimeout(waitMs); }
    await page.click('#first-login');
    await page.waitForURL(/KodIste/);
    const resetMail = await requestAndVerify(teacherEmail);
    ok(resetMail.code.length === 6 && resetMail.text.includes('şifre sıfırlama'), 'Şifreli hesaba sıfırlama kodu geldi');
    ok(page.url().includes('SifreBelirle') && (await page.textContent('body')).includes('önceki şifreniz'), 'Kod doğrulandı, yeni şifre ekranı');
    const codePassword = `Kodla${suf}Sifre!`;
    await page.fill('#YeniSifre', codePassword);
    await page.fill('#OnaylamaSifresi', codePassword);
    await Promise.all([page.waitForURL(/Hesap\/Giris/), page.click('#save-password')]);
    ok((await page.textContent('body')).includes('Şifreniz kaydedildi'), 'Kodla yeni şifre belirlendi');
    await login(teacherEmail, teacherPassword);
    ok(page.url().includes('/Hesap/Giris'), 'Eski şifre artık geçmez');
    await login(teacherEmail, codePassword);
    ok(!page.url().includes('/Hesap/Giris'), 'Yeni şifreyle giriş yapıldı');
    await logout();

    await login(headEmail, headPassword);
    // Rol seçimi: iki rolü olan kullanıcı girişte panelini seçer; menü panele göre değişir.
    ok(page.url().includes('/Anasayfa/PanelSec') && (await page.locator('#panel-select [data-panel]').count()) === 2, 'Çok rollü kullanıcı girişte panel seçer', page.url());
    await submit(page.locator('#panel-select form', { has: page.locator('[data-panel=OgretimElemani]') }));
    let navText = await page.locator('nav').first().innerText();
    ok(navText.includes('Derslerim') && !navText.includes('Yönetim') && (await page.locator('#switch-panel').textContent()).includes('Öğretim Elemanı Paneli'), 'Öğretim elemanı panelinde yalnız ders menüsü', navText);
    await go('/Anasayfa/PanelSec');
    await submit(page.locator('#panel-select form', { has: page.locator('[data-panel=BolumBaskanligi]') }));
    navText = await page.locator('nav').first().innerText();
    ok(navText.includes('Bölüm Dersleri') && navText.includes('Yönetim') && (await page.locator('#switch-panel').textContent()).includes('Bölüm Başkanlığı Paneli'), 'Bölüm başkanlığı panelinde yönetim menüsü', navText);
    await go(courseUrl);
    ok((await page.locator('#type-cards').count()) === 1 && (await page.locator('#content-hidden').count()) === 0, 'Gönderilince bölüm başkanı dersin içeriğini görür');
    await page.fill('#revizyon-notu', 'Final analizini tamamlayın');
    await submit(page.locator('#revision-request'));
    ok((await flash()).includes('Revizyon istendi'), 'Bölüm başkanı revizyon istedi', await flash());
    await go(courseUrl);
    ok((await page.locator('#content-hidden').count()) === 1 && (await page.locator('#report-status').getAttribute('data-status')) === 'RevizyonIstendi'
        && (await page.locator('#revision-note').innerText()).includes('Final analizini'), 'Revizyondaki rapor bölüm başkanına kapanır, not görünür');
    ok((await page.locator('nav .badge').count()) >= 1, 'Bölüm başkanının menüsünde bekleyen talep görünür');
    ok((await page.locator('#nav-approvals .badge').count()) === 1, 'Menüde "Onaylar" bekleyen talep sayısıyla görünür');
    await go('/Onaylar');
    const approveCard = page.locator('[data-approval]', { hasText: 'Talep Edilen Ders' });
    const rejectCard = page.locator('[data-approval]', { hasText: 'Reddedilecek Ders' });
    ok((await approveCard.count()) === 1 && (await rejectCard.count()) === 1, 'Ders açma talepleri Bölüm Başkanlığının onay sayfasına düştü');
    await snap('onay-bekleyenler');
    await submit(approveCard.locator('form[action*="/Onaylar/Onayla/"]'));
    ok((await flash()).includes('Talep onaylandı'), 'Ders açma talebi onaylandı', await flash());
    await rejectCard.locator('input[name=gerekce]').fill('Bu dönem programda yer almıyor.');
    await submit(rejectCard.locator('[data-reject-form]'));
    ok((await flash()).includes('Talep reddedildi'), 'Talep gerekçeyle reddedildi', await flash());
    ok((await page.locator('[data-approval][data-status=Reddedilen] [data-rejection-reason]').first().textContent()).includes('programda yer almıyor'), 'Red gerekçesi görünür');
    await page.click('[data-approval][data-status=Onayli] a[href*="/Dersler/Ayrinti/"]');
    ok((await main()).includes('Talep Edilen Ders') && (await main()).includes(teacherName), 'Onaylanan ders açıldı, talep eden sorumlu öğretim elemanı');
    await go('/KurumRaporlari/Bolum');
    const deptReport = await main();
    ok(deptReport.includes('Bölüm Raporu') && deptReport.includes('Derslerin değerlendirme durumu'), 'Bölüm raporu ve tamamlanma takibi (7.2)');
    ok((await page.locator('#org-filter select#termId option').count()) >= 1, 'Bölüm raporunda dönem seçici (7.2)');
    await downloads('organization', 'Bölüm raporu');
    await go('/KurumRaporlari/GeriDonusum');
    ok((await main()).includes('Geri Dönüşüm'), 'Geri dönüşüm sayfası (7.5)');
    ok(!(await page.locator('nav').first().innerText()).includes('Şifre talepleri'), 'Menüde yönetici şifre talebi ekranı yok');
    await go('/Kullanicilar');
    await Promise.all([page.waitForNavigation(), page.locator('tr', { hasText: teacherEmail }).locator('a[href*="/Kullanicilar/Duzenle/"]').first().click()]);
    ok((await page.locator('#revoke-password').count()) === 1, 'Hesap düzenlemede "Şifreyi iptal et" var');
    await submit(page.locator('#revoke-password'));
    ok((await flash()).includes('iptal'), 'Yönetici şifreyi iptal etti', await flash());
    await logout();
    await login(teacherEmail, codePassword);
    ok(page.url().includes('/Hesap/Giris'), 'İptal edilen şifreyle giriş yapılamaz');

    console.log('\n== Yapay zekâ çağrılarının denetim kaydı (4.3)');
    await page.context().clearCookies();
    await login(deanEmail, deanPassword);
    await go('/DenetimKayitlari');
    ok(!(await main()).includes(' 0 kayıt'), 'Denetim kayıtları filtresiz listeleniyor');
    const auditCsv = await page.request.get(BASE + await page.getAttribute('#audit-download', 'href'));
    ok(auditCsv.ok() && (await auditCsv.text()).includes('Kayıt no;Zaman'), 'İşlem kayıtları CSV olarak indirilir (§8)');
    await go('/DenetimKayitlari?Islem=AiCall');
    const ailog = await main();
    ok(ailog.includes('Yapay zekâ çağrısı') && ailog.includes('Cevap anahtarı ayrıştırma') && ailog.includes('claude-opus-5-5')
      && ailog.includes('öğretim elemanı onayıyla'), 'Denetim kaydında yapay zekâ çağrıları: özellik, model, gönderim biçimi', ailog.slice(0, 400));
    await go('/KurumRaporlari/Fakulte');
    ok((await page.locator('#completion colgroup col').count()) >= 8 && (await page.locator('.card-header.section-header').count()) >= 1, 'Fakülte raporu tablosu: belirgin başlık, eşit sütunlar');
    await go('/Onaylar?sekme=inbox');
    ok((await page.locator('#tab-inbox').count()) === 1, 'Dekanlık onay sayfasında "Onayıma düşenler" sekmesi');

    console.log('\n== Hızlı tur');
    const tourContext = await browser.newContext({ viewport: { width: 1360, height: 900 } });
    const tp = await tourContext.newPage();
    tp.on('pageerror', e => consoleErrors.push(`${tp.url()}: ${e.message}`));
    await tp.goto(BASE + '/Hesap/Giris');
    await tp.fill('#Eposta', deanEmail);
    await tp.fill('#Sifre', deanPassword);
    await Promise.all([tp.waitForNavigation(), tp.click('main button[type=submit]')]);
    await tp.waitForLoadState('networkidle');
    const tourText = async () => (await tp.locator('#tour').innerText()).replace(/\s+/g, ' ');
    ok(await tp.locator('#tour').isVisible() && /Hızlı tur · 1\/\d+/.test(await tourText()) && (await tourText()).includes('Hoş geldiniz'),
      'İlk girişte hızlı tur kendiliğinden açılır', await tp.locator('#tour').count() ? await tourText() : '');
    ok((await tp.locator('.tour-mark').count()) >= 1, 'Turda ilgili öğe vurgulanır');
    await Promise.all([tp.waitForNavigation(), tp.click('#tour [data-tour-next]')]);
    await tp.waitForLoadState('networkidle');
    ok(tp.url().includes('/Donemler') && (await tourText()).includes('· 2/') && (await tourText()).includes('Dönemler'), 'İleri: tur sonraki sayfaya geçer ve devam eder', tp.url());
    await tp.click('#tour [data-tour-back]');
    await tp.waitForFunction(() => (document.querySelector('#tour [data-tour-count]')?.textContent || '').includes('· 1/'));
    ok(tp.url().includes('/KurumRaporlari/Fakulte') && (await tourText()).includes('· 1/'), 'Geri: önceki adıma döner', tp.url());
    await tp.click('#tour [data-tour-close]');
    ok((await tp.locator('#tour').count()) === 0, 'Kapat: tur kapanır');
    await tp.reload(); await tp.waitForLoadState('networkidle');
    ok((await tp.locator('#tour').count()) === 0, 'Kapatılan tur bir daha kendiliğinden açılmaz');
    await tp.click('#tour-start');
    await tp.waitForLoadState('networkidle');
    ok(await tp.locator('#tour').isVisible() && (await tourText()).includes('· 1/'), '"Hızlı Tur" düğmesi turu baştan açar');
    const total = Number((await tourText()).match(/1\/(\d+)/)[1]);
    for (let k = 1; k < total; k++) {
      await tp.click('#tour [data-tour-next]');
      await tp.waitForFunction(n => (document.querySelector('#tour [data-tour-count]')?.textContent || '').includes(`· ${n}/`), k + 1);
    }
    ok((await tourText()).includes('Tur her zaman açık') && (await tp.locator('#tour [data-tour-next]').innerText()).includes('Bitir'), 'Son adım: "Bitir"');
    await tp.click('#tour [data-tour-next]');
    ok((await tp.locator('#tour').count()) === 0, 'Bitir: tur kapanır');
    await tourContext.close();
  } catch (e) {
    fail++;
    console.log('  HATA  Beklenmeyen hata: ' + e.message.split('\n')[0]);
    if (shotDir) await page.screenshot({ path: path.join(shotDir, 'hata.png'), fullPage: true }).catch(() => {});
  }

  await browser.close();
  console.log(`\nSonuç: ${pass} başarılı, ${fail} başarısız`);
  process.exit(fail === 0 ? 0 : 1);
})();
