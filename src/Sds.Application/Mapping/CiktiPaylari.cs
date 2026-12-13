namespace Sds.Application.Mapping;

/// <summary>
/// 4.2 Çok çıktılı soruda puan paylaşımı. Bir sorunun puanı bağlı olduğu çıktılar arasında paylaştırılır; paylar
/// toplamı 1'dir. Ağırlık girilmişse o kullanılır, girilmemişse eşit bölünür. Böylece sorunun puanı çıktılar
/// genelinde bir kez sayılır (çift sayım olmaz): Σ çıktı payı × soru puanı = eşleştirilmiş soruların toplam puanı.
/// </summary>
public static class CiktiPaylari
{
    /// <param name="baglantilar">Sorunun (reddedilmemiş) bağları: çıktı ve isteğe bağlı yüzde ağırlık.</param>
    public static Dictionary<Guid, decimal> Icin(IReadOnlyCollection<(Guid CiktiId, decimal? Agirlik)> baglantilar)
    {
        if (baglantilar.Count == 0)
            return [];
        var toplam = baglantilar.Sum(l => l.Agirlik ?? 0);
        if (baglantilar.All(l => l.Agirlik is > 0) && toplam > 0)
            return baglantilar.ToDictionary(l => l.CiktiId, l => l.Agirlik!.Value / toplam);
        return baglantilar.ToDictionary(l => l.CiktiId, _ => 1m / baglantilar.Count);
    }
}
