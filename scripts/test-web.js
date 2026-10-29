#!/usr/bin/env node
// Web arayüzü uçtan uca testi (gerçek tarayıcı ile).
// Gereksinim: npm i playwright && npx playwright install chromium
// Web uygulaması çalışıyor olmalı (dotnet run --project src/Sds.Web); yapay zeka adımları için
// sahte sunucu: python3 scripts/fake-claude.py 5199 /tmp/fake-claude.log ve
// Ai__Provider=Claude Ai__Claude__ApiKey=test Ai__Claude__BaseUrl=http://localhost:5199
// Kullanım: node scripts/test-web.js <admin-eposta> <admin-sifre> [ekran-goruntusu-klasoru]
// Not: "TEST" adlı örnek kayıtlar ekler.

const { chromium } = require('playwright');
const fs = require('fs');
const os = require('os');
const path = require('path');

const BASE = process.env.WEB_URL || 'http://localhost:5180';
const [adminEmail, adminPassword, shotDir] = process.argv.slice(2);
if (!adminEmail || !adminPassword) {
  console.error('Kullanım: node scripts/test-web.js <admin-eposta> <admin-sifre> [ekran-goruntusu-klasoru]');
  process.exit(2);
}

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
  const page = await context.newPage();
  page.on('console', m => { if (m.type() === 'error') consoleErrors.push(`${page.url()}: ${m.text()}`); });
  page.on('pageerror', e => consoleErrors.push(`${page.url()}: ${e.message}`));
  page.on('dialog', d => d.accept()); // data-confirm onayları

  const go = async p => { await page.goto(BASE + p); await page.waitForLoadState('networkidle'); };
  const snap = async name => {
    if (!shotDir) return;
    await page.screenshot({ path: path.join(shotDir, `${String(++shot).padStart(2, '0')}-${name}.png`), fullPage: true });
  };
  const flash = async () => (await page.locator('[data-flash]').first().textContent().catch(() => '') || '').trim();
  // type belirtilmemiş düğme de gönderme düğmesidir; type="button" olanlar hariç.
  const submit = async (form) => { await Promise.all([page.waitForLoadState('networkidle'), form.locator('button:not([type=button])').first().click()]); };
  const login = async (email, password) => {
    await go('/Account/Login');
    await page.fill('#Email', email);
    await page.fill('#Password', password);
    await Promise.all([page.waitForNavigation(), page.click('button[type=submit]')]);
  };
  const logout = async () => {
    await page.click('header .dropdown-toggle');
    await Promise.all([page.waitForNavigation(), page.click('form[action$="/Account/Logout"] button')]);
  };

  try {
    console.log('API adresi: ' + BASE);

    console.log('\n== Giriş');
    await go('/Courses');
    ok(page.url().includes('/Account/Login'), 'Girişsiz sayfa giriş ekranına yönlendirir');
    await snap('giris');
    await page.fill('#Email', adminEmail);
    await page.fill('#Password', 'yanlis-sifre');
    await Promise.all([page.waitForLoadState('networkidle'), page.click('button[type=submit]')]);
    ok((await page.textContent('body')).includes('E-posta veya şifre hatalı'), 'Yanlış şifre mesajı');
    // Aynı formda (dönüş adresi gizli alanda korunur) doğru şifreyle giriş.
    await page.fill('#Password', adminPassword);
    await Promise.all([page.waitForNavigation(), page.click('button[type=submit]')]);
    ok(page.url().includes('/Courses'), 'Giriş sonrası istenen sayfaya döner');

    console.log('\n== Yönetim: fakülte, bölüm, kullanıcı, şablon, ders');
    await go('/Faculties');
    await page.fill('form[action$="/Faculties/Create"] #Name', `TEST Web Fakülte ${suf}`);
    await submit(page.locator('form[action$="/Faculties/Create"]'));
    ok((await flash()).includes('eklendi'), 'Fakülte eklendi');

    await go('/Departments');
    await page.selectOption('#FacultyId', { label: `TEST Web Fakülte ${suf}` });
    await page.fill('form[action$="/Departments/Create"] #Name', `TEST Web Bölüm ${suf}`);
    await submit(page.locator('form[action$="/Departments/Create"]'));
    ok((await flash()).includes('eklendi'), 'Bölüm eklendi');

    await go('/Users/Create');
    await page.fill('#Email', `webhoca.${suf}@test.local`);
    await page.fill('#FullName', 'Web Test Hoca');
    await page.selectOption('#DepartmentId', { label: `TEST Web Fakülte ${suf} / TEST Web Bölüm ${suf}` });
    await submit(page.locator('main form'));
    const tempPassword = await page.inputValue('#tempPassword').catch(() => '');
    ok(tempPassword.length >= 8, 'Kullanıcı oluşturuldu, geçici şifre gösterildi');
    await snap('gecici-sifre');

    await go('/Users/Create');
    await page.fill('#Email', `bos.${suf}@test.local`);
    await page.fill('#FullName', 'Bölümsüz Hoca');
    await submit(page.locator('main form'));
    ok((await flash()).includes('bölüm seçilmeli'), 'İş kuralı hatası formda gösterilir (bölüm zorunlu)');

    await go('/OpticalTemplates/Create');
    await page.fill('#Name', `TEST Web Şablon ${suf}`);
    for (const [id, v] of [['StudentNoStart', 1], ['StudentNoEnd', 12], ['FullNameStart', 13], ['FullNameEnd', 30], ['BookletStart', 31], ['BookletEnd', 31], ['AnswersStart', 32]])
      await page.fill('#' + id, String(v));
    await submit(page.locator('main form'));
    ok(page.url().includes('/OpticalTemplates/Preview'), 'Şablon oluşturuldu (boşluk işaretiyle), önizlemeye geçildi');
    await page.fill('textarea[name=lines]', `${'123456789012'}${'ÖRNEK ÖĞRENCİ'.padEnd(18)}AAB*CD`);
    await page.fill('#questionCount', '5');
    await submit(page.locator('main form'));
    ok((await page.textContent('table')).includes('AB*CD'), 'Şablon önizlemesi satırı okur');
    await snap('sablon-onizleme');

    await go('/Courses/Create');
    await page.fill('#Code', `W${suf}`);
    await page.fill('#Name', 'Web Olasılık');
    await page.selectOption('#DepartmentId', { label: `TEST Web Fakülte ${suf} / TEST Web Bölüm ${suf}` });
    await submit(page.locator('main form'));
    ok(page.url().includes('/Courses/Details'), 'Ders oluşturuldu');
    const courseUrl = new URL(page.url()).pathname;
    await page.selectOption('select[name=userId]', { label: 'Web Test Hoca (TEST Web Bölüm ' + suf + ')' });
    await submit(page.locator('form[action*="AddInstructor"]'));
    ok((await page.textContent('main')).includes('Web Test Hoca'), 'Hoca derse atandı');
    await logout();

    console.log('\n== Öğretim üyesi: ilk giriş ve kazanımlar');
    await login(`webhoca.${suf}@test.local`, tempPassword);
    ok(page.url().includes('/Account/ChangePassword'), 'Geçici şifreyle girişte şifre değiştirme istenir');
    await go('/Courses');
    ok(page.url().includes('ChangePassword'), 'Şifre değişmeden başka sayfaya geçilemez');
    const newPassword = `WebTest${suf}Sifre`;
    await page.fill('#CurrentPassword', tempPassword);
    await page.fill('#NewPassword', newPassword);
    await page.fill('#ConfirmPassword', newPassword);
    await submit(page.locator('main form').first());
    ok((await flash()).includes('Şifreniz değiştirildi'), 'Şifre değiştirildi');
    ok((await page.locator('aside.sidebar').count()) === 1 && (await page.locator('a[href="/Users"]').count()) === 0,
      'Menü göründü; hoca yönetim menüsünü görmez');

    await go(courseUrl);
    await page.click('button[data-bs-target="#oc-text"]');
    await page.fill('#oc-text textarea', '1. Olasılık kavramını tanımlar.\n2. Koşullu olasılık hesaplar.\n3. Rastgele değişkenleri yorumlar.');
    await submit(page.locator('#oc-text form'));
    ok((await flash()).includes('3 yeni'), 'Kazanımlar metinden içe aktarıldı');
    await snap('ders-detay');

    console.log('\n== Sınav, anahtar, optik veri');
    await page.click('a[href^="/Exams/Create"]');
    await page.waitForLoadState('networkidle');
    await page.fill('#Name', 'Web Vize');
    await page.fill('#QuestionCount', '6');
    await page.selectOption('#OpticalTemplateId', { label: `TEST Web Şablon ${suf}` });
    await snap('sinav-olustur');
    await submit(page.locator('main form'));
    ok((await flash()).includes('otomatik oluşturuldu'), 'Sınav oluşturuldu, sorular otomatik');
    const examPath = new URL(page.url()).pathname.replace('/Details', '');
    const examId = examPath.split('/').pop();
    await snap('sinav-genel');

    await go(`/Exams/AnswerKey/${examId}`);
    const key = 'ABCDAB';
    for (let i = 0; i < key.length; i++) await page.fill(`#k-A-${i}`, key[i].toLowerCase());
    await submit(page.locator('form[action*="/Exams/AnswerKey/"]'));
    ok((await flash()).includes('A kitapçığının cevap anahtarı kaydedildi'), 'Cevap anahtarı kaydedildi');
    ok((await page.inputValue('#k-A-0')) === 'A', 'Küçük harf büyük harfe çevrildi');
    await snap('cevap-anahtari');

    await go(`/Exams/Details/${examId}`);
    await submit(page.locator('form:has(input[value=complete])'));
    ok((await flash()).includes('Sınav tamamlandı'), 'Sınav tamamlandı');

    const answers = ['ABCDAB', 'ABCDAB', 'ABCDAB', 'ACCDAC', 'ACCDAC', 'AC DA ', 'ACCDCB', 'BCCDCB', 'ACCDCB', 'ACCD B'];
    const opt = path.join(os.tmpdir(), `optik-${suf}.txt`);
    fs.writeFileSync(opt, answers.map((a, i) => `${suf}${String(i + 1).padStart(2, '0')}`.padEnd(12) + `ÖĞRENCİ ${i + 1}`.padEnd(18) + 'A' + a).join('\n') + '\n');
    await go(`/Exams/Optical/${examId}`);
    await page.setInputFiles('input[type=file][name=file]', opt);
    await submit(page.locator('form[enctype="multipart/form-data"]'));
    ok((await flash()).includes('10 öğrenci puanlandı'), 'Optik dosya yüklendi, 10 öğrenci puanlandı');
    await snap('optik-veri');

    await go(`/Exams/Results/${examId}`);
    const rows = await page.locator('tbody tr').count();
    ok(rows === 10, '10 sonuç satırı', String(rows));
    await page.locator('a[title="Cevaplar"]').first().click();
    await page.waitForLoadState('networkidle');
    ok((await page.textContent('main')).includes('Doğru cevap'), 'Öğrenci cevap detayı');
    await go(`/Exams/Results/${examId}`);
    await snap('sonuclar');

    console.log('\n== Kazanım eşleştirme (yapay zeka)');
    await go(`/Exams/Mapping/${examId}`);
    await page.fill('textarea[name=text]', '1) Olasılık tanımı 2) Koşullu olasılık 3) Rastgele değişken 4) Olay 5) Bayes 6) Beklenen değer');
    await submit(page.locator('form[action*="/Exams/Paper/"]'));
    ok((await flash()).includes('Sınav kağıdı kaydedildi'), 'Sınav kağıdı (metin) kaydedildi');
    await submit(page.locator('form[action*="/Exams/Suggest/"]'));
    ok((await flash()).includes('6 eşleştirme önerdi'), 'Yapay zeka 6 eşleştirme önerdi');
    await snap('eslestirme-oneri');
    await submit(page.locator('form[action*="/Exams/ApproveAll/"]'));
    ok((await flash()).includes('onaylandı'), 'Öneriler onaylandı');
    // 2. soruyu elle ÖÇ3'e de bağla
    const q2 = page.locator('#q2 form');
    await q2.locator('label:has-text("ÖÇ3")').click();
    await submit(q2);
    ok((await page.locator('#q2 label.btn-success').count()) === 2, '2. soru elle iki kazanıma bağlandı');
    await snap('eslestirme-onayli');

    console.log('\n== Rapor');
    await go(`/Exams/Report/${examId}`);
    ok((await page.locator('canvas').count()) === 3, 'Üç grafik çizildi');
    await submit(page.locator('form[action*="/Exams/Analysis/"]'));
    ok((await page.textContent('#analysis')).includes('Sınav genelinde başarı orta düzeyde'), 'Yapay zeka yorumu gösterildi');
    await page.waitForTimeout(500);
    await snap('rapor');
    const [download] = await Promise.all([page.waitForEvent('download'), page.click('a[href*="/Exams/ReportPdf/"]')]);
    const pdfPath = path.join(os.tmpdir(), `rapor-${suf}.pdf`);
    await download.saveAs(pdfPath);
    ok(fs.readFileSync(pdfPath).subarray(0, 4).toString() === '%PDF', 'PDF rapor indirildi');

    console.log('\n== Tema ve yetki');
    await page.click('[data-toggle-theme]');
    ok((await page.getAttribute('html', 'data-bs-theme')) === 'dark', 'Koyu temaya geçildi');
    await snap('rapor-koyu');
    await page.click('[data-toggle-theme]');
    // Aşağıdaki bilinçli 403/404 denemeleri konsola "Failed to load resource" yazar; kontrol onlardan önce yapılır.
    ok(consoleErrors.length === 0, 'Tarayıcı konsolunda hata yok', consoleErrors.slice(0, 5).join(' | '));
    await go('/Users');
    ok((await page.textContent('main')).includes('yetkiniz yok'), 'Hoca kullanıcı yönetimine giremez');
    await go('/Exams/Details/00000000-0000-0000-0000-000000000001');
    ok((await page.textContent('main')).includes('Sınav bulunamadı'), 'Olmayan sınav: bulunamadı sayfası');

    console.log('\n== Şifremi unuttum');
    await logout();
    await page.click('a[href$="/Account/ForgotPassword"]');
    await page.waitForLoadState('networkidle');
    await snap('sifremi-unuttum');
    await page.fill('#Email', `webhoca.${suf}@test.local`);
    await submit(page.locator('form[action$="/Account/ForgotPassword"]'));
    ok((await page.textContent('main')).includes('Talebiniz alındı'), 'Şifre sıfırlama talebi gönderildi');
    await login(adminEmail, adminPassword);
    ok((await page.locator('a[href="/PasswordResets"] .badge').count()) === 1, 'Yönetici menüsünde bekleyen talep sayısı görünür');
    await go('/PasswordResets');
    await snap('sifre-talepleri');
    const row = page.locator('tr', { hasText: `webhoca.${suf}@test.local` });
    await submit(row.locator('form[action*="/PasswordResets/Approve/"]'));
    const resetPassword = await page.inputValue('#tempPassword').catch(() => '');
    ok(resetPassword.length >= 12, 'Talep onaylandı, yeni geçici şifre gösterildi');
    await logout();
    await login(`webhoca.${suf}@test.local`, resetPassword);
    ok(page.url().includes('/Account/ChangePassword'), 'Yeni geçici şifreyle girişte şifre değiştirme istenir');
  } catch (e) {
    fail++;
    console.log('  HATA  Beklenmeyen hata: ' + e.message);
    if (shotDir) await page.screenshot({ path: path.join(shotDir, 'hata.png'), fullPage: true }).catch(() => {});
  }

  await browser.close();
  console.log(`\nSonuç: ${pass} başarılı, ${fail} başarısız`);
  process.exit(fail === 0 ? 0 : 1);
})();
