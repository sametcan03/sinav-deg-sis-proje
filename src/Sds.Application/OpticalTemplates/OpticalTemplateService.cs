using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.OpticalTemplates;

/// <summary>
/// Optik okuyucu şablonları. Yönetim Dekanlık Yönetimindedir (yönerge §2); diğer kullanıcılar
/// sınavda seçebilmek için yalnızca aktif şablonları görür.
/// </summary>
public class OpticalTemplateService(IAppDbContext db, ICurrentUser currentUser)
{
    private static readonly string[] SupportedEncodings = ["UTF-8", "windows-1254", "ISO-8859-9"];

    // ---------- Okuma ----------

    public async Task<List<OpticalTemplateDto>> ListAsync(CancellationToken ct) =>
        await ToDtos(VisibleTemplates().OrderBy(t => t.Name)).ToListAsync(ct);

    public async Task<OpticalTemplateDto> GetAsync(Guid id, CancellationToken ct) =>
        await ToDtos(VisibleTemplates().Where(t => t.Id == id)).FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Optik şablon bulunamadı.");

    /// <summary>Örnek satırların bu şablonla nasıl okunacağını gösterir; hiçbir şey kaydetmez.</summary>
    public async Task<List<OpticalPreviewRowDto>> PreviewAsync(Guid id, OpticalPreviewRequest request, CancellationToken ct)
    {
        var template = await VisibleTemplates().FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new NotFoundException("Optik şablon bulunamadı.");

        return request.Lines.Select((line, i) =>
        {
            var p = OpticalLineParser.Parse(template, line ?? string.Empty, request.QuestionCount);
            return new OpticalPreviewRowDto(i + 1, p.StudentNo, p.FullName, p.Booklet, p.ExamType,
                p.Answers, p.BlankCount, p.MultipleCount, p.InvalidCount, p.Warnings);
        }).ToList();
    }

    // ---------- Yönetim (Dekanlık Yönetimi) ----------

    public async Task<OpticalTemplateDto> CreateAsync(OpticalTemplateRequest request, CancellationToken ct)
    {
        currentUser.EnsureAnyRole(UserRoles.Dean);
        var name = request.Name.Trim();
        await EnsureUniqueNameAsync(name, null, ct);
        Validate(request);

        var template = new OpticalTemplate();
        Apply(template, request, name);
        db.OpticalTemplates.Add(template);
        await SnapshotAsync(template, ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(template.Id, ct);
    }

    public async Task<OpticalTemplateDto> UpdateAsync(Guid id, OpticalTemplateRequest request, CancellationToken ct)
    {
        currentUser.EnsureAnyRole(UserRoles.Dean);
        var template = await db.OpticalTemplates.FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new NotFoundException("Optik şablon bulunamadı.");

        var name = request.Name.Trim();
        await EnsureUniqueNameAsync(name, id, ct);
        Validate(request);

        // Taslak dışındaki bir sınavda kullanılan şablonun alan düzeni değişirse, o sınavın
        // optik verisi farklı okunur. Bu durumda yalnızca ad ve aktiflik değiştirilebilir.
        if (LayoutChanged(template, request)
            && await db.Exams.IgnoreQueryFilters()
                .AnyAsync(e => e.OpticalTemplateId == id && e.Status != ExamStatus.Draft, ct))
            throw new ConflictException(
                "Şablon taslak dışındaki sınavlarda kullanılıyor; alan düzeni değiştirilemez. Yeni bir şablon oluşturun.");

        Apply(template, request, name);
        await SnapshotAsync(template, ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>Hiçbir sınavda (silinmişler dahil) kullanılmayan şablon silinir; kullanılıyorsa pasife alınmalı.</summary>
    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        currentUser.EnsureAnyRole(UserRoles.Dean);
        var template = await db.OpticalTemplates.FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new NotFoundException("Optik şablon bulunamadı.");

        if (await db.Exams.IgnoreQueryFilters().AnyAsync(e => e.OpticalTemplateId == id, ct))
            throw new ConflictException("Şablon sınavlarda kullanılıyor, silinemez. Pasife alabilirsiniz.");

        db.OpticalTemplates.Remove(template);
        await db.SaveChangesAsync(ct);
    }

    // ---------- Yardımcılar ----------

    /// <summary>Şablonun bütün sürümleri (yeniden eskiye).</summary>
    public async Task<List<VersionDto>> VersionsAsync(Guid id, CancellationToken ct)
    {
        await GetAsync(id, ct);
        return await Versioning.ListAsync(db, Versioning.OpticalTemplate, id, ct);
    }

    // 3.5: alan düzeni ve ayarların her değişikliği bir sürüm.
    private Task SnapshotAsync(OpticalTemplate t, CancellationToken ct) =>
        Versioning.AddAsync(db, Versioning.OpticalTemplate, t.Id, "", SnapshotContent(t), currentUser.UserId ?? throw new UnauthorizedException(), ct);

    /// <summary>Sürüm içeriği (geçiş migration'ı aynı alanları yazar).</summary>
    public static object SnapshotContent(OpticalTemplate t) => new
    {
        t.Name, t.IsActive, t.StudentNoStart, t.StudentNoEnd, t.FullNameStart, t.FullNameEnd, t.BookletStart, t.BookletEnd,
        t.ExamTypeStart, t.ExamTypeEnd, t.AnswersStart, t.OptionCount, t.BlankMarker, t.MultipleMarker, t.Encoding
    };

    private IQueryable<OpticalTemplate> VisibleTemplates()
    {
        var query = db.OpticalTemplates.AsNoTracking();
        return currentUser.Roles.HasFlag(UserRoles.Dean) ? query : query.Where(t => t.IsActive);
    }

    private IQueryable<OpticalTemplateDto> ToDtos(IQueryable<OpticalTemplate> query) =>
        query.Select(t => new OpticalTemplateDto(
            t.Id, t.Name,
            t.StudentNoStart, t.StudentNoEnd,
            t.FullNameStart, t.FullNameEnd,
            t.BookletStart, t.BookletEnd,
            t.ExamTypeStart, t.ExamTypeEnd,
            t.AnswersStart, t.OptionCount,
            t.BlankMarker, t.MultipleMarker, t.Encoding,
            t.IsActive,
            db.Exams.Count(e => e.OpticalTemplateId == t.Id)));

    private async Task EnsureUniqueNameAsync(string name, Guid? excludeId, CancellationToken ct)
    {
        var lower = name.ToLower();
        if (await db.OpticalTemplates.AnyAsync(t => t.Name.ToLower() == lower && t.Id != excludeId, ct))
            throw new ConflictException("Bu isimde bir optik şablon zaten var.");
    }

    private static void Validate(OpticalTemplateRequest r)
    {
        if ((r.ExamTypeStart is null) != (r.ExamTypeEnd is null))
            throw new BadRequestException("Sınav türü alanı için başlangıç ve bitiş birlikte girilmeli.");

        var fields = new List<(string Name, int Start, int End)>
        {
            ("Öğrenci no", r.StudentNoStart, r.StudentNoEnd),
            ("Ad soyad", r.FullNameStart, r.FullNameEnd),
            ("Kitapçık", r.BookletStart, r.BookletEnd)
        };
        if (r.ExamTypeStart is { } ets && r.ExamTypeEnd is { } ete)
            fields.Add(("Sınav türü", ets, ete));

        foreach (var f in fields)
        {
            if (f.End < f.Start)
                throw new BadRequestException($"{f.Name}: bitiş konumu başlangıçtan küçük olamaz.");
            if (f.End >= r.AnswersStart)
                throw new BadRequestException($"{f.Name} alanı cevap alanından ({r.AnswersStart}) önce bitmeli.");
        }

        var ordered = fields.OrderBy(f => f.Start).ToList();
        for (var i = 1; i < ordered.Count; i++)
            if (ordered[i].Start <= ordered[i - 1].End)
                throw new BadRequestException($"{ordered[i - 1].Name} ve {ordered[i].Name} alanları çakışıyor.");

        if (r.BlankMarker == r.MultipleMarker)
            throw new BadRequestException("Boş ve çoklu işaret karakterleri farklı olmalı.");
        foreach (var marker in new[] { r.BlankMarker, r.MultipleMarker })
        {
            var c = char.ToUpperInvariant(marker[0]);
            if (c >= 'A' && c < 'A' + r.OptionCount)
                throw new BadRequestException($"'{marker}' bir seçenek harfi; işaret olarak kullanılamaz.");
        }

        if (!string.IsNullOrWhiteSpace(r.Encoding) && CanonicalEncoding(r.Encoding) is null)
            throw new BadRequestException($"Desteklenen karakter kodlamaları: {string.Join(", ", SupportedEncodings)}.");
    }

    private static string? CanonicalEncoding(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? null
            : SupportedEncodings.FirstOrDefault(e => e.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase));

    private static bool LayoutChanged(OpticalTemplate t, OpticalTemplateRequest r) =>
        t.StudentNoStart != r.StudentNoStart || t.StudentNoEnd != r.StudentNoEnd
        || t.FullNameStart != r.FullNameStart || t.FullNameEnd != r.FullNameEnd
        || t.BookletStart != r.BookletStart || t.BookletEnd != r.BookletEnd
        || t.ExamTypeStart != r.ExamTypeStart || t.ExamTypeEnd != r.ExamTypeEnd
        || t.AnswersStart != r.AnswersStart || t.OptionCount != r.OptionCount
        || t.BlankMarker != r.BlankMarker || t.MultipleMarker != r.MultipleMarker
        || t.Encoding != CanonicalEncoding(r.Encoding);

    private static void Apply(OpticalTemplate t, OpticalTemplateRequest r, string name)
    {
        t.Name = name;
        t.StudentNoStart = r.StudentNoStart;
        t.StudentNoEnd = r.StudentNoEnd;
        t.FullNameStart = r.FullNameStart;
        t.FullNameEnd = r.FullNameEnd;
        t.BookletStart = r.BookletStart;
        t.BookletEnd = r.BookletEnd;
        t.ExamTypeStart = r.ExamTypeStart;
        t.ExamTypeEnd = r.ExamTypeEnd;
        t.AnswersStart = r.AnswersStart;
        t.OptionCount = r.OptionCount;
        t.BlankMarker = r.BlankMarker;
        t.MultipleMarker = r.MultipleMarker;
        t.Encoding = CanonicalEncoding(r.Encoding);
        t.IsActive = r.IsActive;
    }
}
