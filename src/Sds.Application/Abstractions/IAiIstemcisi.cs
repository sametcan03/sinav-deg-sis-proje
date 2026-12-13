namespace Sds.Application.Abstractions;

/// <summary>Modele gönderilen belge (ör. PDF sınav kağıdı). Desteklemeyen sağlayıcı metin sürümünü kullanır.</summary>
public record AiBelgesi(string MedyaTuru, byte[] Veri, string Baslik);

/// <param name="JsonSemasi">Doluysa model yanıtı bu JSON şemasına uygun döner (yapılandırılmış çıktı).</param>
public record AiIstegi(
    string SistemIstemi,
    string KullaniciIstemi,
    IReadOnlyList<AiBelgesi> Belgeler,
    string? JsonSemasi,
    int EnFazlaCiktiBelirtecleri = 16000);

public record AiYaniti(string Metin, string Model);

/// <summary>
/// Yapay zeka sağlayıcısı. Uygulama bu arayüzü kullanır; sağlayıcı (Claude, ileride başka) yapılandırmadan seçilir.
/// Hatalar <see cref="AiUnavailableException"/> olarak fırlatılır.
/// </summary>
public interface IAiIstemcisi
{
    bool YapilandirildiMi { get; }
    string SaglayiciAdi { get; }
    bool DesteklermePdf { get; }
    Task<AiYaniti> TamamlaAsync(AiIstegi istek, CancellationToken ct);
}

public class AiUlasilamazHatasi(string mesaj, Exception? ic = null) : Exception(mesaj, ic);
