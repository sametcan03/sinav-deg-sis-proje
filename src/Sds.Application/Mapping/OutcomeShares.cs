namespace Sds.Application.Mapping;

/// <summary>
/// 4.2 Çok çıktılı soruda puan paylaşımı. Bir sorunun puanı bağlı olduğu çıktılar arasında paylaştırılır; paylar
/// toplamı 1'dir. Ağırlık girilmişse o kullanılır, girilmemişse eşit bölünür. Böylece sorunun puanı çıktılar
/// genelinde bir kez sayılır (çift sayım olmaz): Σ çıktı payı × soru puanı = eşleştirilmiş soruların toplam puanı.
/// </summary>
public static class OutcomeShares
{
    /// <param name="links">Sorunun (reddedilmemiş) bağları: çıktı ve isteğe bağlı yüzde ağırlık.</param>
    public static Dictionary<Guid, decimal> For(IReadOnlyCollection<(Guid OutcomeId, decimal? Weight)> links)
    {
        if (links.Count == 0)
            return [];
        var total = links.Sum(l => l.Weight ?? 0);
        if (links.All(l => l.Weight is > 0) && total > 0)
            return links.ToDictionary(l => l.OutcomeId, l => l.Weight!.Value / total);
        return links.ToDictionary(l => l.OutcomeId, _ => 1m / links.Count);
    }
}
