using System.Text.Json;
using Sds.Application.Abstractions;
using Sds.Application.Mapping;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Common;

/// <summary>Yapay zekâ özelliklerinin denetim kaydındaki adları.</summary>
public static class AiOzellikleri
{
    public const string CiktiEslestirmesi = "Soru–çıktı eşleştirme önerisi";
    public const string CevapAnahtarAyristirmasi = "Cevap anahtarı ayrıştırma";
    public const string RaporAnalizi = "Rapor yorumu ve iyileştirme önerisi";
}

/// <summary>Taranmış (metni çıkarılamayan) PDF yapay zekâya ancak açık onayla gönderilir.</summary>
public class AiOnayGerekliHatasi(string mesaj) : HataliIstekHatasi(mesaj);

/// <summary>
/// 4.3 Yapay zekâya giden her istek buradan geçer:
/// <list type="bullet">
/// <item>Metin kimliksizleştirilir (<see cref="AiPrivacy"/>).</item>
/// <item>PDF olduğu gibi gönderilecekse önce çıkarılan metni denetlenir. Kişisel veri varsa PDF yerine
/// kimliksizleştirilmiş metin gider. Metni çıkarılamayan (taranmış) PDF denetlenemez; öğretim elemanının
/// "kişisel veri içermiyor" onayı olmadan gönderilmez.</item>
/// <item>Her çağrı denetim kaydına yazılır, başarısız olanlar da. Kayıtta özellik, sağlayıcı, model ve sürümü,
/// sınav, kullanıcı, zaman, gönderim biçimi ve kimliksizleştirilen alan sayısı bulunur.</item>
/// </list>
/// Yapay zekâ yanıtı yalnızca öneridir; çağıran servisler sonucu taslak/öneri olarak saklar.
/// </summary>
public class AiGecidi(IUygulamaDbBaglami db, IAiIstemcisi ai, IGuncelKullanici guncelKullanici)
{
    public const string DenetimIslemi = "AiCall";
    public const string TaranmisPdfMesaji =
        "Soru dosyası taranmış görünüyor: metni çıkarılamadığı için kişisel veri denetlenemiyor. Dosyada öğrenci adı, " +
        "numarası ya da imza bulunmadığını onaylayarak gönderin ya da soru metnini elle yapıştırın.";

    private static readonly JsonSerializerOptions GunlukJson = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private static readonly string[] Maskeler = [AiGizliligi.OgrenciNoMaskeleme, AiGizliligi.AdMaskelemesi, AiGizliligi.EpostaMaskelemesi, AiGizliligi.IdMaskelemesi];

    public bool YapilandirildiMi => ai.YapilandirildiMi;

    /// <param name="kurmaIstemi">Kullanıcı istemini kurar; argüman kağıt metnidir (PDF belge olarak gidiyorsa null).</param>
    /// <param name="onaylamaBelgesi">Taranmış PDF için öğretim elemanının açık onayı.</param>
    public async Task<AiYaniti> TamamlaAsync(
        string ozellik, Guid sinavId, string sistemIstemi, Func<string?, string> kurmaIstemi, string? sema,
        SinavKagitServisi.KagitIcerigi? kagit, bool onaylamaBelgesi, CancellationToken ct)
    {
        var ogrenciler = await AiGizliligi.OgrencilerAsync(db, sinavId, ct);
        var kip = "metin";
        var gondermePdf = false;
        if (kagit is not null)
        {
            var metin = kagit.Metin.Trim();
            var pdfMi = ai.DesteklermePdf && kagit.Dosya.IcerikTuru == "application/pdf";
            if (metin.Length == 0)
            {
                if (!pdfMi)
                    throw new HataliIstekHatasi("Sınav kağıdından metin çıkarılamadı (taranmış PDF olabilir).");
                if (!onaylamaBelgesi)
                    throw new AiOnayGerekliHatasi(TaranmisPdfMesaji);
                gondermePdf = true;
                kip = "taranmış PDF (öğretim elemanı onayıyla)";
            }
            else if (pdfMi && AiGizliligi.KisiselVeriIcerir(metin, ogrenciler))
                kip = "kimliksizleştirilmiş metin (PDF'te kişisel veri bulundu, belge gönderilmedi)";
            else if (pdfMi)
            {
                gondermePdf = true;
                kip = "PDF (metni denetlendi, kişisel veri yok)";
            }
        }

        var ham = new AiIstegi(sistemIstemi, kurmaIstemi(gondermePdf || kagit is null ? null : kagit.Metin),
            gondermePdf ? [new AiBelgesi("application/pdf", kagit!.Veri, kagit.Dosya.AsilDosyaAdi)] : [], sema);
        var istek = AiGizliligi.Karart(ham, ogrenciler);
        var karartmalar = SayiMaskeleri(istek.SistemIstemi + istek.KullaniciIstemi) - SayiMaskeleri(ham.SistemIstemi + ham.KullaniciIstemi);

        try
        {
            var yanit = await ai.TamamlaAsync(istek, ct);
            await GunlukAsync(ozellik, sinavId, yanit.Model, kip, karartmalar, null, ct);
            return yanit;
        }
        catch (AiUlasilamazHatasi ex)
        {
            await GunlukAsync(ozellik, sinavId, null, kip, karartmalar, ex.Message, ct);
            throw new ServisUlasilamazHatasi(ex.Message);
        }
    }

    private static int SayiMaskeleri(string metin) =>
        Maskeler.Sum(m => (metin.Length - metin.Replace(m, "", StringComparison.Ordinal).Length) / m.Length);

    private async Task GunlukAsync(string ozellik, Guid sinavId, string? model, string kip, int karartmalar, string? hata, CancellationToken ct)
    {
        var degerler = new Dictionary<string, object?>
        {
            ["Ozellik"] = ozellik,
            ["Saglayici"] = ai.SaglayiciAdi,
            ["Model"] = model,
            ["Gonderim"] = kip,
            ["KimliksizlestirilenAlan"] = karartmalar,
            ["Sonuc"] = hata is null ? "Başarılı" : "Başarısız: " + hata
        };
        db.DenetimKayitlari.Add(new DenetimGunlugu
        {
            GerceklesmeZamani = DateTime.UtcNow,
            KullaniciId = guncelKullanici.KullaniciId,
            KullaniciEpostasi = guncelKullanici.Eposta ?? "system",
            Islem = DenetimIslemi,
            VarlikTuru = nameof(Sinav),
            VarlikId = sinavId.ToString(),
            YeniDegerler = JsonSerializer.Serialize(degerler, GunlukJson),
            Ozet = $"{ozellik} · {ai.SaglayiciAdi}{(model is null ? "" : " " + model)} · {kip} · " +
                      $"{karartmalar} alan kimliksizleştirildi{(hata is null ? "" : " · başarısız")}",
            IpAdresi = guncelKullanici.IpAdresi
        });
        // Çağrı, servis henüz veri değiştirmeden yapılır; kayıt hemen yazılır ki çağrı sonrası hata olsa da kalsın.
        await db.SaveChangesAsync(ct);
    }
}
