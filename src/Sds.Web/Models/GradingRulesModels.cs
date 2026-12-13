using Sds.Application.Grading;
using Sds.Application.Terms;

namespace Sds.Web.Models;

/// <param name="Surumler">Yeniden eskiye sürümler; ilki en son yayımlanan.</param>
/// <param name="AcikDonemler">Yürürlük dönemi olarak seçilebilecek açık dönemler.</param>
public record NotKurallariGorunumModeli(List<NotlandirmaKuralSetDto> Surumler, List<AkademikDonemDto> AcikDonemler, NotKurallariIstegi? Gonderilen)
{
    public NotlandirmaKuralSetDto? EnSon => Surumler.FirstOrDefault();

    /// <summary>Formdaki harf satırları: gönderilen ya da son sürümünkiler, düzenleme için iki boş satırla.</summary>
    public List<HarfNotAraligi> FormAraliklari =>
        [.. Gonderilen?.HarfNotlari ?? EnSon?.HarfNotlari ?? NotlandirmaPolitikasi.VarsayilanHarfNotlari.ToList(), new(), new()];

    public string GecenHarf => Gonderilen?.GecenHarf ?? EnSon?.GecenHarf ?? "DD";
    public decimal GecenPuan => Gonderilen?.GecenPuan ?? EnSon?.GecenPuan ?? 50;
    public decimal EnAzFinalPuani => Gonderilen?.EnAzFinalPuani ?? EnSon?.EnAzFinalPuani ?? 50;
    public int VarsayilanVizeAgirligi => Gonderilen?.VarsayilanVizeAgirligi ?? EnSon?.VarsayilanVizeAgirligi ?? 40;

    /// <summary>Varsayılan değerlendirme planı (tür → adet, ağırlık); formda her bileşenin satırı.</summary>
    public Dictionary<string, Sds.Application.Reports.PlanOgeDto> VarsayilanPlan =>
        (Gonderilen?.VarsayilanPlan ?? EnSon?.VarsayilanPlan
         ?? DegerlendirmePlani.Eski(VarsayilanVizeAgirligi).Select(p => new Sds.Application.Reports.PlanOgeDto(p.Tur.ToString(), p.Agirlik, p.Sayi)).ToList())
        .ToDictionary(p => p.Tur);
    public decimal CiktiZayifEsik => Gonderilen?.CiktiZayifEsik ?? EnSon?.CiktiZayifEsik ?? 50;
    public decimal CiktiIyiEsik => Gonderilen?.CiktiIyiEsik ?? EnSon?.CiktiIyiEsik ?? 70;
}
