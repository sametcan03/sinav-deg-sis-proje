#!/usr/bin/env node
// Fakülte kapsamı uçtan uca testi (gerçek tarayıcı ile):
//   - Kurulum sorumlusu (Seed:AdminEmail ya da Auth:SystemAdmins) tüm fakülteleri görür, "Yönet" ile seçtiği
//     fakültenin Dekanlık sayfalarına (bölümler, genel bakış, kullanıcılar) geçer.
//   - Seçtiği fakültede mevcut bir öğretim elemanına Dekanlık verir ve geri alır.
//   - Kendi fakültesine döner.
// Web uygulaması verilen hesap kurulum sorumlusu olacak şekilde çalışmalı, ör.:
//   Auth__SystemAdmins__0=admin@test.local dotnet run --project src/Sds.Web
// Kullanım: node scripts/test-fakulte-kapsam.js <eposta> <sifre> [diger-fakulte-adi]

const { chromium } = require('playwright');

const BASE = process.env.WEB_URL || 'http://localhost:5180';
const [email, password, otherFaculty = 'Edebiyat Fakültesi'] = process.argv.slice(2);
if (!email || !password) {
  console.error('Kullanım: node scripts/test-fakulte-kapsam.js <eposta> <sifre> [diger-fakulte-adi]');
  process.exit(2);
}
let pass = 0, fail = 0;
const ok = (cond, label, detail = '') => {
  if (cond) { pass++; console.log('  OK    ' + label); }
  else { fail++; console.log('  HATA  ' + label + (detail ? ': ' + detail : '')); }
};

(async () => {
  const browser = await chromium.launch();
  const context = await browser.newContext();
  await context.addInitScript(() => { try { localStorage.setItem('sds-tour-auto', 'off'); } catch (e) { } });
  const page = await context.newPage();
  const go = async p => { await page.goto(BASE + p); await page.waitForLoadState('networkidle'); };
  const flash = async () => ((await page.locator('[data-flash]').first().textContent().catch(() => '')) || '').trim().replace(/\s+/g, ' ');
  const main = async () => (await page.locator('main').innerText()).replace(/\s+/g, ' ');
  const submit = async loc => { await Promise.all([page.waitForLoadState('networkidle'), loc.click()]); };
  const selectFaculty = async name => {
    await go('/Fakulteler');
    await submit(page.locator(`[data-select-faculty="${name}"]`));
  };

  try {
    await go('/Hesap/Giris');
    await page.fill('#Eposta', email);
    await page.fill('#Sifre', password);
    await Promise.all([page.waitForNavigation(), page.click('main button[type=submit]')]);

    console.log('\n== Kurulum sorumlusu: tüm fakülteler');
    await go('/Fakulteler');
    const rows = await page.locator('main tbody tr').count();
    ok((await page.locator('[data-all-faculties]').count()) === 1 && rows > 1, 'Tüm fakülteler listelenir', String(rows));
    const own = ((await page.locator('tr:has([data-managed-faculty]) td').first().innerText()).split('\n')[0]).replace('Yönettiğiniz fakülte', '').trim();
    ok(own.length > 0, 'Yönetilen fakülte işaretli', own);

    console.log(`\n== "${otherFaculty}" yönetilir`);
    await selectFaculty(otherFaculty);
    ok((await flash()).includes(otherFaculty), 'Fakülte seçildi', await flash());
    ok((await page.locator(`tr:has([data-managed-faculty])`).innerText()).includes(otherFaculty), 'Seçilen fakülte işaretlendi');
    await go('/Bolumler');
    const bolumler = await main();
    ok(bolumler.includes(otherFaculty) && !bolumler.includes(own), 'Bölümler sayfası seçilen fakültenin bölümlerini gösterir');
    await go('/KurumRaporlari/Fakulte');
    ok((await page.locator('main h1').first().innerText()).includes(otherFaculty), 'Genel bakış seçilen fakültenin');

    console.log('\n== Mevcut öğretim elemanına Dekanlık verilir ve geri alınır');
    await go('/Kullanicilar?arama=' + encodeURIComponent('@'));
    const row = page.locator('main tbody tr', { hasNotText: 'Dekanlık' }).filter({ hasText: 'Öğretim Elemanı' }).first();
    const name = (await row.locator('td').first().innerText()).trim();
    ok(name.length > 0, 'Fakültenin öğretim elemanı aranınca listelenir', name);
    await Promise.all([page.waitForNavigation(), row.locator('a[title="Düzenle"]').click()]);
    await page.locator('input[name=Roller][value=Dekan]').check();
    await submit(page.locator('main form button[type=submit]').first());
    ok((await flash()).length > 0 && !(await main()).includes('yetkiniz yok'), 'Dekanlık verildi', await flash());
    await go('/Kullanicilar');
    ok((await main()).includes(name), 'Yeni Dekanlık hesabı yönetici listesinde');
    await Promise.all([page.waitForNavigation(), page.locator('main tbody tr', { hasText: name }).locator('a[title="Düzenle"]').click()]);
    await page.locator('input[name=Roller][value=Dekan]').uncheck();
    await submit(page.locator('main form button[type=submit]').first());
    const text = await main();
    ok(text.includes('en az bir aktif Dekanlık'), 'Fakültenin tek Dekanlığı geri alınamaz', text.slice(0, 200));

    console.log('\n== Kendi fakültesine dönülür');
    await selectFaculty(own);
    await go('/Bolumler');
    ok((await main()).includes(own), 'Bölümler yeniden kendi fakültesinin');
  } catch (e) {
    fail++;
    console.log('  HATA  ' + e.message.split('\n')[0]);
  }
  await browser.close();
  console.log(`\nSonuç: ${pass} başarılı, ${fail} başarısız`);
  process.exit(fail ? 1 : 0);
})();
