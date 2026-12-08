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

public record ApprovalDetailDto(string Label, string Value);

public record ApprovalRequestDto(
    Guid Id, string Kind, string KindText, string Status, string StatusText, string Title,
    Guid RequestedByUserId, string RequestedBy, string? RequestNote, DateTime CreatedAt,
    string? DecidedBy, DateTime? DecidedAt, string? RejectionReason, Guid? ResultId,
    List<ApprovalDetailDto> Details, bool CanDecide, bool CanCancel);

public class ApprovalRejectRequest
{
    [Required, StringLength(1000, MinimumLength = 5)]
    public string Reason { get; init; } = string.Empty;
}

/// <summary>
/// Onay akışları. Öğretim elemanı ders açma talebi gönderir, kendi bölümünün Bölüm Başkanlığı onaylar; optik form
/// ekleme/değişiklik talebini fakültenin Dekanlığı onaylar. Onayda işlem, onaylayanın yetkisiyle mevcut servisler
/// üzerinden uygulanır (aynı doğrulamalar geçerlidir). Red gerekçesi zorunludur. Bekleyen talebi sahibi geri çekebilir.
/// Mevcut doğrudan işlemler (Bölüm Başkanlığının ders tanımlaması, Dekanlığın şablon düzenlemesi) aynen sürer.
/// </summary>
public class ApprovalService(
    IAppDbContext db, ICurrentUser currentUser, OrgScope org, CourseService courses, OpticalTemplateService templates,
    IAuditLogWriter? audit = null)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string KindText(ApprovalKind kind) => kind switch
    {
        ApprovalKind.CourseOpen => "Ders açma",
        ApprovalKind.OpticalTemplateChange => "Optik form",
        _ => kind.ToString()
    };

    public static string StatusText(ApprovalStatus status) => status switch
    {
        ApprovalStatus.Pending => "Onay bekliyor",
        ApprovalStatus.Approved => "Onaylandı",
        ApprovalStatus.Rejected => "Reddedildi",
        ApprovalStatus.Canceled => "Geri çekildi",
        _ => status.ToString()
    };

    // ---------- Talep ----------

    /// <summary>Ders açma talebi: ders, talep edenin bölümünde açılır; onaylanınca talep eden sorumlu öğretim elemanı olur.</summary>
    public async Task<ApprovalRequestDto> RequestCourseAsync(CourseRequest request, string? note, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException();
        if (!org.IsInstructor)
            throw new ForbiddenException("Ders açma talebini öğretim elemanı gönderir.");
        var me = await org.MeAsync(ct);
        if (me.DepartmentId is not { } departmentId)
            throw new BadRequestException("Hesabınız bir bölüme bağlı değil; ders talebi gönderilemez.");

        var term = await db.AcademicTerms.AsNoTracking().FirstOrDefaultAsync(t => t.Id == request.AcademicTermId, ct)
            ?? throw new BadRequestException("Akademik dönem bulunamadı.", nameof(request.AcademicTermId));
        if (term.Status != TermStatus.Open || term.FacultyId != me.FacultyId)
            throw new BadRequestException("Ders yalnızca fakültenin açık dönemine talep edilebilir.", nameof(request.AcademicTermId));
        var code = request.Code.Trim();
        if (await db.Courses.AnyAsync(c => c.Code == code && c.AcademicTermId == term.Id, ct))
            throw new ConflictException($"{code} kodlu ders bu dönemde zaten var.");
        if (await db.ApprovalRequests.AnyAsync(r => r.Kind == ApprovalKind.CourseOpen && r.Status == ApprovalStatus.Pending
                && r.DepartmentId == departmentId && r.Title.StartsWith(code + " "), ct))
            throw new ConflictException($"{code} için bekleyen bir ders açma talebi var.");

        var payload = new CourseRequest
        {
            Code = code, Name = request.Name.Trim(), Semester = request.Semester, Credit = request.Credit, Ects = request.Ects,
            AcademicTermId = term.Id, DepartmentId = departmentId, MidtermWeight = request.MidtermWeight
        };
        var entity = new ApprovalRequest
        {
            Kind = ApprovalKind.CourseOpen,
            RequestedByUserId = userId,
            DepartmentId = departmentId,
            FacultyId = me.FacultyId,
            Title = $"{payload.Code} {payload.Name}".Truncate(300),
            Payload = JsonSerializer.Serialize(payload, Json),
            RequestNote = Clean(note)
        };
        return await AddAsync(entity, ct);
    }

    /// <summary>Optik form talebi: yeni şablon (<paramref name="templateId"/> null) ya da var olan şablonda değişiklik.</summary>
    public async Task<ApprovalRequestDto> RequestOpticalTemplateAsync(Guid? templateId, OpticalTemplateRequest request, string? note, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException();
        var me = await org.MeAsync(ct);
        if (me.FacultyId is not { } facultyId)
            throw new BadRequestException("Hesabınız bir fakülteye bağlı değil; optik form talebi gönderilemez.");
        string? current = null;
        if (templateId is { } id)
            current = (await templates.GetAsync(id, ct)).Name;

        var entity = new ApprovalRequest
        {
            Kind = ApprovalKind.OpticalTemplateChange,
            RequestedByUserId = userId,
            DepartmentId = me.DepartmentId,
            FacultyId = facultyId,
            TargetId = templateId,
            Title = (current is null ? $"Yeni optik form: {request.Name.Trim()}" : $"Optik form değişikliği: {current}").Truncate(300),
            Payload = JsonSerializer.Serialize(request, Json),
            RequestNote = Clean(note)
        };
        return await AddAsync(entity, ct);
    }

    public async Task<ApprovalRequestDto> CancelAsync(Guid id, CancellationToken ct)
    {
        var entity = await db.ApprovalRequests.FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw new NotFoundException("Talep bulunamadı.");
        if (entity.RequestedByUserId != currentUser.UserId)
            throw new ForbiddenException("Talebi yalnızca gönderen geri çekebilir.");
        EnsurePending(entity);
        entity.Status = ApprovalStatus.Canceled;
        entity.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    // ---------- Karar ----------

    public async Task<ApprovalRequestDto> ApproveAsync(Guid id, CancellationToken ct)
    {
        var entity = await LoadDecidableAsync(id, ct);
        Guid? resultId;
        switch (entity.Kind)
        {
            case ApprovalKind.CourseOpen:
                var course = JsonSerializer.Deserialize<CourseRequest>(entity.Payload, Json)!;
                var created = await courses.CreateAsync(course, ct);
                await courses.AddInstructorAsync(created.Id, entity.RequestedByUserId, ct);
                resultId = created.Id;
                break;
            case ApprovalKind.OpticalTemplateChange:
                var template = JsonSerializer.Deserialize<OpticalTemplateRequest>(entity.Payload, Json)!;
                resultId = entity.TargetId is { } targetId
                    ? (await templates.UpdateAsync(targetId, template, ct)).Id
                    : (await templates.CreateAsync(template, ct)).Id;
                break;
            default:
                throw new BadRequestException("Bilinmeyen talep türü.");
        }

        entity.Status = ApprovalStatus.Approved;
        entity.ResultId = resultId;
        entity.DecidedByUserId = currentUser.UserId;
        entity.DecidedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await AuditAsync(entity, $"Onaylandı: {entity.Title}", ct);
        return await GetAsync(id, ct);
    }

    public async Task<ApprovalRequestDto> RejectAsync(Guid id, string? reason, CancellationToken ct)
    {
        var text = reason?.Trim() ?? "";
        if (text.Length < 5)
            throw new BadRequestException("Red gerekçesi en az 5 karakter olmalı.", nameof(ApprovalRejectRequest.Reason));
        var entity = await LoadDecidableAsync(id, ct);
        entity.Status = ApprovalStatus.Rejected;
        entity.RejectionReason = text.Truncate(1000);
        entity.DecidedByUserId = currentUser.UserId;
        entity.DecidedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await AuditAsync(entity, $"Reddedildi: {entity.Title}. Gerekçe: {entity.RejectionReason}", ct);
        return await GetAsync(id, ct);
    }

    // ---------- Listeler ----------

    /// <summary>Kullanıcının gönderdiği talepler (en yeni önce).</summary>
    public async Task<List<ApprovalRequestDto>> MineAsync(CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException();
        return await MapAsync(db.ApprovalRequests.AsNoTracking().Where(r => r.RequestedByUserId == userId), ct);
    }

    /// <summary>Kullanıcının karar verebileceği talepler: bekleyenler ve sonuçlananlar (yetki alanında).</summary>
    public async Task<List<ApprovalRequestDto>> InboxAsync(bool pendingOnly, CancellationToken ct)
    {
        var query = await DecidableQueryAsync(ct);
        if (pendingOnly)
            query = query.Where(r => r.Status == ApprovalStatus.Pending);
        return await MapAsync(query, ct);
    }

    public async Task<int> PendingCountAsync(CancellationToken ct) =>
        await (await DecidableQueryAsync(ct)).CountAsync(r => r.Status == ApprovalStatus.Pending, ct);

    public async Task<ApprovalRequestDto> GetAsync(Guid id, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException();
        var decidable = await DecidableQueryAsync(ct);
        var query = db.ApprovalRequests.AsNoTracking()
            .Where(r => r.Id == id && (r.RequestedByUserId == userId || decidable.Any(d => d.Id == r.Id)));
        return (await MapAsync(query, ct)).FirstOrDefault() ?? throw new NotFoundException("Talep bulunamadı.");
    }

    // ---------- Yardımcılar ----------

    private async Task<IQueryable<ApprovalRequest>> DecidableQueryAsync(CancellationToken ct)
    {
        var me = await org.MeAsync(ct);
        var headDepartment = org.IsDepartmentHead ? me.DepartmentId : null;
        var deanFaculty = org.IsDean ? me.FacultyId : null;
        return db.ApprovalRequests.AsNoTracking().Where(r =>
            (r.Kind == ApprovalKind.CourseOpen && headDepartment != null && r.DepartmentId == headDepartment)
            || (r.Kind == ApprovalKind.OpticalTemplateChange && deanFaculty != null && r.FacultyId == deanFaculty));
    }

    private async Task<ApprovalRequest> LoadDecidableAsync(Guid id, CancellationToken ct)
    {
        var entity = await db.ApprovalRequests.FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw new NotFoundException("Talep bulunamadı.");
        var allowed = entity.Kind switch
        {
            ApprovalKind.CourseOpen => entity.DepartmentId is { } d && await org.IsHeadOfAsync(d, ct),
            ApprovalKind.OpticalTemplateChange => entity.FacultyId is { } f && await org.IsDeanOfAsync(f, ct),
            _ => false
        };
        if (!allowed)
            throw new ForbiddenException(entity.Kind == ApprovalKind.CourseOpen
                ? "Ders açma talebini bölümün Bölüm Başkanlığı onaylar."
                : "Optik form talebini fakültenin Dekanlığı onaylar.");
        EnsurePending(entity);
        return entity;
    }

    private static void EnsurePending(ApprovalRequest entity)
    {
        if (entity.Status != ApprovalStatus.Pending)
            throw new ConflictException($"Talep zaten sonuçlanmış ({StatusText(entity.Status)}).");
    }

    private async Task<ApprovalRequestDto> AddAsync(ApprovalRequest entity, CancellationToken ct)
    {
        db.ApprovalRequests.Add(entity);
        await db.SaveChangesAsync(ct);
        await AuditAsync(entity, $"Talep gönderildi: {entity.Title}", ct);
        return await GetAsync(entity.Id, ct);
    }

    private async Task<List<ApprovalRequestDto>> MapAsync(IQueryable<ApprovalRequest> query, CancellationToken ct)
    {
        var rows = await query.OrderBy(r => r.Status == ApprovalStatus.Pending ? 0 : 1).ThenByDescending(r => r.CreatedAt)
            .Take(200)
            .Select(r => new
            {
                Entity = r, RequestedBy = r.RequestedByUser.FullName,
                DecidedBy = db.Users.Where(u => u.Id == r.DecidedByUserId).Select(u => u.FullName).FirstOrDefault()
            })
            .ToListAsync(ct);

        var termIds = new HashSet<Guid>();
        var parsed = rows.ToDictionary(x => x.Entity.Id, x => x.Entity.Kind == ApprovalKind.CourseOpen
            ? (object?)JsonSerializer.Deserialize<CourseRequest>(x.Entity.Payload, Json)
            : JsonSerializer.Deserialize<OpticalTemplateRequest>(x.Entity.Payload, Json));
        foreach (var c in parsed.Values.OfType<CourseRequest>())
            termIds.Add(c.AcademicTermId);
        var terms = await db.AcademicTerms.AsNoTracking().Where(t => termIds.Contains(t.Id))
            .ToDictionaryAsync(t => t.Id, t => $"{t.Year} {CourseScope.SeasonName(t.Season)}", ct);

        var result = new List<ApprovalRequestDto>();
        foreach (var x in rows)
        {
            var r = x.Entity;
            var canDecide = r.Status == ApprovalStatus.Pending && r.Kind switch
            {
                ApprovalKind.CourseOpen => r.DepartmentId is { } d && await org.IsHeadOfAsync(d, ct),
                ApprovalKind.OpticalTemplateChange => r.FacultyId is { } f && await org.IsDeanOfAsync(f, ct),
                _ => false
            };
            result.Add(new ApprovalRequestDto(r.Id, r.Kind.ToString(), KindText(r.Kind), r.Status.ToString(), StatusText(r.Status),
                r.Title, r.RequestedByUserId, x.RequestedBy, r.RequestNote, r.CreatedAt, x.DecidedBy, r.DecidedAt, r.RejectionReason,
                r.ResultId, Details(parsed[r.Id], terms), canDecide,
                r.Status == ApprovalStatus.Pending && r.RequestedByUserId == currentUser.UserId));
        }
        return result;
    }

    private static List<ApprovalDetailDto> Details(object? payload, Dictionary<Guid, string> terms) => payload switch
    {
        CourseRequest c =>
        [
            new("Ders kodu", c.Code), new("Ders adı", c.Name),
            new("Dönem", terms.GetValueOrDefault(c.AcademicTermId, "—")),
            new("Yarıyıl", c.Semester?.ToString() ?? "—"), new("Kredi", c.Credit?.ToString("0.#") ?? "—"),
            new("AKTS", c.Ects?.ToString("0.#") ?? "—")
        ],
        OpticalTemplateRequest t =>
        [
            new("Şablon adı", t.Name),
            new("Öğrenci no", $"{t.StudentNoStart}-{t.StudentNoEnd}"),
            new("Ad soyad", $"{t.FullNameStart}-{t.FullNameEnd}"),
            new("Kitapçık", $"{t.BookletStart}-{t.BookletEnd}"),
            new("Cevaplar başlangıcı", t.AnswersStart.ToString()),
            new("Seçenek sayısı", t.OptionCount.ToString()),
            new("Aktif", t.IsActive ? "Evet" : "Hayır")
        ],
        _ => []
    };

    private static string? Clean(string? note) => note?.Trim() is { Length: > 0 } n ? n.Truncate(1000) : null;

    private Task AuditAsync(ApprovalRequest entity, string summary, CancellationToken ct) => audit is null
        ? Task.CompletedTask
        : audit.WriteAsync(new AuditEntry(currentUser.UserId, currentUser.Email ?? "system", AuditActions.Update,
            nameof(ApprovalRequest), entity.Id, summary, currentUser.IpAddress), ct);
}
