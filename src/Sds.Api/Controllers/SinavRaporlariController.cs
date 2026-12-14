using Sds.Application.Audit;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Abstractions;
using Sds.Application.Reports;

namespace Sds.Api.Controllers;

/// <summary>Sınav analiz raporu. Okuma: sınavı görebilen herkes. Yapay zeka yorumu üretme: derse atanmış öğretim elemanı.</summary>
[ApiController]
[Route("api/exams/{sinavId:guid}/report")]
public class SinavRaporlariController(
    RaporServisi raporlar, IRaporPdfCizicisi pdf, IExcelDisaAktarici excel, IConfiguration ayar,
    Sds.Application.Improvements.IyilestirmeServisi iyilestirmeler, RaporUstBilgiServisi basliklar, IRaporBelgeCizicisi belgeler) : ControllerBase
{
    private const string ExcelTuru = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    [HttpGet]
    public async Task<ActionResult<SinavRaporDto>> Getir(Guid sinavId, CancellationToken ct) =>
        await raporlar.KurAsync(sinavId, ct);

    /// <summary>Öğrenci bazında çıktı başarısı ve yüksek/orta/düşük örnek kâğıtlar (5.2, 5.3). anonymize=true: kimlik gizli.</summary>
    [HttpGet("students")]
    public async Task<ActionResult<OgrenciAnalizDto>> Ogrenciler(Guid sinavId, bool anonimlestirme, CancellationToken ct) =>
        await raporlar.OgrenciAnaliziKurAsync(sinavId, anonimlestirme, ct);

    /// <summary>İyileştirme önerileri ve öğretim elemanının değerlendirmeleri (6.1); her öneri doğrulama sonucuyla.</summary>
    [HttpGet("improvements")]
    public async Task<ActionResult<List<Sds.Application.Improvements.IyilestirmeDto>>> Iyilestirmeler(Guid sinavId, CancellationToken ct) =>
        await iyilestirmeler.ListeleAsync(sinavId, ct);

    /// <summary>Öneriye karar: Accept, Edit (yeni metinle) ya da Reject.</summary>
    [HttpPost("improvements/{id:guid}/decision")]
    public async Task<ActionResult<Sds.Application.Improvements.IyilestirmeDto>> KararVer(Guid sinavId, Guid id,
        Sds.Application.Improvements.IyilestirmeKararIstegi istek, CancellationToken ct) =>
        await iyilestirmeler.KararVerAsync(sinavId, id, istek, ct);

    /// <summary>Öğretim elemanının kendi değerlendirmesi / önlemi.</summary>
    [HttpPost("improvements")]
    public async Task<ActionResult<Sds.Application.Improvements.IyilestirmeDto>> KendiEkle(Guid sinavId,
        Sds.Application.Improvements.KendiDegerlendirmeIstegi istek, CancellationToken ct) =>
        await iyilestirmeler.KendiEkleAsync(sinavId, istek, ct);

    /// <summary>Word raporu (7.1).</summary>
    [HttpGet("word")]
    public async Task<IActionResult> WordGetir(Guid sinavId, [FromServices] IWordRaporCizicisi kelime, CancellationToken ct)
    {
        var rapor = await raporlar.KurAsync(sinavId, ct);
        return File(kelime.SinavRaporu(rapor, await iyilestirmeler.ListeleAsync(sinavId, ct), await basliklar.SinavAsync(sinavId, ct)), "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            FormUstBilgisi.DosyaAdi($"{rapor.Sinav.DersKodu}-{rapor.Sinav.Ad}-rapor.docx"));
    }

    /// <summary>Bu sınavdaki soruların önceki kullanımları ve başarıları (7.4).</summary>
    [HttpGet("question-history")]
    public async Task<ActionResult<Dictionary<int, List<SoruKullanimDto>>>> SoruGecmisi(Guid sinavId,
        [FromServices] SoruBankaServisi banka, CancellationToken ct)
    {
        await raporlar.KurAsync(sinavId, ct); // görünürlük denetimi
        return await banka.SinavGecmisiAsync(sinavId, ct);
    }

    /// <summary>Grafikli PDF rapor.</summary>
    [HttpGet("pdf")]
    public async Task<IActionResult> PdfGetir(Guid sinavId, CancellationToken ct)
    {
        var rapor = await raporlar.KurAsync(sinavId, ct);
        var dosyaAdi = $"{rapor.Sinav.DersKodu}-{rapor.Sinav.Ad}-rapor.pdf";
        return File(pdf.Ciz(rapor, await basliklar.SinavAsync(sinavId, ct)), "application/pdf", string.Join("_", dosyaAdi.Split(Path.GetInvalidFileNameChars())));
    }

    /// <summary>Sınav Başarısı Analiz ve Değerlendirme Formu (Excel).</summary>
    [HttpGet("excel")]
    /// <param name="kimlikli">5.3 true: "Liste" sayfası öğrenci kimlikli (denetim kaydına geçer); varsayılan kimliksiz.</param>
    public async Task<IActionResult> ExcelGetir(Guid sinavId, [FromServices] DisaaktarmaDenetimi denetim, [FromQuery] bool kimlikli, CancellationToken ct)
    {
        var rapor = await raporlar.KurAsync(sinavId, ct);
        var sayfa = await raporlar.PuanSayfasiKurAsync(sinavId, !kimlikli, ct);
        if (kimlikli)
            await denetim.KimlikliAsync("Exam", sinavId, "sınav analiz formu (Excel)", ct);
        var baytlar = excel.SinavAnalizi(FormUstBilgisi.Kimden(ayar) with { Rapor = await basliklar.SinavAsync(sinavId, ct) }, rapor, sayfa);
        return File(baytlar, ExcelTuru, FormUstBilgisi.DosyaAdi($"{rapor.Sinav.DersKodu}-{rapor.Sinav.Ad}-analiz.xlsx"));
    }

    /// <summary>6.2 Öğrenci performansı raporu: format pdf, excel ya da word. identified=true kimlikli (kayda geçer).</summary>
    [HttpGet("students/file")]
    public async Task<IActionResult> OgrenciDosyasi(Guid sinavId, [FromQuery] string bicim, [FromQuery] bool kimlikli,
        [FromServices] DisaaktarmaDenetimi denetim, CancellationToken ct)
    {
        var rapor = await raporlar.KurAsync(sinavId, ct);
        var analiz = await raporlar.OgrenciAnaliziKurAsync(sinavId, !kimlikli, ct);
        // Biçim geçersizse dosya üretilmez ve kayıt yazılmaz.
        var dosya = BelgeDosyasi(RaporBelgeleri.OgrenciBasarimi(await basliklar.SinavAsync(sinavId, ct), rapor.Sinav, analiz), bicim);
        if (kimlikli)
            await denetim.KimlikliAsync("Exam", sinavId, $"öğrenci performansı raporu ({bicim})", ct);
        return dosya;
    }

    /// <summary>6.2 İyileştirme raporu: format pdf, excel ya da word.</summary>
    [HttpGet("improvements/file")]
    public async Task<IActionResult> IyilestirmeDosyasi(Guid sinavId, [FromQuery] string bicim, CancellationToken ct)
    {
        var rapor = await raporlar.KurAsync(sinavId, ct);
        return BelgeDosyasi(RaporBelgeleri.Iyilestirmeler(await basliklar.SinavAsync(sinavId, ct), rapor.Sinav, await iyilestirmeler.ListeleAsync(sinavId, ct)), bicim);
    }

    private FileContentResult BelgeDosyasi(RaporBelgesi belge, string bicim)
    {
        var (baytlar, tur, ad) = RaporDosyasi.Ciz(belgeler, belge, bicim);
        return File(baytlar, tur, ad);
    }

    /// <summary>5.3 Bir öğrencinin çıktı başarısı (sonuç ayrıntısı için).</summary>
    [HttpGet("students/{sonucId:guid}/outcomes")]
    public async Task<ActionResult<List<OgrenciCiktiDto>>> OgrenciCiktilari(Guid sinavId, Guid sonucId, CancellationToken ct) =>
        await raporlar.OgrenciCiktilariAsync(sinavId, sonucId, ct);

    /// <summary>İstatistiklerden yapay zeka yorumu üretir ve saklar; güncel raporu döner.</summary>
    /// <summary>§10 Sınavın genel değerlendirmesi (öğretim elemanının metni; boş metin kaldırır).</summary>
    [HttpPut("evaluation")]
    public async Task<ActionResult<SinavRaporDto>> GenelDegerlendirme(Guid sinavId, GenelDegerlendirmeIstegi istek, CancellationToken ct) =>
        await raporlar.GenelDegerlendirmeKaydetAsync(sinavId, istek.Metin, ct);

    [HttpPost("analysis")]
    public async Task<ActionResult<SinavRaporDto>> AnalizUret(Guid sinavId, CancellationToken ct) =>
        await raporlar.AnalizUretAsync(sinavId, ct);
}
