using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Core.Entities;

namespace Sds.Application.Common;

public record VersionDto(int Version, string Label, string Content, string CreatedBy, DateTime CreatedAt);

/// <summary>
/// 3.5 Cevap anahtarı ve optik şablon sürümleri: her kayıtta içerik yeni sürüm olarak eklenir (öncekiyle aynıysa eklenmez).
/// Eski sürümler değiştirilmez; hangi sürümle puanlandığı geriye dönük görülebilir.
/// </summary>
public static class Versioning
{
    public const string AnswerKey = "AnswerKey";
    public const string OpticalTemplate = "OpticalTemplate";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Yeni sürümü ekler (SaveChanges çağıranındır). İçerik son sürümle aynıysa null döner.</summary>
    public static async Task<VersionSnapshot?> AddAsync(IAppDbContext db, string kind, Guid ownerId, string label, object content,
        Guid? userId, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(content, Json);
        var last = await db.VersionSnapshots.AsNoTracking()
            .Where(v => v.Kind == kind && v.OwnerId == ownerId && v.Label == label)
            .OrderByDescending(v => v.Version).FirstOrDefaultAsync(ct);
        // jsonb anahtar sırasını değiştirebilir: içerik anlamca karşılaştırılır.
        if (last is not null && JsonNode.DeepEquals(JsonNode.Parse(last.Content), JsonNode.Parse(json)))
            return null;
        var snapshot = new VersionSnapshot
        {
            Kind = kind, OwnerId = ownerId, Label = label, Version = (last?.Version ?? 0) + 1, Content = json,
            CreatedByUserId = userId
        };
        db.VersionSnapshots.Add(snapshot);
        return snapshot;
    }

    public static async Task<List<VersionDto>> ListAsync(IAppDbContext db, string kind, Guid ownerId, CancellationToken ct) =>
        await db.VersionSnapshots.AsNoTracking()
            .Where(v => v.Kind == kind && v.OwnerId == ownerId)
            .OrderBy(v => v.Label).ThenByDescending(v => v.Version)
            .GroupJoin(db.Users, v => v.CreatedByUserId, u => u.Id, (v, us) => new { v, us })
            .SelectMany(x => x.us.DefaultIfEmpty(), (x, u) => new VersionDto(x.v.Version, x.v.Label, x.v.Content,
                u == null ? "Sistem" : u.FullName, x.v.CreatedAt))
            .ToListAsync(ct);

    /// <summary>Sahibin (sınav ya da şablon) her etiketindeki son sürüm numarası.</summary>
    public static async Task<Dictionary<string, int>> LatestAsync(IAppDbContext db, string kind, Guid ownerId, CancellationToken ct) =>
        await db.VersionSnapshots.AsNoTracking().Where(v => v.Kind == kind && v.OwnerId == ownerId)
            .GroupBy(v => v.Label).Select(g => new { g.Key, Version = g.Max(v => v.Version) })
            .ToDictionaryAsync(x => x.Key, x => x.Version, ct);

    /// <summary>Bir sürümün içeriği; yoksa 404.</summary>
    public static async Task<string> ContentAsync(IAppDbContext db, string kind, Guid ownerId, string label, int version, CancellationToken ct) =>
        await db.VersionSnapshots.AsNoTracking()
            .Where(v => v.Kind == kind && v.OwnerId == ownerId && v.Label == label && v.Version == version)
            .Select(v => v.Content).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException("Sürüm bulunamadı.");
}
