#!/usr/bin/env node
// Kullanıcı kılavuzlarının ekran görüntülerini alır (docs/kilavuzlar/img). Yerel geliştirme ortamında, demo verisiyle
// (Seed__DemoData=true) çalışır: Dekanlık hesabı + demo.bolumbaskani / demo.ogretim / demo.yardimci hesapları.
// Demo hesaplarının ilk girişi e-posta koduyla yapılır (kodlar src/Sds.Web/mail-outbox'a yazılır).
// Kullanım: node scripts/kilavuz-ekran.js <dekanlik-eposta> <dekanlik-sifre | kod>
// "kod": Dekanlık hesabı da şifresizdir; ilk girişi e-posta koduyla yapılır (temiz kurulum).

const { chromium } = require('playwright');
const fs = require('fs');
const path = require('path');

const BASE = process.env.WEB_URL || 'http://localhost:5180';
const [deanEmail, deanPassword] = process.argv.slice(2);
if (!deanEmail || !deanPassword) { console.error('Kullanım: node scripts/kilavuz-ekran.js <dekanlik-eposta> <dekanlik-sifre>'); process.exit(2); }
const OUT = path.join(__dirname, '..', 'docs', 'kilavuzlar', 'img');
fs.mkdirSync(OUT, { recursive: true });
const DEMO_PASSWORD = 'KilavuzDemo2026.';
const mailDir = path.join(__dirname, '..', 'src', 'Sds.Web', 'mail-outbox');
const mailFiles = email => (fs.existsSync(mailDir) ? fs.readdirSync(mailDir) : []).filter(f => f.endsWith('.eml'))
  .map(f => path.join(mailDir, f)).filter(f => fs.readFileSync(f, 'utf8').split(/\r?\n/).includes('To: ' + email));
const shots = [];

(async () => {
  const browser = await chromium.launch();

  async function user(label) {
    const context = await browser.newContext({ viewport: { width: 1360, height: 860 }, deviceScaleFactor: 1 });
    await context.addInitScript(() => { try { localStorage.setItem('sds-tour-auto', 'off'); } catch (e) { } });
    const page = await context.newPage();
    page.on('dialog', d => d.accept());
    const u = {
      page,
      go: async p => { await page.goto(BASE + p); await page.waitForLoadState('networkidle'); },
      snap: async (name, opts = {}) => {
        const file = path.join(OUT, `${label}-${name}.png`);
        if (opts.locator) await page.locator(opts.locator).first().screenshot({ path: file });
        else await page.screenshot({ path: file, fullPage: !!opts.full });
        shots.push(path.basename(file));
        console.log('  ' + path.basename(file));
      },
      submit: async form => { await Promise.all([page.waitForLoadState('networkidle'), page.locator(form).locator('button:not([type=button])').first().click()]); },
      login: async (email, password) => {
        await u.go('/Hesap/Giris');
        await page.fill('#Eposta', email);
        await page.fill('#Sifre', password);
        await Promise.all([page.waitForNavigation(), page.click('main button[type=submit]')]);
      },
      panel: async name => {
        if (!page.url().includes('PanelSec')) await u.go('/Anasayfa/PanelSec');
        await u.submit(`#panel-select form:has([data-panel=${name}])`);
      },
      /** E-posta koduyla ilk giriş; ekranlar isteğe bağlı kaydedilir. */
      firstLogin: async (email, snapScreens) => {
        await u.go('/Hesap/KodIste');
        await page.fill('#Eposta', email);
        if (snapScreens) await u.snap('ilk-giris-1-kod-iste');
        const before = mailFiles(email);
        await Promise.all([page.waitForURL(/KodDogrula/), page.click('#send-code')]);
        let code = '';
        for (let i = 0; i < 50 && !code; i++) {
          const fresh = mailFiles(email).filter(f => !before.includes(f));
          if (fresh.length) code = (fs.readFileSync(fresh[0], 'utf8').match(/kodunuz: (\d{6})/) || [])[1] || '';
          else await page.waitForTimeout(200);
        }
        if (!code) throw new Error('Kod gelmedi: ' + email + ' (dakikada bir kod sınırı olabilir)');
        if ((await page.inputValue('#Eposta')) !== email) await page.fill('#Eposta', email);
        await page.fill('#Kod', code);
        if (snapScreens) await u.snap('ilk-giris-2-kod-dogrula');
        await Promise.all([page.waitForNavigation(), page.click('#verify-code')]);
        await page.fill('#YeniSifre', DEMO_PASSWORD);
        await page.fill('#OnaylamaSifresi', DEMO_PASSWORD);
        if (snapScreens) await u.snap('ilk-giris-3-sifre-belirle');
        await Promise.all([page.waitForURL(/Hesap\/Giris/), page.click('#save-password')]);
        await u.login(email, DEMO_PASSWORD);
      },
      href: async selector => page.locator(selector).first().getAttribute('href'),
    };
    return u;
  }
  const step = async (name, fn) => { try { await fn(); } catch (e) { console.log(`  ATLANDI ${name}: ${e.message.split('\n')[0]}`); } };

  // ---------------- Dekanlık ----------------
  console.log('== Dekanlık');
  const d = await user('dekanlik');
  await step('giriş', async () => { await d.go('/Hesap/Giris'); await d.snap('giris'); 
    if (deanPassword === 'kod') await d.firstLogin(deanEmail, false); else await d.login(deanEmail, deanPassword); });
  for (const [p, n] of [['/KurumRaporlari/Fakulte', 'genel-bakis'], ['/Donemler', 'donemler'], ['/NotKurallari', 'not-kurallari'],
    ['/Bolumler', 'bolumler'], ['/Kullanicilar', 'kullanicilar'], ['/Kullanicilar/Olustur', 'kullanici-olustur'],
    ['/OptikSablonlar', 'optik-sablonlar'], ['/OptikSablonlar/Olustur', 'optik-sablon-olustur'], ['/Onaylar', 'onaylar'],
    ['/DenetimKayitlari', 'islem-kayitlari'], ['/KurumRaporlari/GeriDonusum', 'geri-donusum']])
    await step(n, async () => { await d.go(p); await d.snap(n); });

  // ---------------- Öğretim elemanı (raporu gönderebilmek için önce) ----------------
  console.log('== Öğretim elemanı');
  const t = await user('ogretim-elemani');
  let courseUrl = null, examId = null;
  await step('ilk giriş', async () => { await t.firstLogin('demo.ogretim@sds.local', true); });
  await step('derslerim', async () => { await t.go('/Anasayfa/Liste'); await t.snap('derslerim'); });
  await step('ders', async () => {
    // Demo sınavları ve sonuçları olan ders.
    courseUrl = await t.page.locator('main a[href*="/Dersler/Ayrinti/"]', { hasText: 'DEMO101' }).first().getAttribute('href');
    await t.go(courseUrl); await t.snap('ders-sayfasi'); await t.snap('ders-sayfasi-tam', { full: true });
    await t.snap('rapor-durumu-taslak', { locator: '#report-status' });
  });
  await step('sınav listesi', async () => { await t.go('/Sinavlar'); await t.snap('sinavlar'); });
  await step('sınav', async () => {
    await t.go(courseUrl);
    // Tamamlanmış (sonuçlu) sınav tercih edilir.
    const done = t.page.locator('main a[href*="/Sinavlar/Ayrinti/"]', { hasText: 'Tamamlandı' });
    const h = (await done.count()) ? await done.first().getAttribute('href') : await t.href('main a[href*="/Sinavlar/Ayrinti/"]');
    examId = h.split('/').pop().split('?')[0];
    await t.go(h); await t.snap('sinav-ayrinti');
  });
  await step('sihirbaz', async () => {
    for (let a = 1; a <= 5; a++) { await t.go(`/Sihirbaz/Liste/${examId}?adim=${a}`); await t.snap(`sihirbaz-${a}`, { full: true }); }
  });
  for (const [p, n] of [['Rapor', 'sinav-raporu'], ['Eslestirme', 'cikti-eslestirme'], ['CevapAnahtari', 'cevap-anahtari'],
    ['Optik', 'optik-kayitlar'], ['Puanlar', 'puan-tablosu'], ['Sonuclar', 'sonuclar'], ['Gecmis', 'surum-gecmisi']])
    await step(n, async () => { await t.go(`/Sinavlar/${p}/${examId}`); await t.snap(n, { full: n === 'sinav-raporu' }); });
  await step('müdek', async () => {
    await t.go(courseUrl.replace('/Ayrinti/', '/Mudek/') + '?yuksek=2&orta=1&dusuk=2'); await t.snap('mudek-ornek-kagitlar');
  });
  for (const [p, n] of [['Donem', 'donem-degerlendirmesi'], ['Banka', 'soru-bankasi'], ['Karsilastir', 'gecmis-yillar']])
    await step(n, async () => { await t.go(courseUrl.replace('/Ayrinti/', `/${p}/`)); await t.snap(n); });
  await step('işlem kayıtları', async () => { await t.go('/DenetimKayitlari'); await t.snap('islem-kayitlari'); });
  await step('onaylar', async () => { await t.go('/Onaylar'); await t.snap('onaylar'); });
  await step('gönder', async () => {
    await t.go(courseUrl);
    if (await t.page.locator('#report-submit').count()) await t.submit('#report-submit');
    await t.snap('rapor-durumu-gonderildi', { locator: '#report-status' });
  });

  // ---------------- Bölüm Başkanlığı ----------------
  console.log('== Bölüm Başkanlığı');
  const h = await user('bolum-baskanligi');
  await step('ilk giriş', async () => { await h.firstLogin('demo.bolumbaskani@sds.local', false); });
  await step('panel seçimi', async () => { await h.go('/Anasayfa/PanelSec'); await h.snap('panel-secimi'); await h.panel('BolumBaskanligi'); });
  for (const [p, n] of [['/KurumRaporlari/Bolum', 'genel-bakis'], ['/Anasayfa/Liste', 'bolum-dersleri'], ['/Dersler', 'dersler-rapor-durumu'],
    ['/Bologna', 'bologna-aktarim'], ['/Dersler/Olustur', 'ders-tanimla'], ['/Kullanicilar', 'kullanicilar'],
    ['/Kullanicilar/Olustur', 'ogretim-elemani-hesabi'], ['/Onaylar', 'onaylar'], ['/DenetimKayitlari', 'islem-kayitlari']])
    await step(n, async () => { await h.go(p); await h.snap(n); });
  await step('gönderilmiş ders', async () => {
    await h.go(courseUrl); await h.snap('gonderilmis-ders', { full: true });
    if (await h.page.locator('#revision-request').count()) await h.snap('revizyon-iste', { locator: '#revision-request' });
  });

  // ---------------- Yardımcı öğretim elemanı ----------------
  console.log('== Yardımcı öğretim elemanı');
  const y = await user('yardimci');
  await step('ilk giriş', async () => { await y.firstLogin('demo.yardimci@sds.local', false); });
  await step('derslerim', async () => { await y.go('/Anasayfa/Liste'); await y.snap('derslerim'); });
  await step('ders', async () => {
    const c = await y.href('main a[href*="/Dersler/Ayrinti/"]'); await y.go(c); await y.snap('ders-sayfasi', { full: true });
  });

  await browser.close();
  console.log(`\n${shots.length} ekran görüntüsü: ${OUT}`);
})().catch(e => { console.error(e); process.exit(1); });
