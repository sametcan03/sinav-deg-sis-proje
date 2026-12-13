using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.OpticalTemplates;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Approvals;

public record OnayAyrintiDto(string Etiket, string Deger);

public record OnayIstekDto(
    Guid Id, string Cesit, string CesitMetni, string Durum, string DurumMetni, string Baslik,
    Guid IsteyenKullaniciId, string Isteyen, string? IstekNotu, DateTime OlusturmaZamani,
    string? KararVeren, DateTime? KararZamani, string? RetGerekcesi, Guid? SonucId,
    List<OnayAyrintiDto> Ayrinti, bool KararVermeYetkisi, bool IptalEtmeYetkisi);

public class OnayReddetmeIstegi
{
    [Required, StringLength(1000, MinimumLength = 5)]
    public string Gerekce { get; init; } = string.Empty;
}

/// <summary>
/// Onay akışları. Öğretim elemanı ders açma talebi gönderir, kendi bölümünün Bölüm Başkanlığı onaylar; optik form
/// ekleme/değişiklik talebini fakültenin Dekanlığı onaylar. Onayda işlem, onaylayanın yetkisiyle mevcut servisler
/// üzerinden uygulanır (aynı doğrulamalar geçerlidir). Red gerekçesi zorunludur. Bekleyen talebi sahibi geri çekebilir.
/// Mevcut doğrudan işlemler (Bölüm Başkanlığının ders tanımlaması, Dekanlığın şablon düzenlemesi) aynen sürer.
/// </summary>
public class OnayServisi(
    IUygulamaDbBaglami db, IGuncelKullanici guncelKullanici, KurumKapsami kurum, DersServisi dersler, OptikSablonServisi sablonlar,
    IDenetimGunlukYazicisi? denetim = null)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string CesitMetni(OnayCesiti cesit) => cesit switch
    {
        OnayCesiti.DersAcik => "Ders açma",
        OnayCesiti.OptikSablonDegisikligi => "Optik form",
        _ => cesit.ToString()
    };

    public static string DurumMetni(OnayDurumu durum) => durum switch
    {
        OnayDurumu.Bekleyen => "Onay bekliyor",
        OnayDurumu.Onayli => "Onaylandı",
        OnayDurumu.Reddedilen => "Reddedildi",
        OnayDurumu.Iptal => "Geri çekildi",
        _ => durum.ToString()
    };

    // ---------- Talep ----------

    /// <summary>Ders açma talebi: ders, talep edenin bölümünde açılır; onaylanınca talep eden sorumlu öğretim elemanı olur.</summary>
    public async Task<OnayIstekDto> IstekDersiAsync(DersIstegi istek, string? not, CancellationToken ct)
    {
        var kullaniciId = guncelKullanici.KullaniciId ?? throw new YetkisizHatasi();
        if (!kurum.OgretimElemaniMi)
            throw new YasakHatasi("Ders açma talebini öğretim elemanı gönderir.");
        var me = await kurum.BenAsync(ct);
        if (me.BolumId is not { } bolumId)
            throw new HataliIstekHatasi("Hesabınız bir bölüme bağlı değil; ders talebi gönderilemez.");

        var donem = await db.AkademikDonemler.AsNoTracking().FirstOrDefaultAsync(t => t.Id == istek.AkademikDonemId, ct)
            ?? throw new HataliIstekHatasi("Akademik dönem bulunamadı.", nameof(istek.AkademikDonemId));
        if (donem.Durum != DonemDurumu.Acik || donem.FakulteId != me.FakulteId)
            throw new HataliIstekHatasi("Ders yalnızca fakültenin açık dönemine talep edilebilir.", nameof(istek.AkademikDonemId));
        var kod = istek.Kod.Trim();
        if (await db.Dersler.AnyAsync(c => c.Kod == kod && c.AkademikDonemId == donem.Id, ct))
            throw new CakismaHatasi($"{kod} kodlu ders bu dönemde zaten var.");
        if (await db.OnayIstekleri.AnyAsync(r => r.Cesit == OnayCesiti.DersAcik && r.Durum == OnayDurumu.Bekleyen
                && r.BolumId == bolumId && r.Baslik.StartsWith(kod + " "), ct))
            throw new CakismaHatasi($"{kod} için bekleyen bir ders açma talebi var.");

        var yuk = new DersIstegi
        {
            Kod = kod, Ad = istek.Ad.Trim(), Yariyil = istek.Yariyil, Kredi = istek.Kredi, Akts = istek.Akts,
            AkademikDonemId = donem.Id, BolumId = bolumId, VizeAgirligi = istek.VizeAgirligi
        };
        var varlik = new OnayIstegi
        {
            Cesit = OnayCesiti.DersAcik,
            IsteyenKullaniciId = kullaniciId,
            BolumId = bolumId,
            FakulteId = me.FakulteId,
            Baslik = $"{yuk.Kod} {yuk.Ad}".Kisalt(300),
            Yuk = JsonSerializer.Serialize(yuk, Json),
            IstekNotu = Temizle(not)
        };
        return await EkleAsync(varlik, ct);
    }

    /// <summary>Optik form talebi: yeni şablon (<paramref name="templateId"/> null) ya da var olan şablonda değişiklik.</summary>
    public async Task<OnayIstekDto> IstekOptikSablonAsync(Guid? sablonId, OptikSablonIstegi istek, string? not, CancellationToken ct)
    {
        var kullaniciId = guncelKullanici.KullaniciId ?? throw new YetkisizHatasi();
        var me = await kurum.BenAsync(ct);
        if (me.FakulteId is not { } fakulteId)
            throw new HataliIstekHatasi("Hesabınız bir fakülteye bağlı değil; optik form talebi gönderilemez.");
        string? guncel = null;
        if (sablonId is { } id)
            guncel = (await sablonlar.GetirAsync(id, ct)).Ad;

        var varlik = new OnayIstegi
        {
            Cesit = OnayCesiti.OptikSablonDegisikligi,
            IsteyenKullaniciId = kullaniciId,
            BolumId = me.BolumId,
            FakulteId = fakulteId,
            HedefId = sablonId,
            Baslik = (guncel is null ? $"Yeni optik form: {istek.Ad.Trim()}" : $"Optik form değişikliği: {guncel}").Kisalt(300),
            Yuk = JsonSerializer.Serialize(istek, Json),
            IstekNotu = Temizle(not)
        };
        return await EkleAsync(varlik, ct);
    }

    public async Task<OnayIstekDto> IptalEtAsync(Guid id, CancellationToken ct)
    {
        var varlik = await db.OnayIstekleri.FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw new BulunamadiHatasi("Talep bulunamadı.");
        if (varlik.IsteyenKullaniciId != guncelKullanici.KullaniciId)
            throw new YasakHatasi("Talebi yalnızca gönderen geri çekebilir.");
        BekleyenDogrula(varlik);
        varlik.Durum = OnayDurumu.Iptal;
        varlik.GuncellemeZamani = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return await GetirAsync(id, ct);
    }

    // ---------- Karar ----------

    public async Task<OnayIstekDto> OnaylaAsync(Guid id, CancellationToken ct)
    {
        var varlik = await KararaBaglanabilirYukleAsync(id, ct);
        Guid? sonucId;
        switch (varlik.Cesit)
        {
            case OnayCesiti.DersAcik:
                var ders = JsonSerializer.Deserialize<DersIstegi>(varlik.Yuk, Json)!;
                var olusturulan = await dersler.OlusturAsync(ders, ct);
                await dersler.OgretimElemaniEkleAsync(olusturulan.Id, varlik.IsteyenKullaniciId, ct);
                sonucId = olusturulan.Id;
                break;
            case OnayCesiti.OptikSablonDegisikligi:
                var sablon = JsonSerializer.Deserialize<OptikSablonIstegi>(varlik.Yuk, Json)!;
                sonucId = varlik.HedefId is { } hedefId
                    ? (await sablonlar.GuncelleAsync(hedefId, sablon, ct)).Id
                    : (await sablonlar.OlusturAsync(sablon, ct)).Id;
                break;
            default:
                throw new HataliIstekHatasi("Bilinmeyen talep türü.");
        }

        varlik.Durum = OnayDurumu.Onayli;
        varlik.SonucId = sonucId;
        varlik.KararVerenKullaniciId = guncelKullanici.KullaniciId;
        varlik.KararZamani = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await DenetimAsync(varlik, $"Onaylandı: {varlik.Baslik}", ct);
        return await GetirAsync(id, ct);
    }

    public async Task<OnayIstekDto> ReddetAsync(Guid id, string? gerekce, CancellationToken ct)
    {
        var metin = gerekce?.Trim() ?? "";
        if (metin.Length < 5)
            throw new HataliIstekHatasi("Red gerekçesi en az 5 karakter olmalı.", nameof(OnayReddetmeIstegi.Gerekce));
        var varlik = await KararaBaglanabilirYukleAsync(id, ct);
        varlik.Durum = OnayDurumu.Reddedilen;
        varlik.RetGerekcesi = metin.Kisalt(1000);
        varlik.KararVerenKullaniciId = guncelKullanici.KullaniciId;
        varlik.KararZamani = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await DenetimAsync(varlik, $"Reddedildi: {varlik.Baslik}. Gerekçe: {varlik.RetGerekcesi}", ct);
        return await GetirAsync(id, ct);
    }

    // ---------- Listeler ----------

    /// <summary>Kullanıcının gönderdiği talepler (en yeni önce).</summary>
    public async Task<List<OnayIstekDto>> BenimAsync(CancellationToken ct)
    {
        var kullaniciId = guncelKullanici.KullaniciId ?? throw new YetkisizHatasi();
        return await HaritaAsync(db.OnayIstekleri.AsNoTracking().Where(r => r.IsteyenKullaniciId == kullaniciId), ct);
    }

    /// <summary>Kullanıcının karar verebileceği talepler: bekleyenler ve sonuçlananlar (yetki alanında).</summary>
    public async Task<List<OnayIstekDto>> GelenKutusuAsync(bool bekleyenYalniz, CancellationToken ct)
    {
        var sorgu = await KararaBaglanabilirSorguAsync(ct);
        if (bekleyenYalniz)
            sorgu = sorgu.Where(r => r.Durum == OnayDurumu.Bekleyen);
        return await HaritaAsync(sorgu, ct);
    }

    public async Task<int> BekleyenSayiAsync(CancellationToken ct) =>
        await (await KararaBaglanabilirSorguAsync(ct)).CountAsync(r => r.Durum == OnayDurumu.Bekleyen, ct);

    public async Task<OnayIstekDto> GetirAsync(Guid id, CancellationToken ct)
    {
        var kullaniciId = guncelKullanici.KullaniciId ?? throw new YetkisizHatasi();
        var kararaBaglanabilir = await KararaBaglanabilirSorguAsync(ct);
        var sorgu = db.OnayIstekleri.AsNoTracking()
            .Where(r => r.Id == id && (r.IsteyenKullaniciId == kullaniciId || kararaBaglanabilir.Any(d => d.Id == r.Id)));
        return (await HaritaAsync(sorgu, ct)).FirstOrDefault() ?? throw new BulunamadiHatasi("Talep bulunamadı.");
    }

    // ---------- Yardımcılar ----------

    private async Task<IQueryable<OnayIstegi>> KararaBaglanabilirSorguAsync(CancellationToken ct)
    {
        var me = await kurum.BenAsync(ct);
        var baskanBolumu = kurum.BolumBaskaniMi ? me.BolumId : null;
        var dekanFakultesi = kurum.DekanMi ? me.FakulteId : null;
        return db.OnayIstekleri.AsNoTracking().Where(r =>
            (r.Cesit == OnayCesiti.DersAcik && baskanBolumu != null && r.BolumId == baskanBolumu)
            || (r.Cesit == OnayCesiti.OptikSablonDegisikligi && dekanFakultesi != null && r.FakulteId == dekanFakultesi));
    }

    private async Task<OnayIstegi> KararaBaglanabilirYukleAsync(Guid id, CancellationToken ct)
    {
        var varlik = await db.OnayIstekleri.FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw new BulunamadiHatasi("Talep bulunamadı.");
        var izinli = varlik.Cesit switch
        {
            OnayCesiti.DersAcik => varlik.BolumId is { } d && await kurum.BaskaniMiAsync(d, ct),
            OnayCesiti.OptikSablonDegisikligi => varlik.FakulteId is { } f && await kurum.DekaniMiAsync(f, ct),
            _ => false
        };
        if (!izinli)
            throw new YasakHatasi(varlik.Cesit == OnayCesiti.DersAcik
                ? "Ders açma talebini bölümün Bölüm Başkanlığı onaylar."
                : "Optik form talebini fakültenin Dekanlığı onaylar.");
        BekleyenDogrula(varlik);
        return varlik;
    }

    private static void BekleyenDogrula(OnayIstegi varlik)
    {
        if (varlik.Durum != OnayDurumu.Bekleyen)
            throw new CakismaHatasi($"Talep zaten sonuçlanmış ({DurumMetni(varlik.Durum)}).");
    }

    private async Task<OnayIstekDto> EkleAsync(OnayIstegi varlik, CancellationToken ct)
    {
        db.OnayIstekleri.Add(varlik);
        await db.SaveChangesAsync(ct);
        await DenetimAsync(varlik, $"Talep gönderildi: {varlik.Baslik}", ct);
        return await GetirAsync(varlik.Id, ct);
    }

    private async Task<List<OnayIstekDto>> HaritaAsync(IQueryable<OnayIstegi> sorgu, CancellationToken ct)
    {
        var satirlar = await sorgu.OrderBy(r => r.Durum == OnayDurumu.Bekleyen ? 0 : 1).ThenByDescending(r => r.OlusturmaZamani)
            .Take(200)
            .Select(r => new
            {
                Varlik = r, Isteyen = r.IsteyenKullanici.TamAd,
                KararVeren = db.Kullanicilar.Where(u => u.Id == r.KararVerenKullaniciId).Select(u => u.TamAd).FirstOrDefault()
            })
            .ToListAsync(ct);

        var donemIdler = new HashSet<Guid>();
        var ayristirilan = satirlar.ToDictionary(x => x.Varlik.Id, x => x.Varlik.Cesit == OnayCesiti.DersAcik
            ? (object?)JsonSerializer.Deserialize<DersIstegi>(x.Varlik.Yuk, Json)
            : JsonSerializer.Deserialize<OptikSablonIstegi>(x.Varlik.Yuk, Json));
        foreach (var c in ayristirilan.Values.OfType<DersIstegi>())
            donemIdler.Add(c.AkademikDonemId);
        var donemler = await db.AkademikDonemler.AsNoTracking().Where(t => donemIdler.Contains(t.Id))
            .ToDictionaryAsync(t => t.Id, t => $"{t.Yil} {DersKapsami.SezonAdi(t.Sezon)}", ct);

        var sonuc = new List<OnayIstekDto>();
        foreach (var x in satirlar)
        {
            var r = x.Varlik;
            var kararVermeYetkisi = r.Durum == OnayDurumu.Bekleyen && r.Cesit switch
            {
                OnayCesiti.DersAcik => r.BolumId is { } d && await kurum.BaskaniMiAsync(d, ct),
                OnayCesiti.OptikSablonDegisikligi => r.FakulteId is { } f && await kurum.DekaniMiAsync(f, ct),
                _ => false
            };
            sonuc.Add(new OnayIstekDto(r.Id, r.Cesit.ToString(), CesitMetni(r.Cesit), r.Durum.ToString(), DurumMetni(r.Durum),
                r.Baslik, r.IsteyenKullaniciId, x.Isteyen, r.IstekNotu, r.OlusturmaZamani, x.KararVeren, r.KararZamani, r.RetGerekcesi,
                r.SonucId, Ayrinti(ayristirilan[r.Id], donemler), kararVermeYetkisi,
                r.Durum == OnayDurumu.Bekleyen && r.IsteyenKullaniciId == guncelKullanici.KullaniciId));
        }
        return sonuc;
    }

    private static List<OnayAyrintiDto> Ayrinti(object? yuk, Dictionary<Guid, string> donemler) => yuk switch
    {
        DersIstegi c =>
        [
            new("Ders kodu", c.Kod), new("Ders adı", c.Ad),
            new("Dönem", donemler.GetValueOrDefault(c.AkademikDonemId, "—")),
            new("Yarıyıl", c.Yariyil?.ToString() ?? "—"), new("Kredi", c.Kredi?.ToString("0.#") ?? "—"),
            new("AKTS", c.Akts?.ToString("0.#") ?? "—")
        ],
        OptikSablonIstegi t =>
        [
            new("Şablon adı", t.Ad),
            new("Öğrenci no", $"{t.OgrenciNoBaslatma}-{t.OgrenciNoBitis}"),
            new("Ad soyad", $"{t.TamAdBaslatmasi}-{t.TamAdBitisi}"),
            new("Kitapçık", $"{t.KitapcikBaslatmasi}-{t.KitapcikBitisi}"),
            new("Cevaplar başlangıcı", t.CevaplarBaslatmasi.ToString()),
            new("Seçenek sayısı", t.SecenekSayisi.ToString()),
            new("Aktif", t.AktifMi ? "Evet" : "Hayır")
        ],
        _ => []
    };

    private static string? Temizle(string? not) => not?.Trim() is { Length: > 0 } n ? n.Kisalt(1000) : null;

    private Task DenetimAsync(OnayIstegi varlik, string ozet, CancellationToken ct) => denetim is null
        ? Task.CompletedTask
        : denetim.YazAsync(new DenetimGirdisi(guncelKullanici.KullaniciId, guncelKullanici.Eposta ?? "system", DenetimIslemleri.Guncelleme,
            nameof(OnayIstegi), varlik.Id, ozet, guncelKullanici.IpAdresi), ct);
}
