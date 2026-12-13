using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Core.Entities;

namespace Sds.Application.Common;

public record SurumDto(int Surum, string Etiket, string Icerik, string Olusturan, DateTime OlusturmaZamani);

/// <summary>
/// 3.5 Cevap anahtarı ve optik şablon sürümleri: her kayıtta içerik yeni sürüm olarak eklenir (öncekiyle aynıysa eklenmez).
/// Eski sürümler değiştirilmez; hangi sürümle puanlandığı geriye dönük görülebilir.
/// </summary>
public static class Surumleme
{
    public const string CevapAnahtari = "AnswerKey";
    public const string OptikSablon = "OpticalTemplate";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Yeni sürümü ekler (SaveChanges çağıranındır). İçerik son sürümle aynıysa null döner.</summary>
    public static async Task<SurumAnligi?> EkleAsync(IUygulamaDbBaglami db, string cesit, Guid sahipId, string etiket, object icerik,
        Guid? kullaniciId, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(icerik, Json);
        var son = await db.SurumAnliklari.AsNoTracking()
            .Where(v => v.Cesit == cesit && v.SahipId == sahipId && v.Etiket == etiket)
            .OrderByDescending(v => v.Surum).FirstOrDefaultAsync(ct);
        // jsonb anahtar sırasını değiştirebilir: içerik anlamca karşılaştırılır.
        if (son is not null && JsonNode.DeepEquals(JsonNode.Parse(son.Icerik), JsonNode.Parse(json)))
            return null;
        var anlik = new SurumAnligi
        {
            Cesit = cesit, SahipId = sahipId, Etiket = etiket, Surum = (son?.Surum ?? 0) + 1, Icerik = json,
            OlusturanKullaniciId = kullaniciId
        };
        db.SurumAnliklari.Add(anlik);
        return anlik;
    }

    public static async Task<List<SurumDto>> ListeleAsync(IUygulamaDbBaglami db, string cesit, Guid sahipId, CancellationToken ct) =>
        await db.SurumAnliklari.AsNoTracking()
            .Where(v => v.Cesit == cesit && v.SahipId == sahipId)
            .OrderBy(v => v.Etiket).ThenByDescending(v => v.Surum)
            .GroupJoin(db.Kullanicilar, v => v.OlusturanKullaniciId, u => u.Id, (v, us) => new { v, us })
            .SelectMany(x => x.us.DefaultIfEmpty(), (x, u) => new SurumDto(x.v.Surum, x.v.Etiket, x.v.Icerik,
                u == null ? "Sistem" : u.TamAd, x.v.OlusturmaZamani))
            .ToListAsync(ct);

    /// <summary>Sahibin (sınav ya da şablon) her etiketindeki son sürüm numarası.</summary>
    public static async Task<Dictionary<string, int>> EnSonAsync(IUygulamaDbBaglami db, string cesit, Guid sahipId, CancellationToken ct) =>
        await db.SurumAnliklari.AsNoTracking().Where(v => v.Cesit == cesit && v.SahipId == sahipId)
            .GroupBy(v => v.Etiket).Select(g => new { g.Key, Surum = g.Max(v => v.Surum) })
            .ToDictionaryAsync(x => x.Key, x => x.Surum, ct);

    /// <summary>Bir sürümün içeriği; yoksa 404.</summary>
    public static async Task<string> IcerikAsync(IUygulamaDbBaglami db, string cesit, Guid sahipId, string etiket, int surum, CancellationToken ct) =>
        await db.SurumAnliklari.AsNoTracking()
            .Where(v => v.Cesit == cesit && v.SahipId == sahipId && v.Etiket == etiket && v.Surum == surum)
            .Select(v => v.Icerik).FirstOrDefaultAsync(ct)
        ?? throw new BulunamadiHatasi("Sürüm bulunamadı.");
}
