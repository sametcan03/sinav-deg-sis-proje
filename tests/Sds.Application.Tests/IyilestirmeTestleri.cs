using System.Globalization;
using System.Text.Json;
using ClosedXML.Excel;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Grading;
using Sds.Application.Improvements;
using Sds.Application.Reports;
using Sds.Core.Entities;
using Sds.Core.Enums;
using Sds.Infrastructure.Spreadsheets;
using UglyToad.PdfPig;

namespace Sds.Application.Tests;

/// <summary>
/// Aşama 6: 6.1 iyileştirme önerisi akışı (kabul 8: öneriler sayısal analizle tutarlı; kabul/düzenle/reddet/kendi
/// değerlendirmesi) ve 6.2 indirilen raporların (PDF, Excel) ekrandaki değerlerle aynı olması (kabul 9).
/// </summary>
public class IyilestirmeTestleri
{
    private readonly TestKurumu _kurum = new();
    private readonly Sinav _sinav;

    public IyilestirmeTestleri()
    {
        var ders = _kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni);
        _sinav = new Sinav { DersId = ders.Id, Ad = "Vize", Tur = SinavTuru.Vize, Bicim = SinavBicimi.CokluSecim, SoruSayisi = 4, EnFazlaPuan = 100, KitapcikSayisi = 1 };
        _kurum.Db.Sinavlar.Add(_sinav);
        var qs = Enumerable.Range(1, 4).Select(n => new SinavSorusu { SinavId = _sinav.Id, Numara = n, EnFazlaSkorlar = 25, Konu = n <= 2 ? "Önermeler" : "Sayma" }).ToList();
        _kurum.Db.SinavSorulari.AddRange(qs);
        var anahtar = new CevapAnahtari { SinavId = _sinav.Id, Kitapcik = "A" };
        for (var i = 1; i <= 4; i++)
            anahtar.Ogeler.Add(new CevapAnahtarOgesi { CevapAnahtarId = anahtar.Id, Konum = i, DogruSecenekler = "A" });
        _kurum.Db.CevapAnahtarlari.Add(anahtar);
        var o1 = new OgrenmeCiktisi { DersId = ders.Id, Numara = 1, Aciklama = "Önermeleri açıklar" };
        var o2 = new OgrenmeCiktisi { DersId = ders.Id, Numara = 2, Aciklama = "Sayma yapar" };
        _kurum.Db.OgrenmeCiktilari.AddRange(o1, o2);
        _kurum.Db.SoruCiktilari.AddRange(
            new SoruCiktisi { SinavSoruId = qs[0].Id, OgrenmeCiktiId = o1.Id },
            new SoruCiktisi { SinavSoruId = qs[1].Id, OgrenmeCiktiId = o1.Id },
            new SoruCiktisi { SinavSoruId = qs[2].Id, OgrenmeCiktiId = o2.Id },
            new SoruCiktisi { SinavSoruId = qs[3].Id, OgrenmeCiktiId = o2.Id });
        // Beş öğrenci; sayma (S3, S4) zayıf.
        string[] sayfalar = ["AAAA", "AAAB", "AABB", "ABBB", "AAB "];
        for (var s = 0; s < sayfalar.Length; s++)
        {
            var st = new Ogrenci { OgrenciNo = $"20330200{s}", TamAd = $"Öğrenci {s}" };
            _kurum.Db.Ogrenciler.Add(st);
            var r = new SinavSonucu { SinavId = _sinav.Id, OgrenciId = st.Id, Katilim = KatilimDurumu.Katildi };
            for (var i = 0; i < 4; i++)
            {
                var g = sayfalar[s][i] == ' ' ? null : sayfalar[s][i].ToString();
                r.Cevaplar.Add(new SinavCevabi { SinavSoruId = qs[i].Id, VerilenSecenek = g, Puan = g == "A" ? 25 : 0 });
            }
            r.HamPuan = r.Cevaplar.Sum(a => a.Puan);
            _kurum.Db.SinavSonuclari.Add(r);
        }
        _kurum.Db.SaveChanges();
        _kurum.Olarak(_kurum.CsOgretmeni);
    }

    private RaporServisi Raporlar(IAiIstemcisi? ai = null) =>
        new(_kurum.Db, _kurum.Guncel, _kurum.Erisim, new NotlandirmaServisi(_kurum.Db), ai ?? new KaydedenAi("{}"), _kurum.Kurallar);

    private IyilestirmeServisi Iyilestirmeler => new(_kurum.Db, _kurum.Guncel, _kurum.Erisim, Raporlar());

    private static string AnalizJson(params object[] oneriler) => JsonSerializer.Serialize(new
    {
        summary = "Özet", findings = Array.Empty<object>(), recommendations = new[] { "Öneri" }, suggestions = oneriler
    });

    // ---------- 6.1 ----------

    [Fact]
    public async Task Ai_oneriler_are_dogrulanan_karsi_istatistikler()
    {
        var rapor = await Raporlar().KurAsync(_sinav.Id, default);
        var oc2 = rapor.Ciktilar.Single(o => o.Kod == "ÖÇ2").BasariOrani!.Value; // 30
        Assert.Equal(30m, oc2);

        Assert.True(IyilestirmeServisi.Denetle(rapor, new AiOnerisi("Sayma tekrar", "", "ÖÇ2", [3, 4], 30)).Tutarli);
        Assert.True(IyilestirmeServisi.Denetle(rapor, new AiOnerisi("Sayma tekrar", "", "ÖÇ2", [3], 30.8m)).Tutarli); // ±1
        var yanlisOran = IyilestirmeServisi.Denetle(rapor, new AiOnerisi("x", "", "ÖÇ2", [3], 50));
        Assert.False(yanlisOran.Tutarli);
        Assert.Contains("ölçülen %30", yanlisOran.Not);
        Assert.False(IyilestirmeServisi.Denetle(rapor, new AiOnerisi("x", "", "ÖÇ2", [1], 30)).Tutarli); // S1 ÖÇ2'ye bağlı değil
        Assert.False(IyilestirmeServisi.Denetle(rapor, new AiOnerisi("x", "", "ÖÇ9", [], null)).Tutarli);
        Assert.False(IyilestirmeServisi.Denetle(rapor, new AiOnerisi("x", "", null, [], null)).Tutarli); // dayanaksız
        var soruya = IyilestirmeServisi.Denetle(rapor, new AiOnerisi("x", "", "ÖÇ2", [4], 20, OranTurleri.SoruDogru));
        Assert.True(soruya.Tutarli);
        Assert.Equal(20m, soruya.Gercek); // S4 doğru oranı
    }

    [Fact]
    public async Task Oran_turler_den_the_yonerge_are_dogrulanan()
    {
        var rapor = await Raporlar().KurAsync(_sinav.Id, default);
        // S3: A A B B B → B şıkkını seçenler %60 ("aynı yanlış seçeneği işaretleyen öğrenci oranı yüksek soru").
        var secenek = IyilestirmeServisi.Denetle(rapor, new AiOnerisi("Çeldirici B ele alınmalı", "", "ÖÇ2", [3], 60, OranTurleri.YanlisSecenek, "b"));
        Assert.Equal((true, 60m), (secenek.Tutarli, secenek.Gercek));
        var digerSecenek = IyilestirmeServisi.Denetle(rapor, new AiOnerisi("x", "", "ÖÇ2", [3], 60, OranTurleri.YanlisSecenek, "C"));
        Assert.False(digerSecenek.Tutarli); // C seçen yok
        Assert.False(IyilestirmeServisi.Denetle(rapor, new AiOnerisi("x", "", "ÖÇ2", [3], 60, OranTurleri.YanlisSecenek)).Tutarli); // şık yok

        // "Başarısı düşük konu": Sayma (S3, S4) %30.
        var konu = IyilestirmeServisi.Denetle(rapor, new AiOnerisi("Sayma tekrar", "", "ÖÇ2", [3, 4], 30, OranTurleri.KonuBasarisi, Konu: "sayma"));
        Assert.Equal((true, 30m), (konu.Tutarli, konu.Gercek));
        var konuYanlisQ = IyilestirmeServisi.Denetle(rapor, new AiOnerisi("x", "", "ÖÇ1", [1], 30, OranTurleri.KonuBasarisi, Konu: "Sayma"));
        Assert.Contains("1. soru Sayma konusunda değil", konuYanlisQ.Not);
        Assert.False(IyilestirmeServisi.Denetle(rapor, new AiOnerisi("x", "", "ÖÇ2", [3], 30, OranTurleri.KonuBasarisi, Konu: "Olasılık")).Tutarli);

        // Boş bırakma ve yanlış oranı: S4 boş %20, yanlış %60.
        Assert.True(IyilestirmeServisi.Denetle(rapor, new AiOnerisi("x", "", "ÖÇ2", [4], 20, OranTurleri.SoruBos)).Tutarli);
        Assert.True(IyilestirmeServisi.Denetle(rapor, new AiOnerisi("x", "", "ÖÇ2", [4], 60, OranTurleri.SoruYanlis)).Tutarli);
        // Çıktı başarısı yerine soru oranı yazılmışsa tür sayesinde yanlışlıkla "tutarsız" denmez; tür yanlışsa yakalanır.
        Assert.False(IyilestirmeServisi.Denetle(rapor, new AiOnerisi("x", "", "ÖÇ2", [4], 60, OranTurleri.CiktiBasarisi)).Tutarli);
        // ÖÇ2 öğrenci başarıları 100, 50, 0, 0, 0 → eşiğin altında %60.
        var altinda = IyilestirmeServisi.Denetle(rapor, new AiOnerisi("x", "", "ÖÇ2", [3], 60, OranTurleri.AltindaEsik));
        Assert.Equal((true, 60m), (altinda.Tutarli, altinda.Gercek));
        Assert.Contains("tanınmadı", IyilestirmeServisi.Denetle(rapor, new AiOnerisi("x", "", "ÖÇ2", [3], 40, "guess")).Not);
    }

    [Fact]
    public async Task Oneri_olmadan_soru_oran_veya_cikti_mi_isaretlenen()
    {
        var rapor = await Raporlar().KurAsync(_sinav.Id, default);
        var yokSoru = IyilestirmeServisi.Denetle(rapor, new AiOnerisi("Genel tekrar", "", "ÖÇ2", [], 30));
        Assert.False(yokSoru.Tutarli);
        Assert.Contains("Gerekçe eksik: ilgili soru belirtilmemiş", yokSoru.Not);
        var yokOran = IyilestirmeServisi.Denetle(rapor, new AiOnerisi("Sayma tekrar", "", "ÖÇ2", [3], null));
        Assert.Contains("Gerekçe eksik: oran belirtilmemiş", yokOran.Not);
        var yokCikti = IyilestirmeServisi.Denetle(rapor, new AiOnerisi("S4 gözden geçirilmeli", "", null, [4], 20));
        Assert.False(yokCikti.Tutarli);
        Assert.Contains("çıktı (ÖÇ2)", yokCikti.Not);
        // Öğretim elemanının kendi değerlendirmesinde gerekçe zorunlu değildir.
        Assert.True(IyilestirmeServisi.Denetle(rapor, new AiOnerisi("Not", "", null, [4], null), gerektirmeGerekcesi: false).Tutarli);

        // Gerekçesi eksik yapay zekâ önerisi olduğu gibi kabul edilemez; dayanak ekranda tür adıyla gösterilir.
        var ai = new KaydedenAi(AnalizJson(
            new { action = "Genel tekrar yapılmalı", rationale = "", outcomeCode = "ÖÇ2", questionNumbers = Array.Empty<int>(), rateKind = "outcomeSuccess", citedRate = (decimal?)null, option = "", topic = "" },
            new { action = "3. sorudaki B çeldiricisi ele alınmalı", rationale = "", outcomeCode = "ÖÇ2", questionNumbers = new[] { 3 }, rateKind = "wrongOption", citedRate = (decimal?)60, option = "B", topic = "" }));
        await Raporlar(ai).AnalizUretAsync(_sinav.Id, default);
        var listeleme = await Iyilestirmeler.ListeleAsync(_sinav.Id, default);
        Assert.False(listeleme[0].Tutarli);
        await Assert.ThrowsAsync<HataliIstekHatasi>(() =>
            Iyilestirmeler.KararVerAsync(_sinav.Id, listeleme[0].Id, new IyilestirmeKararIstegi { Karar = "Accept" }, default));
        Assert.Equal((true, "wrongOption", "B", 60m), (listeleme[1].Tutarli, listeleme[1].OranCesiti, listeleme[1].OranAyrintisi, listeleme[1].TabanOrani!.Value));
        Assert.Equal("3. soruda B şıkkını seçen öğrenci", listeleme[1].OranDayanagi);
        Assert.Contains("rateKind", ai.Istekler.Single().JsonSemasi);
    }

    [Fact]
    public async Task Ogretmen_kabulEder_duzenlemeler_reddeder_ve_yazar_kendi_degerlendirme()
    {
        var ai = new KaydedenAi(AnalizJson(
            new { action = "Sayma konusu tekrar edilmeli", rationale = "ÖÇ2 %30", outcomeCode = "ÖÇ2", questionNumbers = new[] { 3, 4 }, citedRate = 30 },
            new { action = "Sayma için ek ödev", rationale = "", outcomeCode = "ÖÇ2", questionNumbers = new[] { 3 }, citedRate = 70 },
            new { action = "S4 gözden geçirilmeli", rationale = "", outcomeCode = "ÖÇ2", questionNumbers = new[] { 4 }, rateKind = "questionCorrect", citedRate = 20 }));
        await Raporlar(ai).AnalizUretAsync(_sinav.Id, default);

        var listeleme = await Iyilestirmeler.ListeleAsync(_sinav.Id, default);
        Assert.Equal(3, listeleme.Count);
        Assert.All(listeleme, a => Assert.Equal("Proposed", a.Durum));
        Assert.Equal([true, false, true], listeleme.Select(a => a.Tutarli));
        Assert.Equal(30m, listeleme[0].TabanOrani);

        await Iyilestirmeler.KararVerAsync(_sinav.Id, listeleme[0].Id, new IyilestirmeKararIstegi { Karar = "Accept", Not = "Haftaya tekrar" }, default);
        await Assert.ThrowsAsync<HataliIstekHatasi>(() =>
            Iyilestirmeler.KararVerAsync(_sinav.Id, listeleme[1].Id, new IyilestirmeKararIstegi { Karar = "Accept" }, default));
        var duzenlenen = await Iyilestirmeler.KararVerAsync(_sinav.Id, listeleme[1].Id,
            new IyilestirmeKararIstegi { Karar = "Edit", Metin = "Sayma için iki ek uygulama dersi" }, default);
        Assert.Equal(("Edited", "Sayma için ek ödev"), (duzenlenen.Durum, duzenlenen.AsilMetin));
        var reddedilen = await Iyilestirmeler.KararVerAsync(_sinav.Id, listeleme[2].Id, new IyilestirmeKararIstegi { Karar = "Reject" }, default);
        Assert.Equal("Reddedilen", reddedilen.Durum);
        Assert.NotNull(reddedilen.KararVeren);

        var kendi = await Iyilestirmeler.KendiEkleAsync(_sinav.Id, new KendiDegerlendirmeIstegi
            { Metin = "Önermelerde başarı yeterli", CiktiNumarasi = 1, SoruNumaralari = [1, 2] }, default);
        Assert.Equal(("OgretimElemani", "Own", 90m), (kendi.Kaynak, kendi.Durum, kendi.TabanOrani!.Value));
        await Assert.ThrowsAsync<HataliIstekHatasi>(() =>
            Iyilestirmeler.KendiEkleAsync(_sinav.Id, new KendiDegerlendirmeIstegi { Metin = "Olmayan çıktı", CiktiNumarasi = 7 }, default));

        // Yeni yorum üretmek karara bağlanmış önerileri silmez.
        await Raporlar(new KaydedenAi(AnalizJson())).AnalizUretAsync(_sinav.Id, default);
        Assert.Equal(4, (await Iyilestirmeler.ListeleAsync(_sinav.Id, default)).Count);

        _kurum.Olarak(_kurum.EeOgretmeni);
        await Assert.ThrowsAsync<BulunamadiHatasi>(() => Iyilestirmeler.ListeleAsync(_sinav.Id, default));
    }

    // ---------- 6.2 ----------

    private static string N(decimal v) => v.ToString("0.##", CultureInfo.GetCultureInfo("tr-TR"));

    [Fact]
    public async Task Excel_form_eslesmeler_ekran_degerler()
    {
        var raporlar = Raporlar();
        var rapor = await raporlar.KurAsync(_sinav.Id, default);
        var sayfa = await raporlar.PuanSayfasiKurAsync(_sinav.Id, default);
        var baytlar = new ClosedXmlExcelDisaAktarici().SinavAnalizi(new ExcelFormUstBilgisi("Test Üniversitesi"), rapor, sayfa);

        using var wb = new XLWorkbook(new MemoryStream(baytlar));
        var hucreler = wb.Worksheets.SelectMany(ws => ws.CellsUsed()).ToList();
        var numaralar = hucreler.Where(c => c.DataType == XLDataType.Number).Select(c => decimal.Round((decimal)c.GetDouble(), 2)).ToHashSet();
        var metinler = string.Join(" | ", hucreler.Select(c => c.GetFormattedString()));

        Assert.True(VarMi(rapor.Ozet.Ortalama), $"ortalama {rapor.Ozet.Ortalama}");
        Assert.True(VarMi(rapor.Ozet.StdSapmaDev), $"std {rapor.Ozet.StdSapmaDev}");
        foreach (var o in rapor.Ciktilar)
            Assert.True(VarMi(o.BasariOrani!.Value) || VarMi(o.BasariOrani.Value / 100), $"{o.Kod} {o.BasariOrani}");
        foreach (var q in rapor.Sorular)
            Assert.True(VarMi(q.DogruOran) || VarMi(q.DogruOran / 100), $"S{q.Numara} {q.DogruOran}");
        foreach (var s in sayfa.Ogrenciler)
            Assert.Contains(s.OgrenciNo, metinler);
        return;

        bool VarMi(decimal v) => numaralar.Contains(decimal.Round(v, 2)) || metinler.Contains(N(v));
    }

    [Fact]
    public async Task Pdf_rapor_eslesmeler_ekran_degerler()
    {
        var rapor = await Raporlar().KurAsync(_sinav.Id, default);
        var ciziciTuru = typeof(ClosedXmlExcelDisaAktarici).Assembly.GetType("Sds.Infrastructure.Reports.QuestPdfRaporCizicisi")!;
        var cizici = (IRaporPdfCizicisi)Activator.CreateInstance(ciziciTuru, nonPublic: true)!;

        using var pdf = PdfDocument.Open(cizici.Ciz(rapor));
        var metin = string.Join(" ", pdf.GetPages().Select(p => p.Text));

        Assert.Contains(N(rapor.Ozet.Ortalama), metin);
        Assert.Contains(N(rapor.Ozet.Medyan), metin);
        Assert.Contains($"%{N(rapor.Ozet.BasariOrani)}", metin);
        foreach (var o in rapor.Ciktilar)
            Assert.Contains($"%{N(o.BasariOrani!.Value)}", metin);
        foreach (var q in rapor.Sorular)
            Assert.Contains($"%{N(q.DogruOran)}", metin);
        Assert.Contains($"Güvenirlik ({rapor.Guvenirlik!.Yontem})", metin);
        Assert.Contains(N(rapor.Guvenirlik.Katsayi!.Value), metin);
        Assert.Contains($"Genel çıktı başarısı %{N(rapor.CiktiToplamlari!.GenelBasari!.Value)}", metin);
        Assert.DoesNotContain("203302000", metin); // toplu rapor: öğrenci kimliği yok
    }

    // ---------- 6.2 Rapor türleri × biçimler, üst bilgi ----------

    private static IRaporBelgeCizicisi BelgeCizicisi() => (IRaporBelgeCizicisi)Activator.CreateInstance(
        typeof(ClosedXmlExcelDisaAktarici).Assembly.GetType("Sds.Infrastructure.Reports.RaporBelgeCizicisi")!, nonPublic: true)!;

    /// <summary>Biçimin metinleri: PDF kelimeleri, Excel hücreleri, Word paragraf ve hücreleri.</summary>
    private static (HashSet<string> Hucreler, string Birlesik) Cikar(string bicim, byte[] baytlar)
    {
        var hucreler = new HashSet<string>();
        switch (bicim)
        {
            case "pdf":
                using (var pdf = PdfDocument.Open(baytlar))
                    foreach (var w in pdf.GetPages().SelectMany(pg => pg.GetWords()))
                        hucreler.Add(w.Text);
                break;
            case "excel":
                using (var wb = new XLWorkbook(new MemoryStream(baytlar)))
                    foreach (var c in wb.Worksheets.SelectMany(ws => ws.CellsUsed()))
                        hucreler.Add(c.GetFormattedString());
                break;
            default:
                using (var belge = DocumentFormat.OpenXml.Packaging.WordprocessingDocument.Open(new MemoryStream(baytlar), false))
                {
                    var govde = belge.MainDocumentPart!.Document.Body!;
                    foreach (var x in govde.Descendants<DocumentFormat.OpenXml.Wordprocessing.TableCell>())
                        hucreler.Add(x.InnerText);
                    foreach (var x in govde.Descendants<DocumentFormat.OpenXml.Wordprocessing.Paragraph>())
                        hucreler.Add(x.InnerText);
                }
                break;
        }
        return (hucreler, string.Join(" ", hucreler));
    }

    /// <summary>PDF'te hücre metni kelimelerine bölünür (satır kaydırma); Excel ve Word'de hücre aynen bulunmalı.</summary>
    private static void VarDogrula(string bicim, (HashSet<string> Hucreler, string Birlesik) metin, string value, string what)
    {
        if (bicim == "pdf")
        {
            var eksik = value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(t => !metin.Hucreler.Contains(t)).ToList();
            Assert.True(eksik.Count == 0, $"{what} [{bicim}]: '{value}' eksik kelimeler: {string.Join(", ", eksik)}");
        }
        else
            Assert.True(metin.Hucreler.Contains(value) || metin.Birlesik.Contains(value), $"{what} [{bicim}]: '{value}' yok");
    }

    private static void UstBilgiDogrula(string bicim, (HashSet<string> Hucreler, string Birlesik) metin, RaporUstBilgiDto ustBilgi, string what)
    {
        foreach (var (etiket, value) in ustBilgi.Alanlar)
        {
            VarDogrula(bicim, metin, etiket, $"{what} üst bilgi etiketi");
            VarDogrula(bicim, metin, value, $"{what} üst bilgi {etiket}");
        }
    }

    [Fact]
    public async Task Rapor_ustBilgi_var_yil_donem_bolum_ders_ogretimElemani_sinav_tur_ve_tarih()
    {
        var basliklar = new RaporUstBilgiServisi(_kurum.Db);
        var h = await basliklar.SinavAsync(_sinav.Id, default);
        Assert.Equal(("2026-2027", "Güz", "Bilgisayar", "Vize (Vize)", "Teknoloji"), (h.AkademikYil, h.Donem, h.Bolum, h.SinavTuru, h.Fakulte));
        Assert.Equal(_kurum.CsOgretmeni.TamAd, h.OgretimElemanlari);
        Assert.EndsWith(" - Ders", h.Ders);
        Assert.True((RaporBicimi.Simdi() - h.RaporTarihi).Duration() < TimeSpan.FromMinutes(1));
        Assert.Equal(["Akademik yıl", "Dönem", "Bölüm", "Ders", "Öğretim elemanı", "Sınav türü", "Rapor tarihi"], h.Alanlar.Select(f => f.Etiket));
        // Dönem raporu: dersin bütün sınav türleri.
        Assert.Equal("Vize", (await basliklar.DersAsync(_sinav.DersId, null, default)).SinavTuru);
        Assert.Throws<HataliIstekHatasi>(() => RaporDosyasi.Ciz(BelgeCizicisi(), new RaporBelgesi("T", "t", h, []), "html"));
    }

    [Fact]
    public async Task Her_rapor_tur_indirmeler_olarak_pdf_excel_kelime_ile_ustBilgi_ve_ekran_degerler()
    {
        var raporlar = Raporlar();
        var rapor = await raporlar.KurAsync(_sinav.Id, default);
        await Iyilestirmeler.KendiEkleAsync(_sinav.Id, new KendiDegerlendirmeIstegi { Metin = "Sayma için ek uygulama", CiktiNumarasi = 2, SoruNumaralari = [3] }, default);
        var basliklar = new RaporUstBilgiServisi(_kurum.Db);
        var sinavUstBilgisi = await basliklar.SinavAsync(_sinav.Id, default);
        var dersUstBilgisi = await basliklar.DersAsync(_sinav.DersId, null, default);
        var donemler = new DonemRaporServisi(_kurum.Db, _kurum.Kapsam, _kurum.Kurallar, raporlar);
        var donem = await donemler.KurAsync(_sinav.DersId, default);
        var belgeler = new List<RaporBelgesi>
        {
            RaporBelgeleri.OgrenciBasarimi(sinavUstBilgisi, rapor.Sinav, await raporlar.OgrenciAnaliziKurAsync(_sinav.Id, true, default)),
            RaporBelgeleri.DersCiktilari(dersUstBilgisi, donem),
            RaporBelgeleri.Donem(dersUstBilgisi, DonemRaporServisi.Anonimlestir(donem)),
            RaporBelgeleri.Iyilestirmeler(sinavUstBilgisi, rapor.Sinav, await Iyilestirmeler.ListeleAsync(_sinav.Id, default))
        };
        _kurum.Olarak(_kurum.CsBaskani);
        var kurum = new OrganizasyonRaporServisi(_kurum.Db, _kurum.Kurum, donemler);
        var bolum = await kurum.BolumAsync(null, null, default);
        belgeler.Add(RaporBelgeleri.Organizasyon(RaporUstBilgiServisi.Organizasyon(bolum), bolum));
        _kurum.Olarak(_kurum.TeknikDekani);
        var fakulte = await kurum.FakulteAsync(null, default);
        belgeler.Add(RaporBelgeleri.Organizasyon(RaporUstBilgiServisi.Organizasyon(fakulte), fakulte));
        Assert.Equal(("2026-2027", "Güz", "Bilgisayar"), (bolum.AkademikYil, bolum.Donem, bolum.Bolum));

        // Ekrandaki değerler belgede: öğrenci performansı (anonim), çıktılar, dönem özeti, önlem, bölüm satırı.
        var ogrenci = rapor.Sinav;
        Assert.Contains(belgeler[0].Bolumler[0].Tablo!.Satirlar, r => r[0] == "Ö-001");
        Assert.Equal(donem.Ciktilar.Select(o => RaporBicimi.Yuzde(o.BasariOrani)), belgeler[1].Bolumler[0].Tablo!.Satirlar.Select(r => r[3]));
        Assert.Equal(RaporBicimi.Yuzde(donem.Ozet.BasariOrani), belgeler[2].Bolumler[0].Tablo!.Satirlar[0][5]);
        Assert.Contains(belgeler[3].Bolumler[0].Tablo!.Satirlar, r => r[0] == "Sayma için ek uygulama" && r[4] == "Öğretim elemanı değerlendirmesi");
        Assert.Contains(belgeler[4].Bolumler.Last().Tablo!.Satirlar, r => r[0].StartsWith(donem.Ders.Kod));

        var cizici = BelgeCizicisi();
        foreach (var belge in belgeler)
            foreach (var bicim in new[] { "pdf", "excel", "word" })
            {
                var (baytlar, _, ad) = RaporDosyasi.Ciz(cizici, belge, bicim);
                Assert.EndsWith(bicim switch { "pdf" => ".pdf", "excel" => ".xlsx", _ => ".docx" }, ad);
                var metin = Cikar(bicim, baytlar);
                UstBilgiDogrula(bicim, metin, belge.UstBilgi, belge.Baslik);
                foreach (var kisim in belge.Bolumler)
                {
                    VarDogrula(bicim, metin, kisim.AltBaslik, belge.Baslik);
                    foreach (var hucre in kisim.Tablo?.Satirlar.SelectMany(r => r) ?? [])
                        VarDogrula(bicim, metin, hucre, $"{belge.Baslik} / {kisim.AltBaslik}");
                }
                Assert.DoesNotContain("203302000", metin.Birlesik); // toplu raporlar kimliksiz
            }
    }

    [Fact]
    public async Task Sinav_ve_donem_raporlar_tasi_the_ustBilgi_icinde_her_bicim()
    {
        var raporlar = Raporlar();
        var rapor = await raporlar.KurAsync(_sinav.Id, default);
        var basliklar = new RaporUstBilgiServisi(_kurum.Db);
        var h = await basliklar.SinavAsync(_sinav.Id, default);
        var derleme = typeof(ClosedXmlExcelDisaAktarici).Assembly;
        var pdf = (IRaporPdfCizicisi)Activator.CreateInstance(derleme.GetType("Sds.Infrastructure.Reports.QuestPdfRaporCizicisi")!, nonPublic: true)!;
        var kelime = new Sds.Infrastructure.Word.OpenXmlWordCizicisi();
        var excel = new ClosedXmlExcelDisaAktarici();
        UstBilgiDogrula("pdf", Cikar("pdf", pdf.Ciz(rapor, h)), h, "sınav PDF");
        UstBilgiDogrula("word", Cikar("word", kelime.SinavRaporu(rapor, [], h)), h, "sınav Word");
        UstBilgiDogrula("excel", Cikar("excel", excel.SinavAnalizi(new ExcelFormUstBilgisi("Ü", Rapor: h), rapor,
            await raporlar.PuanSayfasiKurAsync(_sinav.Id, default))), h, "sınav Excel");

        var donem = DonemRaporServisi.Anonimlestir(await new DonemRaporServisi(_kurum.Db, _kurum.Kapsam, _kurum.Kurallar, raporlar).KurAsync(_sinav.DersId, default));
        var th = await basliklar.DersAsync(_sinav.DersId, null, default);
        UstBilgiDogrula("word", Cikar("word", kelime.DonemRaporu(donem, th)), th, "dönem Word");
        UstBilgiDogrula("excel", Cikar("excel", excel.DonemAnalizi(new ExcelFormUstBilgisi("Ü", Rapor: th), donem)), th, "dönem Excel");
        UstBilgiDogrula("pdf", Cikar("pdf", RaporDosyasi.Ciz(BelgeCizicisi(), RaporBelgeleri.Donem(th, donem), "pdf").Baytlar), th, "dönem PDF");
    }
}
