using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Exams;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Grading;

/// <summary>
/// Kitapçık bazında cevap anahtarı. Taslak ve tamamlanmış sınavda düzenlenir; tamamlanmış sınavda
/// optik veri varsa anahtar değişince sonuçlar otomatik yeniden puanlanır.
/// </summary>
public class AnswerKeyService(IAppDbContext db, ExamAccess access, GradingService grading)
{
    private const int DefaultOptionCount = 5;

    public async Task<List<AnswerKeyDto>> ListAsync(Guid examId, CancellationToken ct)
    {
        var exam = await access.GetVisibleAsync(examId, ct);
        var keys = await grading.LoadKeysAsync(exam, ct);
        return keys.Values.OrderBy(k => k.Booklet)
            .Select(k => new AnswerKeyDto(k.Booklet, k.CorrectByPosition.ToList(), k.QuestionByPosition.ToList()))
            .ToList();
    }

    public async Task<AnswerKeyDto> SetAsync(Guid examId, string booklet, AnswerKeyRequest request, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(examId, ct);
        EnsureEditable(exam);
        booklet = NormalizeBooklet(exam, booklet);

        var optionCount = exam.OpticalTemplateId is { } templateId
            ? await db.OpticalTemplates.Where(t => t.Id == templateId).Select(t => t.OptionCount).FirstAsync(ct)
            : DefaultOptionCount;
        var answers = NormalizeAnswers(exam, request.Answers, optionCount);
        var order = NormalizeOrder(exam, booklet, request.QuestionOrder);

        var key = await db.AnswerKeys.Include(k => k.Items)
            .FirstOrDefaultAsync(k => k.ExamId == examId && k.Booklet == booklet, ct);
        if (key is null)
        {
            key = new AnswerKey { ExamId = examId, Booklet = booklet };
            db.AnswerKeys.Add(key);
        }

        var items = key.Items.ToDictionary(i => i.Position);
        for (var position = 1; position <= answers.Count; position++)
        {
            if (!items.TryGetValue(position, out var item))
            {
                item = new AnswerKeyItem { AnswerKeyId = key.Id, Position = position };
                key.Items.Add(item);
            }
            item.CorrectOptions = answers[position - 1];
        }
        foreach (var extra in key.Items.Where(i => i.Position > answers.Count).ToList())
            key.Items.Remove(extra);

        // Soru sırası: yalnızca A'dan farklı sıralar saklanır.
        // Aynı anahtarlı satır silinip eklenemeyeceği için satırlar yerinde güncellenir.
        var maps = await db.BookletQuestionMaps
            .Where(m => m.ExamId == examId && m.Booklet == booklet)
            .ToDictionaryAsync(m => m.Position, ct);
        var wanted = order ?? [];
        for (var position = 1; position <= wanted.Count; position++)
        {
            if (!maps.TryGetValue(position, out var map))
            {
                map = new BookletQuestionMap { ExamId = examId, Booklet = booklet, Position = position };
                db.BookletQuestionMaps.Add(map);
            }
            map.QuestionNumber = wanted[position - 1];
        }
        db.BookletQuestionMaps.RemoveRange(maps.Values.Where(m => m.Position > wanted.Count));

        await db.SaveChangesAsync(ct);
        await RegradeIfNeededAsync(exam, ct);

        var saved = (await grading.LoadKeysAsync(exam, ct))[booklet];
        return new AnswerKeyDto(saved.Booklet, saved.CorrectByPosition.ToList(), saved.QuestionByPosition.ToList());
    }

    public async Task DeleteAsync(Guid examId, string booklet, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(examId, ct);
        EnsureEditable(exam);
        booklet = NormalizeBooklet(exam, booklet);

        var key = await db.AnswerKeys.FirstOrDefaultAsync(k => k.ExamId == examId && k.Booklet == booklet, ct)
            ?? throw new NotFoundException("Bu kitapçığın cevap anahtarı yok.");
        db.AnswerKeys.Remove(key);
        db.BookletQuestionMaps.RemoveRange(
            await db.BookletQuestionMaps.Where(m => m.ExamId == examId && m.Booklet == booklet).ToListAsync(ct));

        await db.SaveChangesAsync(ct);
        await RegradeIfNeededAsync(exam, ct);
    }

    private async Task RegradeIfNeededAsync(Exam exam, CancellationToken ct)
    {
        if (exam.Status == ExamStatus.Completed && await db.OpticalRecords.AnyAsync(r => r.ExamId == exam.Id, ct))
            await grading.GradeAsync(exam, ct);
    }

    private static void EnsureEditable(Exam exam)
    {
        if (exam.Format != ExamFormat.MultipleChoice)
            throw new BadRequestException("Cevap anahtarı yalnızca çoktan seçmeli sınavlarda kullanılır.");
        if (exam.Status is not (ExamStatus.Draft or ExamStatus.Completed))
            throw new ConflictException("Kilitli ya da arşivlenmiş sınavın cevap anahtarı değiştirilemez.");
    }

    private static string NormalizeBooklet(Exam exam, string booklet)
    {
        var value = booklet.Trim().ToUpperInvariant();
        if (!GradingService.Booklets(exam).Contains(value))
            throw new BadRequestException(
                $"Geçersiz kitapçık. Bu sınavın kitapçıkları: {string.Join(", ", GradingService.Booklets(exam))}.");
        return value;
    }

    private static List<string> NormalizeAnswers(Exam exam, List<string> answers, int optionCount)
    {
        if (answers.Count != exam.QuestionCount)
            throw new BadRequestException($"Cevap anahtarında {exam.QuestionCount} soru olmalı (gelen: {answers.Count}).");

        var lastOption = (char)('A' + optionCount - 1);
        return answers.Select((raw, i) =>
        {
            var letters = (raw ?? string.Empty).Trim().ToUpperInvariant().Distinct().Order().ToArray();
            if (letters.Any(c => c < 'A' || c > lastOption))
                throw new BadRequestException($"{i + 1}. sıra: seçenekler A-{lastOption} arasında olmalı.");
            if (letters.Length > 1 && !exam.AllowMultipleCorrectOptions)
                throw new BadRequestException($"{i + 1}. sıra: bu sınavda her sorunun tek doğru cevabı olmalı.");
            return new string(letters);
        }).ToList();
    }

    /// <summary>A'dan farklı sıra varsa döner; aynı sıra ya da A kitapçığı için null.</summary>
    private static List<int>? NormalizeOrder(Exam exam, string booklet, List<int>? order)
    {
        if (order is null || order.Count == 0)
            return null;
        if (booklet == "A")
            throw new BadRequestException("A kitapçığı asıl sıradır; soru sırası verilmez.");

        var expected = Enumerable.Range(1, exam.QuestionCount);
        if (order.Count != exam.QuestionCount || !order.Order().SequenceEqual(expected))
            throw new BadRequestException($"Soru sırası 1'den {exam.QuestionCount}'e kadar her numarayı bir kez içermeli.");

        return order.SequenceEqual(expected) ? null : order;
    }
}
