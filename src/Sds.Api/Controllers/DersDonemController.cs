using Sds.Application.Audit;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Abstractions;
using Sds.Application.Courses;
using Sds.Application.Reports;

namespace Sds.Api.Controllers;

/// <summary>Dönem değerlendirmesi (vize + final/bütünleme) ve ağırlıklar. Okuma: dersi görebilen herkes.</summary>
[ApiController]
[Route("api/courses/{dersId:guid}")]
public class DersDonemController(DonemRaporServisi donemler, DersServisi dersler, IExcelDisaAktarici excel, IConfiguration ayar,
    DonemKarsilastirmaServisi karsilastirma, RaporUstBilgiServisi basliklar, IRaporBelgeCizicisi belgeler)
    : ControllerBase
{
    /// <summary>Önceki dönemlerle karşılaştırma (5.4): aynı bölümde aynı kodlu dersin dönemleri.</summary>
    [HttpGet("term-comparison")]
    public async Task<ActionResult<DonemKarsilastirmaDto>> Karsilastir(Guid dersId, [FromQuery] Guid? donemId, CancellationToken ct) =>
        await karsilastirma.KarsilastirAsync(dersId, ct, donemId);

    /// <summary>
    /// MÜDEK örnek kâğıtları (§6): her sınavın yüksek, orta ve düşük başarı gruplarından istenen sayıda öğrencinin kâğıdı
    /// (öğrenci kimliğiyle, soru bazında cevap, puan ve doğru/yanlış). Sayılar 0–20, varsayılan 1.
    /// </summary>
    [HttpGet("mudek-samples")]
    public async Task<ActionResult<MudekOrnekleriDto>> MudekOrnekleri(Guid dersId, [FromServices] MudekOrnekServisi ornekler, CancellationToken ct,
        [FromQuery] int yuksek = 1, [FromQuery] int orta = 1, [FromQuery] int dusuk = 1) =>
        await ornekler.DersAsync(dersId, ct, yuksek, orta, dusuk);

    private async Task<DonemRaporDto> IndirmeIcinAsync(Guid dersId, bool kimlikli, DisaaktarmaDenetimi denetim, string what, CancellationToken ct)
    {
        var rapor = await donemler.KurAsync(dersId, ct);
        if (!kimlikli)
            return DonemRaporServisi.Anonimlestir(rapor);
        await denetim.KimlikliAsync("Course", dersId, what, ct);
        return rapor;
    }

    /// <summary>Dönem raporu Word (7.1).</summary>
    [HttpGet("term-report/word")]
    /// <param name="kimlikli">5.3 true: öğrenci kimlikli (denetim kaydına geçer); varsayılan kimliksiz.</param>
    public async Task<IActionResult> WordGetir(Guid dersId, [FromServices] IWordRaporCizicisi kelime, [FromServices] DisaaktarmaDenetimi denetim,
        [FromQuery] bool kimlikli, CancellationToken ct)
    {
        var rapor = await IndirmeIcinAsync(dersId, kimlikli, denetim, "dönem raporu (Word)", ct);
        return File(kelime.DonemRaporu(rapor, await basliklar.DersAsync(dersId, null, ct)), "application/vnd.openxmlformats-officedocument.wordprocessingml.document", FormUstBilgisi.DosyaAdi($"{rapor.Ders.Kod}_Donem_Raporu.docx"));
    }

    /// <summary>6.2 Dönem raporu PDF.</summary>
    /// <param name="kimlikli">5.3 true: öğrenci kimlikli (denetim kaydına geçer); varsayılan kimliksiz.</param>
    [HttpGet("term-report/pdf")]
    public async Task<IActionResult> PdfGetir(Guid dersId, [FromServices] DisaaktarmaDenetimi denetim, [FromQuery] bool kimlikli, CancellationToken ct)
    {
        var rapor = await IndirmeIcinAsync(dersId, kimlikli, denetim, "dönem raporu (PDF)", ct);
        return BelgeDosyasi(RaporBelgeleri.Donem(await basliklar.DersAsync(dersId, null, ct), rapor), "pdf");
    }

    /// <summary>6.2 Ders öğrenme çıktısı raporu: format pdf, excel ya da word.</summary>
    [HttpGet("outcomes-report")]
    public async Task<IActionResult> CiktilarRaporu(Guid dersId, [FromQuery] string bicim, CancellationToken ct)
    {
        var rapor = await donemler.KurAsync(dersId, ct);
        return BelgeDosyasi(RaporBelgeleri.DersCiktilari(await basliklar.DersAsync(dersId, null, ct), rapor), bicim);
    }

    private FileContentResult BelgeDosyasi(RaporBelgesi belge, string bicim)
    {
        var (baytlar, tur, ad) = RaporDosyasi.Ciz(belgeler, belge, bicim);
        return File(baytlar, tur, ad);
    }

    /// <summary>Soru bankası (7.4): aynı kodlu dersin bütün dönemlerindeki sorular ve geçmiş başarıları.</summary>
    [HttpGet("question-bank")]
    public async Task<ActionResult<SoruBankaDto>> Banka(Guid dersId, [FromServices] SoruBankaServisi banka, CancellationToken ct) =>
        await banka.BankaAsync(dersId, ct);

    [HttpGet("term-report")]
    public async Task<ActionResult<DonemRaporDto>> Getir(Guid dersId, CancellationToken ct) =>
        await donemler.KurAsync(dersId, ct);

    [HttpGet("term-report/excel")]
    /// <param name="kimlikli">5.3 true: öğrenci kimlikli (denetim kaydına geçer); varsayılan kimliksiz.</param>
    public async Task<IActionResult> ExcelGetir(Guid dersId, [FromServices] DisaaktarmaDenetimi denetim, [FromQuery] bool kimlikli, CancellationToken ct)
    {
        var rapor = await IndirmeIcinAsync(dersId, kimlikli, denetim, "dönem analizi (Excel)", ct);
        return File(excel.DonemAnalizi(FormUstBilgisi.Kimden(ayar) with { Rapor = await basliklar.DersAsync(dersId, null, ct) }, rapor),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            FormUstBilgisi.DosyaAdi($"{rapor.Ders.Kod}-donem-analizi.xlsx"));
    }

    /// <summary>Vize ağırlığı (derse atanmış öğretim elemanı).</summary>
    [HttpPut("weights")]
    public async Task<ActionResult<DersDto>> AgirliklarAyarla(Guid dersId, DersAgirlikIstegi istek, CancellationToken ct) =>
        await dersler.VizeAgirligiAyarlaAsync(dersId, istek, ct);

    /// <summary>Değerlendirme planı: bileşenler ve yüzde ağırlıkları (toplam 100). Sorumlu öğretim elemanı, açık dönemde.</summary>
    [HttpPut("plan")]
    public async Task<ActionResult<DersDto>> PlanAyarla(Guid dersId, DegerlendirmePlanIstegi istek, CancellationToken ct) =>
        await dersler.DegerlendirmePlaniAyarlaAsync(dersId, istek, ct);
}
