using System.Globalization;
using ClosedXML.Excel;
using Sds.Application.Abstractions;
using Sds.Application.Exams;
using Sds.Application.Grading;
using Sds.Application.Reports;

namespace Sds.Infrastructure.Spreadsheets;

/// <summary>Excel çıktıları (ClosedXML). Sınav analiz formu kurumun kâğıt formunun düzenini izler.</summary>
public sealed class ClosedXmlExcelDisaAktarici : IExcelDisaAktarici
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly XLColor UstBilgiDoldurmasi = XLColor.FromHtml("#7f7f7f");
    private static readonly XLColor InceDoldurma = XLColor.FromHtml("#f2f2f2");
    private const string Yazitipi = "Cambria";

    public byte[] SinavPuanlari(SinavDto sinav, List<SinavSonucDto> sonuclar)
    {
        using var calismaKitabi = new XLWorkbook();
        var ws = calismaKitabi.AddWorksheet("SinavSonuclari");
        string[] basliklar = ["OGRENCINO", "ADSOYAD", "SINAVNOTU", "HAMPUAN", "EKPUAN", "HARFNOTU", "DURUM"];
        for (var i = 0; i < basliklar.Length; i++)
            ws.Cell(1, i + 1).Value = basliklar[i];
        ws.Row(1).Style.Font.Bold = true;

        var satir = 2;
        foreach (var r in sonuclar.OrderBy(r => r.OgrenciNo))
        {
            ws.Cell(satir, 1).SetValue(r.OgrenciNo).Style.NumberFormat.Format = "@";
            ws.Cell(satir, 2).Value = r.OgrenciAdi;
            var var = r.Katilim == "Katildi";
            if (var && r.FinalPuani is { } final) ws.Cell(satir, 3).Value = final;
            if (var && r.HamPuan is { } ham) ws.Cell(satir, 4).Value = ham;
            if (r.DuzeltmeToplami != 0) ws.Cell(satir, 5).Value = r.DuzeltmeToplami;
            ws.Cell(satir, 6).Value = r.Harf ?? "";
            ws.Cell(satir, 7).Value = var ? (r.HamPuan is null ? "Puanlanmadı" : "Girdi") : "Girmedi";
            satir++;
        }
        ws.Columns().AdjustToContents();
        ws.SheetView.FreezeRows(1);
        return Kaydet(calismaKitabi);
    }

    public byte[] SinavAnalizi(ExcelFormUstBilgisi ustBilgi, SinavRaporDto rapor, SinavPuanSayfaDto sayfa)
    {
        using var calismaKitabi = new XLWorkbook();
        calismaKitabi.Style.Font.FontName = Yazitipi;
        var bilgi = rapor.Sinav;
        var baslik = $"{bilgi.DersAdi} DERSİ – {bilgi.Ad}";

        // ---------- Analiz ----------
        var ws = calismaKitabi.AddWorksheet("Analiz");
        var sonSutun = 8;
        var satir = FormUstBilgisi(ws, ustBilgi, bilgi.BolumAdi, baslik, "SINAV BAŞARISI ANALİZ VE DEĞERLENDİRME FORMU", sonSutun) + 1;

        satir = Kisim(ws, satir, "GENEL BİLGİLER", sonSutun);
        var s = rapor.Ozet;
        (string, object)[] genel =
        [
            .. (ustBilgi.Rapor is { } rh ? rh.Alanlar.Select(f => (f.Etiket, (object)f.Deger))
                : [("Ders", $"{bilgi.DersKodu} – {bilgi.DersAdi}"), ("Akademik yıl", bilgi.AkademikYil ?? "")]),
            ("Sınav", $"{bilgi.Ad} ({SinavTuru(bilgi.Tur)})"), ("Sınav biçimi", Bicim(bilgi.Bicim)),
            ("Sınav tarihi", bilgi.SinavTarihi.ToString("dd.MM.yyyy", Tr)), ("Soru sayısı", bilgi.SoruSayisi),
            ("Toplam puan", bilgi.EnFazlaPuan), ("Sınava giren", bilgi.OgrenciSayisi), ("Sınava girmeyen", bilgi.DevamsizSayi),
            ("Ortalama", s.Ortalama), ("Medyan", s.Medyan), ("Standart sapma", s.StdSapmaDev), ("En düşük / en yüksek", $"{s.EnAz:0.##} / {s.EnFazla:0.##}"),
            ($"Başarı oranı (≥ {s.GecmeEsigi:0.##})", s.BasariOrani / 100)
        ];
        foreach (var (etiket, value) in genel)
        {
            ws.Cell(satir, 1).Value = etiket;
            ws.Range(satir, 1, satir, 3).Merge().Style.Font.Bold = true;
            var hucre = ws.Cell(satir, 4);
            DegerAyarla(hucre, value);
            if (etiket.StartsWith("Başarı oranı")) hucre.Style.NumberFormat.Format = "0.0%";
            ws.Range(satir, 4, satir, sonSutun).Merge().Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
            satir++;
        }
        Kenarlik(ws.Range(satir - genel.Length, 1, satir - 1, sonSutun));

        satir = Kisim(ws, satir + 1, "SORU ANALİZİ", sonSutun);
        string[] qBasliklari = ["Soru", "Puan", "Doğru %", "Yanlış %", "Boş %", "Ayırt edicilik", "En çok seçilen yanlış", "Öğrenme çıktıları", "Güçlük (p)"];
        satir = TabloUstBilgisi(ws, satir, qBasliklari);
        var qBaslangic = satir;
        foreach (var q in rapor.Sorular)
        {
            ws.Cell(satir, 1).Value = q.Numara;
            ws.Cell(satir, 2).Value = q.EnYuksekPuan;
            if (q.Iptal)
            {
                ws.Cell(satir, 3).Value = "İptal";
                ws.Range(satir, 3, satir, 7).Merge();
            }
            else
            {
                ws.Cell(satir, 3).Value = q.DogruOran / 100;
                ws.Cell(satir, 4).Value = q.YanlisOran / 100;
                ws.Cell(satir, 5).Value = q.BosOran / 100;
                ws.Range(satir, 3, satir, 5).Style.NumberFormat.Format = "0.0%";
                if (q.AyirtEdicilik is { } d) ws.Cell(satir, 6).Value = d; else ws.Cell(satir, 6).Value = q.AyirtEdicilikDuzeyi;
                if (q.Gucluk is { } p) ws.Cell(satir, 9).Value = p; else ws.Cell(satir, 9).Value = q.GuclukDuzeyi;
                ws.Cell(satir, 7).Value = q.EnCokOrtakYanlisSecenek is { } w ? $"{w} (%{q.EnCokOrtakYanlisOran:0.#})" : "";
            }
            ws.Cell(satir, 8).Value = string.Join(", ", q.CiktiKodlari);
            satir++;
        }
        if (satir > qBaslangic) Kenarlik(ws.Range(qBaslangic, 1, satir - 1, qBasliklari.Length));

        if (rapor.HarfDagilimi is { Count: > 0 } harfler)
        {
            satir = Kisim(ws, satir + 1, "HARF NOTU DAĞILIMI", sonSutun);
            satir = TabloUstBilgisi(ws, satir, ["Harf", "Öğrenci", "Oran"]);
            var lBaslangic = satir;
            var toplam = Math.Max(1, harfler.Sum(l => l.Sayi));
            foreach (var l in harfler)
            {
                ws.Cell(satir, 1).Value = l.Harf;
                ws.Cell(satir, 2).Value = l.Sayi;
                ws.Cell(satir, 3).Value = (double)l.Sayi / toplam;
                ws.Cell(satir, 3).Style.NumberFormat.Format = "0.0%";
                satir++;
            }
            Kenarlik(ws.Range(lBaslangic, 1, satir - 1, 3));
        }
        if (rapor.Uyarilar.Count > 0)
        {
            satir = Kisim(ws, satir + 1, "NOTLAR", sonSutun);
            foreach (var w in rapor.Uyarilar)
            {
                ws.Cell(satir, 1).Value = w;
                ws.Range(satir, 1, satir, sonSutun).Merge().Style.Alignment.WrapText = true;
                ws.Row(satir).Height = 30;
                satir++;
            }
        }
        ws.Column(1).Width = 8; ws.Column(2).Width = 9; ws.Column(3).Width = 10;
        for (var c = 4; c <= 7; c++) ws.Column(c).Width = 13;
        ws.Column(8).Width = 30;

        // ---------- Liste ----------
        var listeleme = calismaKitabi.AddWorksheet("Liste");
        var qSayisi = sayfa.SoruNumaralari.Count;
        var listelemeSon = Math.Max(4 + qSayisi, 8);
        var listelemeSatiri = FormUstBilgisi(listeleme, ustBilgi, bilgi.BolumAdi, baslik, "SINAV BAŞARISI ANALİZ VE DEĞERLENDİRME FORMU", listelemeSon) + 2;

        listeleme.Cell(listelemeSatiri, 1).Value = "SORULARA GÖRE ORT. PUANLAR";
        listeleme.Range(listelemeSatiri, 1, listelemeSatiri, 3).Merge();
        var ortalamaSatiri = listeleme.Range(listelemeSatiri, 1, listelemeSatiri, 4 + qSayisi);
        ortalamaSatiri.Style.Fill.BackgroundColor = UstBilgiDoldurmasi;
        ortalamaSatiri.Style.Font.FontColor = XLColor.White;
        ortalamaSatiri.Style.Font.Bold = true;
        if (sayfa.Ogrenciler.Count > 0)
        {
            listeleme.Cell(listelemeSatiri, 4).Value = decimal.Round(sayfa.Ogrenciler.Average(st => st.Puan), 2);
            for (var i = 0; i < qSayisi; i++)
            {
                var degerler = sayfa.Ogrenciler.Select(st => st.SoruPuanlari[i]).Where(v => v is not null).Select(v => v!.Value).ToList();
                if (degerler.Count > 0) listeleme.Cell(listelemeSatiri, 5 + i).Value = decimal.Round(degerler.Average(), 2);
            }
        }
        listeleme.Range(listelemeSatiri, 4, listelemeSatiri, 4 + qSayisi).Style.NumberFormat.Format = "0.00";
        listelemeSatiri += 2;

        string[] listelemeBasliklari = ["SN", "ÖĞR. NO", "ÖĞRENCİ ADI SOYADI", "PUAN", .. sayfa.SoruNumaralari.Select(n => $"S{n}")];
        listelemeSatiri = TabloUstBilgisi(listeleme, listelemeSatiri, listelemeBasliklari);
        var ilkVeri = listelemeSatiri;
        var sn = 1;
        foreach (var st in sayfa.Ogrenciler)
        {
            listeleme.Cell(listelemeSatiri, 1).Value = sn++;
            listeleme.Cell(listelemeSatiri, 2).SetValue(st.OgrenciNo).Style.NumberFormat.Format = "@";
            listeleme.Cell(listelemeSatiri, 3).Value = st.TamAd;
            listeleme.Cell(listelemeSatiri, 4).Value = st.Puan;
            listeleme.Cell(listelemeSatiri, 4).Style.Font.Bold = true;
            for (var i = 0; i < qSayisi; i++)
                if (st.SoruPuanlari[i] is { } v) listeleme.Cell(listelemeSatiri, 5 + i).Value = v;
            if (sn % 2 == 1) listeleme.Range(listelemeSatiri, 1, listelemeSatiri, 4 + qSayisi).Style.Fill.BackgroundColor = InceDoldurma;
            listelemeSatiri++;
        }
        if (listelemeSatiri > ilkVeri)
        {
            Kenarlik(listeleme.Range(ilkVeri, 1, listelemeSatiri - 1, 4 + qSayisi));
            listeleme.Range(ilkVeri, 5, listelemeSatiri - 1, 4 + qSayisi).Style.Font.Italic = true;
            listeleme.Range(ilkVeri, 4, listelemeSatiri - 1, 4 + qSayisi).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }
        listeleme.Column(1).Width = 5; listeleme.Column(2).Width = 12; listeleme.Column(3).Width = 30; listeleme.Column(4).Width = 8;
        for (var c = 5; c <= 4 + qSayisi; c++) listeleme.Column(c).Width = 5.5;
        listeleme.SheetView.FreezeRows(ilkVeri - 1);
        listeleme.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        listeleme.PageSetup.FitToPages(1, 0);

        // ---------- Öğrenme çıktıları ----------
        var oc = calismaKitabi.AddWorksheet("ÖÇ Analizi");
        var ocSatiri = FormUstBilgisi(oc, ustBilgi, bilgi.BolumAdi, baslik, "ÖĞRENME ÇIKTILARI BAŞARI ANALİZİ", 7) + 1;
        ocSatiri = TabloUstBilgisi(oc, ocSatiri, ["Kod", "Öğrenme çıktısı", "Sorular", "Başarı %",
            $"%{rapor.Ciktilar.FirstOrDefault()?.Esik ?? 50:0.##} altı öğrenci", "Düzey", "Öğrenci"]);
        var ocBaslangic = ocSatiri;
        foreach (var o in rapor.Ciktilar)
        {
            oc.Cell(ocSatiri, 1).Value = o.Kod;
            oc.Cell(ocSatiri, 2).Value = o.Aciklama;
            oc.Cell(ocSatiri, 2).Style.Alignment.WrapText = true;
            oc.Cell(ocSatiri, 3).Value = string.Join(", ", o.SoruNumaralari);
            if (o.BasariOrani is { } sr) oc.Cell(ocSatiri, 4).Value = sr / 100;
            if (o.EsikOraniAltindaOgrenciler is { } br) oc.Cell(ocSatiri, 5).Value = br / 100;
            oc.Range(ocSatiri, 4, ocSatiri, 5).Style.NumberFormat.Format = "0.0%";
            oc.Cell(ocSatiri, 6).Value = o.Duzey;
            if (o.OgrenciSayisi > 0) oc.Cell(ocSatiri, 7).Value = o.OgrenciSayisi;
            ocSatiri++;
        }
        if (ocSatiri > ocBaslangic) Kenarlik(oc.Range(ocBaslangic, 1, ocSatiri - 1, 7));
        oc.Column(1).Width = 7; oc.Column(2).Width = 60; oc.Column(3).Width = 18;
        oc.Column(4).Width = 11; oc.Column(5).Width = 16; oc.Column(6).Width = 12;

        var degerlendirme = rapor.GenelDegerlendirme is { } gd
            ? ("SINAVIN GENEL DEĞERLENDİRMESİ", gd.Metin.Split('\n').Where(x => x.Trim().Length > 0).ToArray())
            : rapor.AiAnalizi is { } ai
                ? ("YAPAY ZEKA DEĞERLENDİRMESİ", new[] { ai.Ozet }.Concat(ai.Bulgular.Select(f => $"• {f.Baslik}: {f.Ayrinti}"))
                    .Concat(ai.Tavsiyeler.Select(r => $"→ {r}")).ToArray())
                : (null, []);
        if (degerlendirme.Item1 is { } degerlendirmeBasligi)
        {
            ocSatiri = Kisim(oc, ocSatiri + 1, degerlendirmeBasligi, 6);
            foreach (var dize in degerlendirme.Item2)
            {
                oc.Cell(ocSatiri, 1).Value = dize;
                oc.Range(ocSatiri, 1, ocSatiri, 6).Merge().Style.Alignment.WrapText = true;
                oc.Row(ocSatiri).Height = Math.Max(15, Math.Ceiling(dize.Length / 110.0) * 15);
                ocSatiri++;
            }
        }
        return Kaydet(calismaKitabi);
    }

    public byte[] DonemAnalizi(ExcelFormUstBilgisi ustBilgi, DonemRaporDto rapor)
    {
        using var calismaKitabi = new XLWorkbook();
        var c = rapor.Ders;
        var sm = rapor.Ozet;

        var ozet = calismaKitabi.AddWorksheet("Kurs Özeti");
        var satir = FormUstBilgisi(ozet, ustBilgi, c.BolumAdi, $"{c.Ad} DERSİ", "DÖNEM BAŞARI ANALİZİ", 4) + 1;
        (string, object)[] ogeler =
        [
            // 6.2 Üst bilgi verilmişse aynı alanlar aynı sırayla (yıl, dönem, bölüm, ders, öğretim elemanı, sınav türü, tarih).
            .. (ustBilgi.Rapor is { } rh ? rh.Alanlar.Select(f => (f.Etiket, (object)f.Deger))
                : [("Ders kodu", c.Kod), ("Ders adı", c.Ad), ("Akademik yıl", c.AkademikYil), ("Dönem", Donem(c.Donem)), ("Bölüm", c.BolumAdi)]),
            ("Değerlendirme planı", c.Plan is { Count: > 0 } ? string.Join(" · ", c.Plan.Select(p => $"{PlanAdi(p.Tur)} %{p.Agirlik}")) : $"Vize %{c.VizeAgirligi} · Final %{c.FinalAgirligi}"),
            ("Toplam öğrenci", sm.OgrenciSayisi), ("Ağırlıklı ortalama", sm.AgirlikliOrtalama), ("Medyan", sm.AgirlikliMedyan),
            ("Standart sapma", sm.AgirlikliStdSapmaDev), ("En düşük / en yüksek", $"{sm.AgirlikliEnAz:0.##} / {sm.AgirlikliEnFazla:0.##}"),
            ("Başarılı", sm.GecenSayi), ("Başarısız", sm.BasarisizSayi), ("Başarı oranı", sm.BasariOrani / 100)
        ];
        var baslangic = satir;
        foreach (var (etiket, value) in ogeler)
        {
            ozet.Cell(satir, 1).Value = etiket;
            ozet.Cell(satir, 1).Style.Font.Bold = true;
            DegerAyarla(ozet.Cell(satir, 2), value);
            if (etiket == "Başarı oranı") ozet.Cell(satir, 2).Style.NumberFormat.Format = "0.0%";
            ozet.Cell(satir, 2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
            satir++;
        }
        Kenarlik(ozet.Range(baslangic, 1, satir - 1, 2));
        satir = TabloUstBilgisi(ozet, satir + 1, ["Harf notu", "Öğrenci"]);
        baslangic = satir;
        foreach (var l in rapor.HarfDagilimi)
        {
            ozet.Cell(satir, 1).Value = l.Harf;
            ozet.Cell(satir, 2).Value = l.Sayi;
            satir++;
        }
        Kenarlik(ozet.Range(baslangic, 1, satir - 1, 2));
        ozet.Column(1).Width = 24; ozet.Column(2).Width = 40; ozet.Column(3).Width = 12; ozet.Column(4).Width = 12;

        var ogrenciler = calismaKitabi.AddWorksheet("Öğrenci Puanları");
        string[] basliklar = ["Öğrenci No", "Ad Soyad", "Vize (Puan)", "Vize (Harf)", "Final (Puan)", "Final (Harf)",
            "Bütünleme (Puan)", "Bütünleme (Harf)", "Ağırlıklı Not", "Harf Notu", "Durum", "Not"];
        TabloUstBilgisi(ogrenciler, 1, basliklar);
        satir = 2;
        foreach (var s in rapor.Ogrenciler)
        {
            ogrenciler.Cell(satir, 1).SetValue(s.OgrenciNo).Style.NumberFormat.Format = "@";
            ogrenciler.Cell(satir, 2).Value = s.TamAd;
            if (s.Vize is { } m) ogrenciler.Cell(satir, 3).Value = m;
            ogrenciler.Cell(satir, 4).Value = s.VizeHarfi ?? (s.Vize is null ? "G" : "");
            if (s.Final is { } f) ogrenciler.Cell(satir, 5).Value = f;
            ogrenciler.Cell(satir, 6).Value = s.FinalHarfi ?? "";
            if (s.Butunleme is { } k) ogrenciler.Cell(satir, 7).Value = k;
            ogrenciler.Cell(satir, 8).Value = s.ButunlemeHarfi ?? "";
            ogrenciler.Cell(satir, 9).Value = s.Agirlikli;
            ogrenciler.Cell(satir, 10).Value = s.Harf;
            ogrenciler.Cell(satir, 11).Value = s.Gecen ? "Başarılı" : "Başarısız";
            ogrenciler.Cell(satir, 12).Value = s.Not ?? "";
            satir++;
        }
        ogrenciler.Columns().AdjustToContents();
        ogrenciler.SheetView.FreezeRows(1);

        var sinavlar = calismaKitabi.AddWorksheet("Sınav İstatistikleri");
        TabloUstBilgisi(sinavlar, 1, ["Sınav Türü", "Max Puan", "Öğrenci", "Girmeyen", "Ortalama", "Min", "Max", "Medyan", "Std Sapma", "Geçme Oranı (%)"]);
        satir = 2;
        foreach (var e in rapor.Sinavlar)
        {
            sinavlar.Cell(satir, 1).Value = SinavTuru(e.Tur);
            sinavlar.Cell(satir, 2).Value = e.EnFazlaPuan;
            sinavlar.Cell(satir, 3).Value = e.OgrenciSayisi;
            sinavlar.Cell(satir, 4).Value = e.DevamsizSayi;
            sinavlar.Cell(satir, 5).Value = e.Ortalama;
            sinavlar.Cell(satir, 6).Value = e.EnAz;
            sinavlar.Cell(satir, 7).Value = e.EnFazla;
            sinavlar.Cell(satir, 8).Value = e.Medyan;
            sinavlar.Cell(satir, 9).Value = e.StdSapmaDev;
            sinavlar.Cell(satir, 10).Value = e.GecmeOrani;
            satir++;
        }
        sinavlar.Columns().AdjustToContents();

        var ciktilar = calismaKitabi.AddWorksheet("Öğrenme Çıktıları");
        TabloUstBilgisi(ciktilar, 1, ["Sınav Türü", "Kod", "Öğrenme Çıktısı", "Başarı Oranı (%)", "Düzey"]);
        satir = 2;
        foreach (var o in rapor.Ciktilar)
        {
            ciktilar.Cell(satir, 1).Value = SinavTuru(o.SinavTuru);
            ciktilar.Cell(satir, 2).Value = o.Kod;
            ciktilar.Cell(satir, 3).Value = o.Aciklama;
            if (o.BasariOrani is { } sr) ciktilar.Cell(satir, 4).Value = sr;
            ciktilar.Cell(satir, 5).Value = o.Duzey;
            satir++;
        }
        ciktilar.Column(1).Width = 12; ciktilar.Column(2).Width = 7; ciktilar.Column(3).Width = 80;
        ciktilar.Column(4).Width = 16; ciktilar.Column(5).Width = 12;
        return Kaydet(calismaKitabi);
    }

    // ---------- Yardımcılar ----------

    /// <summary>T.C. / kurum / bölüm / ders / form adı başlığı, solda logo, sağda doküman bilgileri. Son satırı döner.</summary>
    private static int FormUstBilgisi(IXLWorksheet ws, ExcelFormUstBilgisi ustBilgi, string? bolum, string ders, string form, int sonSutun)
    {
        var belgeKutusuVarMi = ustBilgi.BelgeNo is not null && sonSutun >= 7;
        var metinSon = belgeKutusuVarMi ? sonSutun - 2 : sonSutun;
        string[] dizeler = ["T.C.", ustBilgi.Organizasyon.ToUpper(Tr), (bolum ?? "").ToUpper(Tr) + " BÖLÜMÜ", ders.ToUpper(Tr), form];
        for (var i = 0; i < dizeler.Length; i++)
        {
            var hucre = ws.Cell(i + 1, 3);
            hucre.Value = dizeler[i];
            var aralik = ws.Range(i + 1, 3, i + 1, Math.Max(3, metinSon));
            aralik.Merge();
            aralik.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            aralik.Style.Font.Bold = true;
            aralik.Style.Font.FontSize = i == dizeler.Length - 1 ? 12 : 11;
        }

        if (ustBilgi.Logo is { Length: > 0 } logo)
        {
            try
            {
                ws.AddPicture(new MemoryStream(logo)).MoveTo(ws.Cell(1, 1), 4, 2).WithSize(70, 70);
            }
            catch (ArgumentException)
            {
                // Logo okunamazsa form logosuz üretilir.
            }
        }

        if (belgeKutusuVarMi)
        {
            (string, string?)[] belge = [("Doküman No:", ustBilgi.BelgeNo), ("Revizyon Tarihi:", ustBilgi.RevizyonTarihi),
                ("Revizyon No:", ustBilgi.RevizyonNo), ("Sayfa No:", "")];
            for (var i = 0; i < belge.Length; i++)
            {
                ws.Cell(i + 2, sonSutun - 1).Value = belge[i].Item1;
                ws.Cell(i + 2, sonSutun).Value = belge[i].Item2 ?? "";
            }
            var kutu = ws.Range(2, sonSutun - 1, 5, sonSutun);
            kutu.Style.Font.FontSize = 9;
            Kenarlik(kutu);
        }

        var dize = ws.Range(6, 1, 6, sonSutun);
        dize.Style.Border.BottomBorder = XLBorderStyleValues.Medium;
        return 6;
    }

    private static int Kisim(IXLWorksheet ws, int satir, string baslik, int sonSutun)
    {
        ws.Cell(satir, 1).Value = baslik;
        var aralik = ws.Range(satir, 1, satir, sonSutun);
        aralik.Merge();
        aralik.Style.Fill.BackgroundColor = UstBilgiDoldurmasi;
        aralik.Style.Font.FontColor = XLColor.White;
        aralik.Style.Font.Bold = true;
        return satir + 1;
    }

    private static int TabloUstBilgisi(IXLWorksheet ws, int satir, IReadOnlyList<string> basliklar)
    {
        for (var i = 0; i < basliklar.Count; i++)
            ws.Cell(satir, i + 1).Value = basliklar[i];
        var aralik = ws.Range(satir, 1, satir, basliklar.Count);
        aralik.Style.Fill.BackgroundColor = UstBilgiDoldurmasi;
        aralik.Style.Font.FontColor = XLColor.White;
        aralik.Style.Font.Bold = true;
        aralik.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        aralik.Style.Alignment.WrapText = true;
        Kenarlik(aralik);
        return satir + 1;
    }

    private static void Kenarlik(IXLRange aralik)
    {
        aralik.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        aralik.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
    }

    private static void DegerAyarla(IXLCell hucre, object value)
    {
        switch (value)
        {
            case decimal d: hucre.Value = d; break;
            case int i: hucre.Value = i; break;
            default: hucre.Value = value.ToString(); break;
        }
    }

    private static byte[] Kaydet(XLWorkbook calismaKitabi)
    {
        using var akis = new MemoryStream();
        calismaKitabi.SaveAs(akis);
        return akis.ToArray();
    }

    private static string SinavTuru(string tur) => tur switch
    {
        "Vize" => "Vize", "Final" => "Final", "Butunleme" => "Bütünleme", _ => tur
    };

    private static string Bicim(string bicim) => bicim == "AcikBiten" ? "Açık Uçlu" : "Çoktan Seçmeli";

    private static string Donem(string donem) => donem switch
    {
        "Guz" => "Güz", "Bahar" => "Bahar", "Yaz" => "Yaz", _ => donem
    };

    private static string PlanAdi(string tur) => tur switch
    {
        "Vize" => "Vize", "Final" => "Final", "Proje" => "Proje", "Odev" => "Ödev",
        "Uygulama" => "Uygulama", "KisaSinav" => "Kısa Sınav", _ => tur
    };
}
