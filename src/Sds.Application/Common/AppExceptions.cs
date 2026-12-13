namespace Sds.Application.Common;

/// <summary>Beklenen iş hataları. API katmanı bunları uygun HTTP koduna çevirir.</summary>
public abstract class UygulamaHatasi(string mesaj, int durumKodu) : Exception(mesaj)
{
    public int DurumKodu { get; } = durumKodu;
}

/// <param name="field">Hatalı form alanının adı (ör. "QuestionCount"); arayüz bu alanı temizleyip işaretler.</param>
public class HataliIstekHatasi(string mesaj, string? alan = null) : UygulamaHatasi(mesaj, 400)
{
    public string? Alan { get; } = alan;
}
public class YetkisizHatasi(string mesaj = "Oturum bulunamadı.") : UygulamaHatasi(mesaj, 401);
public class YasakHatasi(string mesaj = "Bu işlem için yetkiniz yok.") : UygulamaHatasi(mesaj, 403);
public class BulunamadiHatasi(string mesaj = "Kayıt bulunamadı.") : UygulamaHatasi(mesaj, 404);
public class CakismaHatasi(string mesaj) : UygulamaHatasi(mesaj, 409);
public class ServisUlasilamazHatasi(string mesaj) : UygulamaHatasi(mesaj, 503);
