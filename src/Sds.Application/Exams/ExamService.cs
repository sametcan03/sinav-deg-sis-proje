using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Grading;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Exams;

/// <summary>
/// Sınav yönetimi. Okuma ders kapsamına tabidir; değişiklik yalnızca derse atanmış öğretim elemanına açıktır.
/// Kilitli sınavın kilidini açma ve arşivleme fakültenin Dekanlık Yönetimindedir.
/// Durum akışı: Taslak → Tamamlandı → Kilitli → Arşiv. Taslak ve tamamlanmış sınav düzenlenebilir; değişiklik
/// sonuçları etkiliyorsa yeniden puanlanır. Kilitli ve arşivlenmiş sınav değiştirilemez.
/// </summary>
public class ExamService(
    IAppDbContext db, ICurrentUser currentUser, CourseScope scope, ExamAccess access, GradingService grading,
    OpticalImportService optical)
{
    // exam_questions.max_points: numeric(8,4)
    private const int PointDecimals = 4;

    // ---------- Okuma (kapsama tabi) ----------

    public async Task<List<ExamDto>> ListAsync(Guid? courseId, CancellationToken ct)
    {
        var query = await access.VisibleExamsAsync(ct);
        if (courseId is { } cid)
            query = query.Where(e => e.CourseId == cid);

        return await ToDtosAsync(query.OrderByDescending(e => e.ExamDate).ThenBy(e => e.Name), withQuestions: false, ct);
    }

    public async Task<ExamDto> GetAsync(Guid id, CancellationToken ct)
    {
        var query = await access.VisibleExamsAsync(ct);
        var dtos = await ToDtosAsync(query.Where(e => e.Id == id), withQuestions: true, ct);
        // Görülemeyen sınav ile olmayan sınav aynı cevabı verir: varlığı sızdırılmaz.
        return dtos.FirstOrDefault() ?? throw new NotFoundException("Sınav bulunamadı.");
    }

    // ---------- Oluşturma / düzenleme ----------

    public async Task<ExamDto> CreateAsync(CreateExamRequest request, CancellationToken ct)
    {
        var visible = await scope.VisibleCoursesAsync(ct);
        if (!await visible.AnyAsync(c => c.Id == request.CourseId, ct))
            throw new BadRequestException("Ders bulunamadı.");
        await scope.EnsureTermOpenAsync(request.CourseId, ct);
        if (!await scope.CanManageAsync(request.CourseId, ct))
            throw new ForbiddenException("Yalnızca derse atanmış öğretim elemanı sınav oluşturabilir.");

        await ValidateAsync(request, currentTemplateId: null, ct);
        await EnsureOrderAsync(request.CourseId, request.Type, ct);

        var exam = new Exam
        {
            CourseId = request.CourseId,
            CreatedByUserId = currentUser.UserId
                ?? throw new UnauthorizedException(),
            Status = ExamStatus.Draft
        };
        Apply(exam, request);
        db.Exams.Add(exam);
        SyncQuestions(exam, []);

        await db.SaveChangesAsync(ct);
        return await LoadAsync(exam.Id, ct);
    }

    public async Task<ExamDto> UpdateAsync(Guid id, ExamRequest request, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(id, ct);
        ExamRules.EnsureGradable(exam);
        await ValidateAsync(request, exam.OpticalTemplateId, ct);
        if (request.Format != exam.Format && await HasDataAsync(id, ct))
            throw new BadRequestException("Veri yüklenmiş sınavın biçimi (çoktan seçmeli / açık uçlu / karma) değiştirilemez.", "Format");
        if (exam.Format == ExamFormat.Mixed && request.Format == ExamFormat.Mixed
            && (request.MultipleChoiceCount != exam.MultipleChoiceCount || request.QuestionCount != exam.QuestionCount)
            && await HasDataAsync(id, ct))
            throw new BadRequestException(
                "Veri yüklenmiş karma sınavda soru sayısı ve çoktan seçmeli kısmın büyüklüğü değiştirilemez (puanlar başka sorulara kayar).",
                "MultipleChoiceCount");

        var questionCountChanged = request.QuestionCount != exam.QuestionCount
            || (request.Format == ExamFormat.Mixed ? request.MultipleChoiceCount : null) != exam.MultipleChoiceCount;
        var templateChanged = request.OpticalTemplateId != exam.OpticalTemplateId;
        Apply(exam, request);
        var questions = await db.ExamQuestions.Where(q => q.ExamId == id).ToListAsync(ct);
        SyncQuestions(exam, questions);

        // Cevap anahtarı soru sayısına bağlıdır: sayı değişince anahtarlar silinir; azalan kitapçıkların anahtarı da.
        var booklets = GradingService.Booklets(exam).ToList();
        db.AnswerKeys.RemoveRange(await db.AnswerKeys
            .Where(k => k.ExamId == id && (questionCountChanged || !booklets.Contains(k.Booklet))).ToListAsync(ct));
        db.BookletQuestionMaps.RemoveRange(await db.BookletQuestionMaps
            .Where(m => m.ExamId == id && (questionCountChanged || !booklets.Contains(m.Booklet))).ToListAsync(ct));

        await db.SaveChangesAsync(ct);
        if (questionCountChanged || templateChanged)
            await optical.ReparseAsync(exam, ct);
        await AfterQuestionsChangedAsync(exam, ct);
        return await LoadAsync(id, ct);
    }

    /// <summary>Soru listesini bütün olarak kaydeder (1..QuestionCount, her numara bir kez).</summary>
    public async Task<ExamDto> SetQuestionsAsync(Guid id, ExamQuestionsRequest request, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(id, ct);
        ExamRules.EnsureGradable(exam);

        var items = request.Questions;
        var numbers = items.Select(q => q.Number).ToHashSet();
        if (items.Count != exam.QuestionCount || numbers.Count != items.Count
            || numbers.Any(n => n < 1 || n > exam.QuestionCount))
            throw new BadRequestException(
                $"Sorular 1'den {exam.QuestionCount}'e kadar numaralanmalı ve her numara bir kez yer almalı.");

        if (!exam.DistributePointsDynamically)
        {
            if (items.Any(q => q.MaxPoints is not > 0 || decimal.Round(q.MaxPoints.Value, PointDecimals) != q.MaxPoints))
                throw new BadRequestException(
                    $"Her sorunun puanı sıfırdan büyük olmalı (en fazla {PointDecimals} ondalık).");
            var total = items.Sum(q => q.MaxPoints!.Value);
            if (total != exam.MaxScore)
                throw new BadRequestException(
                    $"Soru puanlarının toplamı ({total}) sınavın toplam puanına ({exam.MaxScore}) eşit olmalı.");
        }

        var existing = await db.ExamQuestions.Where(q => q.ExamId == id).ToDictionaryAsync(q => q.Number, ct);
        foreach (var item in items)
        {
            if (!existing.TryGetValue(item.Number, out var question))
            {
                question = new ExamQuestion { ExamId = id, Number = item.Number };
                db.ExamQuestions.Add(question);
                existing[item.Number] = question;
            }
            question.Text = string.IsNullOrWhiteSpace(item.Text) ? null : item.Text.Trim();
            if (!exam.DistributePointsDynamically)
                question.MaxPoints = item.MaxPoints!.Value;
        }
        SyncQuestions(exam, existing.Values.ToList());

        await db.SaveChangesAsync(ct);
        await AfterQuestionsChangedAsync(exam, ct);
        return await LoadAsync(id, ct);
    }

    /// <summary>Soft delete: kilitli ya da arşivlenmiş sınav silinemez.</summary>
    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(id, ct);
        ExamRules.EnsureGradable(exam);

        exam.IsDeleted = true;
        exam.DeletedAt = DateTime.UtcNow;
        exam.DeletedByUserId = currentUser.UserId;
        await db.SaveChangesAsync(ct);
    }

    // ---------- Durum geçişleri ----------

    /// <summary>Taslak → Tamamlandı. Sorular eksiksiz ve puan toplamı tutarlı olmalı.</summary>
    public async Task<ExamDto> CompleteAsync(Guid id, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(id, ct);
        EnsureStatus(exam, ExamStatus.Draft, "Yalnızca taslak sınav tamamlanabilir.");

        var stats = await QuestionStatsAsync([id], ct);
        if (!QuestionsReady(exam, stats.GetValueOrDefault(id)))
            throw new BadRequestException(
                "Sınav tamamlanamaz: tüm sorular girilmeli ve puan toplamı sınavın toplam puanına eşit olmalı.");

        exam.Status = ExamStatus.Completed;
        await db.SaveChangesAsync(ct);

        // Taslakta sorular değişmiş olabilir; yüklenmiş optik veri varsa sonuçlar yeniden hesaplanır.
        if (await db.OpticalRecords.AnyAsync(r => r.ExamId == id, ct))
            await grading.GradeAsync(exam, ct);
        return await LoadAsync(id, ct);
    }

    /// <summary>Tamamlandı → Taslak (düzeltme için).</summary>
    public async Task<ExamDto> ReopenAsync(Guid id, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(id, ct);
        EnsureStatus(exam, ExamStatus.Completed, "Yalnızca tamamlanmış sınav taslağa döndürülebilir.");

        exam.Status = ExamStatus.Draft;
        await db.SaveChangesAsync(ct);
        return await LoadAsync(id, ct);
    }

    /// <summary>Tamamlandı → Kilitli. Kilitli sınavda hiçbir değişiklik yapılamaz.</summary>
    public async Task<ExamDto> LockAsync(Guid id, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(id, ct);
        EnsureStatus(exam, ExamStatus.Completed, "Yalnızca tamamlanmış sınav kilitlenebilir.");

        exam.Status = ExamStatus.Locked;
        exam.LockedAt = DateTime.UtcNow;
        exam.LockedByUserId = currentUser.UserId;
        await db.SaveChangesAsync(ct);
        return await LoadAsync(id, ct);
    }

    /// <summary>Kilitli → Tamamlandı. Yalnızca fakültenin Dekanlık Yönetimi.</summary>
    public async Task<ExamDto> UnlockAsync(Guid id, CancellationToken ct)
    {
        var exam = await access.GetForDeanAsync(id, ct);
        EnsureStatus(exam, ExamStatus.Locked, "Yalnızca kilitli sınavın kilidi açılabilir.");

        exam.Status = ExamStatus.Completed;
        exam.LockedAt = null;
        exam.LockedByUserId = null;
        await db.SaveChangesAsync(ct);
        return await LoadAsync(id, ct);
    }

    /// <summary>Kilitli → Arşiv. Yalnızca fakültenin Dekanlık Yönetimi; geri alınamaz.</summary>
    public async Task<ExamDto> ArchiveAsync(Guid id, ArchiveExamRequest request, CancellationToken ct)
    {
        var exam = await access.GetForDeanAsync(id, ct);
        EnsureStatus(exam, ExamStatus.Locked, "Yalnızca kilitli sınav arşivlenebilir.");

        exam.Status = ExamStatus.Archived;
        exam.ArchivedAt = DateTime.UtcNow;
        exam.ArchiveReference = request.Reference.Trim();
        await db.SaveChangesAsync(ct);
        return await LoadAsync(id, ct);
    }

    // ---------- Yardımcılar ----------

    /// <summary>
    /// Sınav sırası: final ancak vize tamamlandıktan, bütünleme ancak vize ve final tamamlandıktan sonra açılır.
    /// "Tamamlandı" taslak dışındaki her durumdur (tamamlandı, kilitli, arşiv).
    /// </summary>
    public async Task<HashSet<ExamType>> CompletedTypesAsync(Guid courseId, CancellationToken ct) =>
        (await db.Exams.AsNoTracking()
            .Where(e => e.CourseId == courseId && e.Status != ExamStatus.Draft)
            .Select(e => e.Type).Distinct().ToListAsync(ct)).ToHashSet();

    public static string? OrderBlocker(ExamType type, HashSet<ExamType> completed) => type switch
    {
        ExamType.Final when !completed.Contains(ExamType.Midterm) =>
            "Final sınavı, vize sınavı tamamlandıktan sonra girilebilir.",
        ExamType.Makeup when !completed.Contains(ExamType.Midterm) || !completed.Contains(ExamType.Final) =>
            "Bütünleme sınavı, vize ve final sınavları tamamlandıktan sonra girilebilir.",
        _ => null
    };

    private async Task EnsureOrderAsync(Guid courseId, ExamType type, CancellationToken ct)
    {
        if (type != ExamType.Midterm && OrderBlocker(type, await CompletedTypesAsync(courseId, ct)) is { } message)
            throw new BadRequestException(message, "Type");
    }

    /// <summary>
    /// Sorular (sayı/puan) değiştikten sonra: tamamlanmış sınavda sorular artık eksikse sınav taslağa döner;
    /// sonuç varsa yeniden puanlanır.
    /// </summary>
    private async Task AfterQuestionsChangedAsync(Exam exam, CancellationToken ct)
    {
        if (exam.Status == ExamStatus.Completed
            && !QuestionsReady(exam, (await QuestionStatsAsync([exam.Id], ct)).GetValueOrDefault(exam.Id)))
        {
            exam.Status = ExamStatus.Draft;
            await db.SaveChangesAsync(ct);
        }
        if (await HasDataAsync(exam.Id, ct))
            await grading.GradeAsync(exam, ct);
    }

    private async Task<bool> HasDataAsync(Guid examId, CancellationToken ct) =>
        await db.OpticalRecords.AnyAsync(r => r.ExamId == examId, ct)
        || await db.ExamResults.AnyAsync(r => r.ExamId == examId, ct)
        || await db.ExamStudents.AnyAsync(s => s.ExamId == examId, ct);

    private static void EnsureStatus(Exam exam, ExamStatus expected, string message)
    {
        if (exam.Status != expected)
            throw new ConflictException(message);
    }

    /// <param name="currentTemplateId">Sınavın mevcut şablonu; değişmediyse pasife alınmış olsa da kabul edilir.</param>
    private async Task ValidateAsync(ExamRequest request, Guid? currentTemplateId, CancellationToken ct)
    {
        if (!Enum.IsDefined(request.Type))
            throw new BadRequestException("Geçersiz sınav bileşeni (Midterm, Final, Makeup, Project, Homework, Practice, Quiz).", nameof(request.Type));
        if (!Enum.IsDefined(request.Format))
            throw new BadRequestException("Geçersiz sınav biçimi (MultipleChoice, OpenEnded, Mixed).");
        if (request.Format == ExamFormat.Mixed)
        {
            if (request.MultipleChoiceCount is not { } k || k < 1 || k >= request.QuestionCount)
                throw new BadRequestException("Karma sınavda çoktan seçmeli soru sayısı 1 ile toplam soru sayısının bir eksiği arasında olmalı.",
                    "MultipleChoiceCount");
        }
        else if (request.MultipleChoiceCount is not null)
            throw new BadRequestException("Çoktan seçmeli soru sayısı yalnızca karma sınavda verilir.", "MultipleChoiceCount");
        if (decimal.Round(request.MaxScore, 2) != request.MaxScore)
            throw new BadRequestException("Toplam puan en fazla 2 ondalık basamak içerebilir.", "MaxScore");

        if (request.Format == ExamFormat.OpenEnded)
        {
            if (request.BookletCount != 1)
                throw new BadRequestException("Klasik sınavda kitapçık sayısı 1 olmalı.", "BookletCount");
            if (request.AllowMultipleCorrectOptions)
                throw new BadRequestException("Çoklu doğru seçenek yalnızca çoktan seçmeli sınavda kullanılabilir.");
            if (request.OpticalTemplateId is not null)
                throw new BadRequestException("Optik şablon yalnızca çoktan seçmeli sınavda kullanılabilir.");
        }

        if (request.OpticalTemplateId is { } templateId && templateId != currentTemplateId
            && !await db.OpticalTemplates.AnyAsync(t => t.Id == templateId && t.IsActive, ct))
            throw new BadRequestException("Optik şablon bulunamadı ya da aktif değil.", "OpticalTemplateId");
    }

    private static void Apply(Exam exam, ExamRequest request)
    {
        exam.Name = request.Name.Trim();
        exam.ExamDate = request.ExamDate;
        exam.Type = request.Type;
        exam.Format = request.Format;
        exam.QuestionCount = request.QuestionCount;
        exam.MultipleChoiceCount = request.Format == ExamFormat.Mixed ? request.MultipleChoiceCount : null;
        exam.MaxScore = request.MaxScore;
        exam.BookletCount = request.BookletCount;
        exam.DistributePointsDynamically = request.DistributePointsDynamically;
        exam.AllowMultipleCorrectOptions = request.AllowMultipleCorrectOptions;
        exam.OpticalTemplateId = request.OpticalTemplateId;
    }

    /// <summary>
    /// Soru sayısı dışında kalan soruları siler. Dinamik dağıtımda eksik soruları ekler ve
    /// puanları eşit dağıtır (yuvarlama farkı son soruya yazılır, toplam her zaman tam tutar).
    /// </summary>
    private void SyncQuestions(Exam exam, List<ExamQuestion> questions)
    {
        foreach (var extra in questions.Where(q => q.Number > exam.QuestionCount).ToList())
        {
            db.ExamQuestions.Remove(extra);
            questions.Remove(extra);
        }

        if (!exam.DistributePointsDynamically)
            return;

        var byNumber = questions.ToDictionary(q => q.Number);
        var share = decimal.Round(exam.MaxScore / exam.QuestionCount, PointDecimals, MidpointRounding.ToZero);
        for (var number = 1; number <= exam.QuestionCount; number++)
        {
            if (!byNumber.TryGetValue(number, out var question))
            {
                question = new ExamQuestion { ExamId = exam.Id, Number = number };
                db.ExamQuestions.Add(question);
            }
            question.MaxPoints = number < exam.QuestionCount
                ? share
                : exam.MaxScore - share * (exam.QuestionCount - 1);
        }
    }

    private record QuestionStats(int Count, decimal Total, decimal MinPoints, int MaxNumber);

    /// <summary>Numaralar 1..N aralığında ve tekil (unique index) olduğundan sayı + toplam kontrolü yeterlidir.</summary>
    private static bool QuestionsReady(Exam exam, QuestionStats? stats) =>
        stats is not null
        && stats.Count == exam.QuestionCount
        && stats.MaxNumber <= exam.QuestionCount
        && stats.MinPoints > 0
        && stats.Total == exam.MaxScore;

    private async Task<Dictionary<Guid, QuestionStats>> QuestionStatsAsync(List<Guid> examIds, CancellationToken ct) =>
        await db.ExamQuestions.AsNoTracking()
            .Where(q => examIds.Contains(q.ExamId))
            .GroupBy(q => q.ExamId)
            .Select(g => new
            {
                ExamId = g.Key,
                Stats = new QuestionStats(g.Count(), g.Sum(q => q.MaxPoints), g.Min(q => q.MaxPoints), g.Max(q => q.Number))
            })
            .ToDictionaryAsync(x => x.ExamId, x => x.Stats, ct);

    private async Task<ExamDto> LoadAsync(Guid id, CancellationToken ct) =>
        (await ToDtosAsync(db.Exams.AsNoTracking().Where(e => e.Id == id), withQuestions: true, ct)).First();

    private async Task<List<ExamDto>> ToDtosAsync(IQueryable<Exam> query, bool withQuestions, CancellationToken ct)
    {
        var exams = await query
            .Select(e => new
            {
                Exam = e,
                CourseCode = e.Course.Code,
                CourseName = e.Course.Name,
                TemplateName = e.OpticalTemplate != null ? e.OpticalTemplate.Name : null,
                CreatedByName = e.CreatedByUser.FullName
            })
            .ToListAsync(ct);

        var ids = exams.Select(x => x.Exam.Id).ToList();
        var stats = await QuestionStatsAsync(ids, ct);
        var questions = withQuestions
            ? (await db.ExamQuestions.AsNoTracking().Where(q => ids.Contains(q.ExamId)).ToListAsync(ct))
                .ToLookup(q => q.ExamId)
            : null;

        var manageable = await scope.ManageableCourseIdsAsync(
            exams.Select(x => x.Exam.CourseId).Distinct().ToList(), ct);

        return exams.Select(x =>
        {
            var e = x.Exam;
            return new ExamDto(
                e.Id, e.CourseId, x.CourseCode, x.CourseName,
                e.Name, e.ExamDate, e.Type.ToString(), e.Format.ToString(), e.Status.ToString(),
                e.QuestionCount, e.MaxScore, e.BookletCount,
                e.DistributePointsDynamically, e.AllowMultipleCorrectOptions,
                e.OpticalTemplateId, x.TemplateName,
                x.CreatedByName, e.CreatedAt, e.LockedAt,
                e.ArchivedAt, e.ArchiveReference,
                QuestionsReady(e, stats.GetValueOrDefault(e.Id)),
                manageable.Contains(e.CourseId) && e.Status != ExamStatus.Archived,
                questions?[e.Id].OrderBy(q => q.Number)
                    .Select(q => new ExamQuestionDto(q.Id, q.Number, q.MaxPoints, q.Text, q.Topic))
                    .ToList(), e.MultipleChoiceCount,
                e.AnswerKeyVersions is { } v ? System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, int>>(v) : null,
                e.OpticalTemplateVersion);
        }).ToList();
    }
}
