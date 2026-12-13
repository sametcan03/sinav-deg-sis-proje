using System.Text.Json;

namespace Sds.Application.Audit;

public class DenetimGunlukSorgusu
{
    /// <summary>E-postanın bir kısmı yeterli (büyük/küçük harf fark etmez).</summary>
    public string? KullaniciEpostasi { get; init; }

    /// <summary>Create, Update, Delete, HardDelete, Login, LoginFailed ...</summary>
    public string? Islem { get; init; }

    /// <summary>Faculty, Department, User, Course, CourseInstructor ...</summary>
    public string? VarlikTuru { get; init; }

    public string? VarlikId { get; init; }

    /// <summary>UTC. Örn. 2026-10-24T00:00:00Z</summary>
    public DateTime? Kimden { get; init; }
    public DateTime? Kime { get; init; }

    public int Sayfa { get; init; } = 1;

    /// <summary>En fazla 100.</summary>
    public int SayfaBoyutu { get; init; } = 50;
}

public record DenetimGunlukDto(
    long Id, DateTime GerceklesmeZamani, Guid? KullaniciId, string KullaniciEpostasi, string Islem,
    string VarlikTuru, string? VarlikId, string? Ozet, string? IpAdresi,
    JsonElement? EskiDegerler, JsonElement? YeniDegerler);
