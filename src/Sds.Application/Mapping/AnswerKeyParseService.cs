using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Exams;
using Sds.Application.Grading;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Mapping;

/// <param name="Answer">Doğru şık (A, B, ...); okunamadıysa null.</param>
/// <param name="Points">Soru puanı; kağıtta yoksa null (dinamik dağıtımda gerekmez).</param>
/// <param name="Issues">Bu sorudaki okunamayan kısımlar (öğretim elemanı düzeltmeli).</param>
/// <param name="Media">Soruda korunan özel içerik: Görsel, Tablo, Denklem, Kod (metinde [Görsel: ...], LaTeX, kod bloğu, Markdown tablo).</param>
public record DraftQuestionDto(int Number, string? Text, List<string> Options, string? Answer, decimal? Points, List<string> Issues,
    List<string>? Media = null);

/// <param name="Status">Draft (onay bekliyor) ya da Approved (anahtar olarak kaydedildi).</param>
/// <param name="Source">Ai (yapay zekâ ayrıştırdı) ya da Edited (öğretim elemanı düzeltti).</param>
/// <param name="Model">Ayrıştıran yapay zekâ modeli ve sürümü (yönerge: kullanılan model kaydedilir).</param>
/// <param name="KeyVersion">Onaylanınca yazılan cevap anahtarı sürümü (A kitapçığı).</param>
public record AnswerKeyDraftDto(Guid ExamId, int Version, string Status, string Source, List<DraftQuestionDto> Questions,
    List<string> Warnings, string CreatedBy, DateTime CreatedAt, string? Model = null, int? KeyVersion = null);

public class DraftQuestionEdit
{
    public int Number { get; init; }
    public string? Answer { get; init; }
    public decimal? Points { get; init; }
    public string? Text { get; init; }

    /// <summary>Şıkların düzeltilmiş metinleri (A'dan sırayla); verilmezse değişmez.</summary>
    public List<string>? Options { get; init; }
}

public class AnswerKeyDraftRequest
{
    public List<DraftQuestionEdit> Questions { get; init; } = [];
}

/// <summary>
/// 4.1 Soru dosyasından cevap anahtarı ayrıştırma (kabul kriteri 5). Yapay zekâ sınav kağıdından soru numarası, metin,
/// şıklar, doğru cevap ve puanı çıkarır; okunamayan kısım boş bırakılıp soruda bildirilir. Sonuç bir taslaktır ve puanlamayı
/// etkilemez. Öğretim elemanı yanlış ayrıştırılanı düzeltir (her düzeltme yeni taslak sürümü), eksik kalmayınca onaylar;
/// anahtar ancak onayla kesinleşir (A kitapçığı). Taslak geçmişi <c>surum_kayitlari</c>'nda saklanır.
/// </summary>
public class AnswerKeyParseService(
    IAppDbContext db, ICurrentUser currentUser, ExamAccess access, ExamPaperService papers, IAiClient ai, AnswerKeyService keys)
{
    public const string DraftKind = "AnswerKeyDraft";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public const string MediaImage = "Görsel", MediaTable = "Tablo", MediaEquation = "Denklem", MediaCode = "Kod";
    private static readonly string[] MediaKinds = [MediaImage, MediaTable, MediaEquation, MediaCode];

    /// <param name="Notes">Ayrıştırmanın genel notları (ör. kağıtta beklenmeyen soru numarası; uydurulmuş olabilir, alınmadı).</param>
    private record Draft(string Status, string Source, List<DraftQuestionDto> Questions, string? Model = null,
        List<string>? Notes = null, int? KeyVersion = null);

    public async Task<AnswerKeyDraftDto?> GetAsync(Guid examId, CancellationToken ct)
    {
        await access.GetVisibleAsync(examId, ct);
        return await LatestAsync(examId, ct);
    }

    public async Task<AnswerKeyDraftDto> ParseAsync(Guid examId, CancellationToken ct)
    {
        var exam = await LoadAsync(examId, ct);
        if (!ai.IsConfigured)
            throw new ServiceUnavailableException("Yapay zeka yapılandırılmamış; cevap anahtarını elle girebilirsiniz.");
        var paper = await papers.LoadAsync(examId, ct) ?? throw new BadRequestException("Önce soru dosyasını (sınav kağıdı) yükleyin.");
        var sendPdf = ai.SupportsPdf && paper.File.ContentType == "application/pdf";
        if (!sendPdf && paper.Text.Trim().Length == 0)
            throw new BadRequestException("Soru dosyasından metin çıkarılamadı (taranmış PDF olabilir).");

        var count = ExamRules.McCount(exam);
        var optionCount = await OptionCountAsync(exam, ct);
        AiResponse response;
        try
        {
            var request = new AiRequest(SystemPrompt, BuildPrompt(exam, count, optionCount, sendPdf ? null : paper.Text),
                sendPdf ? [new AiDocument("application/pdf", paper.Data, paper.File.OriginalFileName)] : [], Schema);
            response = await ai.CompleteAsync(AiPrivacy.Redact(request, await AiPrivacy.StudentsAsync(db, examId, ct)), ct);
        }
        catch (AiUnavailableException ex)
        {
            throw new ServiceUnavailableException(ex.Message);
        }

        ParsedResult parsed;
        try
        {
            parsed = JsonSerializer.Deserialize<ParsedResult>(response.Text, Json) ?? throw new JsonException("Boş yanıt");
        }
        catch (JsonException)
        {
            throw new ServiceUnavailableException("Yapay zeka yanıtı beklenen biçimde değil; tekrar deneyin.");
        }

        // Uydurma önlemi: 1..k dışındaki numaralar ve tekrarlar alınmaz, bildirilir.
        var notes = new List<string>();
        var outside = parsed.Questions.Select(q => q.Number).Where(n => n < 1 || n > count).Distinct().Order().ToList();
        if (outside.Count > 0)
            notes.Add($"Yapay zekâ sınavda olmayan soru numaraları döndürdü ({string.Join(", ", outside)}); alınmadı.");
        var repeated = parsed.Questions.GroupBy(q => q.Number).Where(g => g.Count() > 1).Select(g => g.Key).Order().ToList();
        if (repeated.Count > 0)
            notes.Add($"Aynı numara birden çok kez döndü ({string.Join(", ", repeated)}); ilki alındı.");

        var byNumber = parsed.Questions.GroupBy(q => q.Number).ToDictionary(g => g.Key, g => g.First());
        var questions = Enumerable.Range(1, count).Select(n => byNumber.TryGetValue(n, out var q)
            ? Check(exam, optionCount, n, Clean(q.Text, 4000), q.Options.Select(o => o.Trim()).Where(o => o.Length > 0).ToList(),
                q.Answer, q.Points, q.Media)
            : Check(exam, optionCount, n, null, [], null, null)).ToList();
        return await SaveAsync(exam, new Draft("Draft", "Ai", questions, $"{ai.ProviderName}:{response.Model}".Truncate(100), notes), ct);
    }

    /// <summary>Öğretim elemanının düzeltmesi: verilen soruların cevabı, puanı ve metni değişir; yeni taslak sürümü.</summary>
    public async Task<AnswerKeyDraftDto> UpdateAsync(Guid examId, AnswerKeyDraftRequest request, CancellationToken ct)
    {
        var exam = await LoadAsync(examId, ct);
        var current = await LatestDraftAsync(examId, ct) ?? throw new NotFoundException("Önce soru dosyasını ayrıştırın.");
        var optionCount = await OptionCountAsync(exam, ct);
        var edits = request.Questions.ToDictionary(q => q.Number);
        if (edits.Keys.Any(n => current.Questions.All(q => q.Number != n)))
            throw new BadRequestException("Taslakta olmayan soru numarası.");
        var questions = current.Questions.Select(q => edits.TryGetValue(q.Number, out var e)
            ? Check(exam, optionCount, q.Number, e.Text is null ? q.Text : Clean(e.Text, 4000),
                e.Options is null ? q.Options : e.Options.Select(o => o.Trim()).Where(o => o.Length > 0).ToList(),
                e.Answer, e.Points ?? q.Points, q.Media)
            : q).ToList();
        return await SaveAsync(exam, current with { Status = "Draft", Source = "Edited", Questions = questions }, ct);
    }

    /// <summary>Taslağı onaylar: eksik cevap kalmadıysa A kitapçığının cevap anahtarı olarak kaydedilir.</summary>
    public async Task<AnswerKeyDraftDto> ApproveAsync(Guid examId, CancellationToken ct)
    {
        var exam = await LoadAsync(examId, ct);
        var draft = await LatestDraftAsync(examId, ct) ?? throw new NotFoundException("Onaylanacak taslak yok.");
        if (draft.Status == "Approved")
            throw new ConflictException("Bu taslak zaten onaylandı.");
        var missing = draft.Questions.Where(q => q.Answer is null).Select(q => q.Number).ToList();
        if (missing.Count > 0)
            throw new BadRequestException($"Cevabı okunamayan sorular doldurulmadan onaylanamaz: {string.Join(", ", missing)}.");
        if (draft.Questions.Count != ExamRules.McCount(exam))
            throw new ConflictException(
                $"Taslak {draft.Questions.Count} soru için; sınavın çoktan seçmeli soru sayısı {ExamRules.McCount(exam)}. Soru dosyasını yeniden ayrıştırın.");
        if (!exam.DistributePointsDynamically && draft.Questions.Any(q => q.Points is null))
            throw new BadRequestException("Sabit puanlı sınavda her sorunun puanı girilmeli.");
        if (!exam.DistributePointsDynamically)
        {
            // Taslaktaki puanlar + (karmada) açık uçlu soruların puanları sınavın toplam puanını tutmalı.
            var others = await db.ExamQuestions.Where(q => q.ExamId == examId && q.Number > draft.Questions.Count).SumAsync(q => q.MaxPoints, ct);
            var total = draft.Questions.Sum(q => q.Points!.Value) + others;
            if (total != exam.MaxScore)
                throw new BadRequestException($"Soru puanlarının toplamı {total:0.##}; sınavın toplam puanı {exam.MaxScore:0.##} olmalı.");
        }

        // Soru metinleri ve (sabit puanlıda) puanlar sınava aktarılır.
        var questions = await db.ExamQuestions.Where(q => q.ExamId == examId).ToDictionaryAsync(q => q.Number, ct);
        foreach (var q in draft.Questions)
        {
            if (!questions.TryGetValue(q.Number, out var question))
                continue;
            if (question.Text is null && q.Text is not null)
                question.Text = q.Text;
            if (!exam.DistributePointsDynamically && q.Points is { } p)
                question.MaxPoints = p;
        }
        await db.SaveChangesAsync(ct);
        await keys.SetAsync(examId, "A", new AnswerKeyRequest { Answers = draft.Questions.Select(q => q.Answer!).ToList() }, ct);
        var keyVersion = (await Versioning.LatestAsync(db, Versioning.AnswerKey, examId, ct)).GetValueOrDefault("A");
        return await SaveAsync(exam, draft with { Status = "Approved", KeyVersion = keyVersion == 0 ? null : keyVersion }, ct);
    }

    // ---------- Yardımcılar ----------

    private async Task<Exam> LoadAsync(Guid examId, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(examId, ct);
        if (!ExamRules.HasOptical(exam))
            throw new BadRequestException("Cevap anahtarı yalnızca çoktan seçmeli ve karma sınavlarda ayrıştırılır.");
        ExamRules.EnsureGradable(exam);
        return exam;
    }

    private async Task<int> OptionCountAsync(Exam exam, CancellationToken ct) =>
        exam.OpticalTemplateId is { } id ? await db.OpticalTemplates.Where(t => t.Id == id).Select(t => t.OptionCount).FirstAsync(ct) : 5;

    /// <summary>Bir soruyu denetler: geçersiz cevap boşaltılır, okunamayan kısımlar soruya yazılır.</summary>
    public static DraftQuestionDto Check(Exam exam, int optionCount, int number, string? text, List<string> options, string? answer, decimal? points,
        IEnumerable<string>? media = null)
    {
        var kinds = (media ?? []).Select(m => MediaKinds.FirstOrDefault(k => string.Equals(k, m?.Trim(), StringComparison.OrdinalIgnoreCase)))
            .Where(m => m is not null).Select(m => m!).Distinct().ToList();
        var issues = new List<string>();
        var last = (char)('A' + optionCount - 1);
        var a = answer?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(a) || a.Length != 1 || a[0] < 'A' || a[0] > last)
        {
            issues.Add(string.IsNullOrEmpty(a) ? "Doğru cevap okunamadı." : $"Okunan cevap geçersiz ({answer}); A–{last} olmalı.");
            a = null;
        }
        if (text is null)
            issues.Add("Soru metni bulunamadı.");
        if (options.Count > 0 && options.Count < optionCount)
            issues.Add($"Şıklar eksik okundu ({options.Count}/{optionCount}).");
        if (points is <= 0)
            points = null;
        if (points is null && !exam.DistributePointsDynamically)
            issues.Add("Puan okunamadı.");
        if (options.Count > optionCount)
            issues.Add($"{options.Count} şık okundu; optik formda {optionCount} şık var.");
        if (kinds.Contains(MediaImage))
            issues.Add("Soruda görsel var; metinde yalnız açıklaması bulunur, kâğıtla karşılaştırın.");
        return new DraftQuestionDto(number, text, options, a, points, issues, kinds.Count == 0 ? null : kinds);
    }

    private async Task<AnswerKeyDraftDto> SaveAsync(Exam exam, Draft draft, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException();
        var last = await db.VersionSnapshots.Where(v => v.Kind == DraftKind && v.OwnerId == exam.Id)
            .MaxAsync(v => (int?)v.Version, ct) ?? 0;
        db.VersionSnapshots.Add(new VersionSnapshot
        {
            Kind = DraftKind, OwnerId = exam.Id, Label = "A", Version = last + 1, Content = JsonSerializer.Serialize(draft, Json),
            CreatedByUserId = userId
        });
        await db.SaveChangesAsync(ct);
        return (await LatestAsync(exam.Id, ct))!;
    }

    private async Task<Draft?> LatestDraftAsync(Guid examId, CancellationToken ct)
    {
        var content = await db.VersionSnapshots.AsNoTracking().Where(v => v.Kind == DraftKind && v.OwnerId == examId)
            .OrderByDescending(v => v.Version).Select(v => v.Content).FirstOrDefaultAsync(ct);
        return content is null ? null : JsonSerializer.Deserialize<Draft>(content, Json);
    }

    private async Task<AnswerKeyDraftDto?> LatestAsync(Guid examId, CancellationToken ct)
    {
        var v = await db.VersionSnapshots.AsNoTracking().Where(v => v.Kind == DraftKind && v.OwnerId == examId)
            .OrderByDescending(v => v.Version)
            .Join(db.Users, v => v.CreatedByUserId, u => u.Id, (v, u) => new { v.Version, v.Content, v.CreatedAt, u.FullName })
            .FirstOrDefaultAsync(ct);
        if (v is null)
            return null;
        var d = JsonSerializer.Deserialize<Draft>(v.Content, Json)!;
        var unreadable = d.Questions.Count(q => q.Issues.Count > 0);
        var warnings = unreadable == 0 ? new List<string>()
            : [$"{unreadable} soruda okunamayan kısım var ({string.Join(", ", d.Questions.Where(q => q.Issues.Count > 0).Select(q => q.Number))}); onaylamadan önce kontrol edin."];
        warnings.AddRange(d.Notes ?? []);
        return new AnswerKeyDraftDto(examId, v.Version, d.Status, d.Source, d.Questions, warnings, v.FullName, v.CreatedAt, d.Model, d.KeyVersion);
    }

    private static string? Clean(string? value, int max)
    {
        var text = value?.Trim();
        return string.IsNullOrEmpty(text) ? null : text.Length > max ? text[..max] : text;
    }

    // ---------- Yapay zekâ isteği ----------

    private const string SystemPrompt =
        """
        Sen bir sınav kağıdından cevap anahtarı çıkaran dikkatli bir asistansın. Yalnızca kağıtta açıkça yazanı aktar;
        tahmin etme. Doğru cevap kağıtta işaretli ya da yazılı değilse answer boş bırak; puan yazmıyorsa points 0 olsun.
        Kağıtta bulamadığın soru numarasını listeye koyma. Metinleri Türkçe ve kağıttaki gibi yaz.
        Özel içeriği mümkün olduğunca koru: denklemleri LaTeX ile ($...$), kodu ``` blokları içinde, tabloları Markdown
        tablo olarak yaz; görseli yazamazsın, yerine [Görsel: kısa açıklama] koy. Sorudaki bu içerik türlerini media
        alanında belirt (Görsel, Tablo, Denklem, Kod).
        """;

    private static string BuildPrompt(Exam exam, int count, int optionCount, string? paperText)
    {
        var prompt = new StringBuilder();
        prompt.AppendLine($"Sınav: {exam.Name}, çoktan seçmeli soru sayısı: {count}, şık sayısı: {optionCount}");
        if (paperText is not null)
        {
            prompt.AppendLine("<soru_dosyasi>");
            prompt.AppendLine(paperText);
            prompt.AppendLine("</soru_dosyasi>");
        }
        prompt.AppendLine(
            $"""
            1'den {count}'e kadar her çoktan seçmeli soru için:
            - number: soru numarası
            - text: soru kökü (şıklar hariç)
            - options: şıkların metinleri, A'dan başlayarak sırayla
            - answer: doğru şıkkın harfi (A–{(char)('A' + optionCount - 1)}); kağıtta yoksa boş metin
            - points: kağıtta yazan puan; yoksa 0
            - media: soruda bulunan özel içerik türleri (Görsel, Tablo, Denklem, Kod); yoksa boş liste
            """);
        return prompt.ToString();
    }

    private static readonly string Schema = JsonSerializer.Serialize(new
    {
        type = "object",
        additionalProperties = false,
        required = new[] { "questions" },
        properties = new
        {
            questions = new
            {
                type = "array",
                items = new
                {
                    type = "object",
                    additionalProperties = false,
                    required = new[] { "number", "text", "options", "answer", "points", "media" },
                    properties = new
                    {
                        number = new { type = "integer" },
                        text = new { type = "string" },
                        options = new { type = "array", items = new { type = "string" } },
                        answer = new { type = "string" },
                        points = new { type = "number" },
                        media = new { type = "array", items = new { type = "string", @enum = MediaKinds } }
                    }
                }
            }
        }
    });

    private record ParsedResult(List<ParsedQuestion> Questions);

    private record ParsedQuestion(int Number, string? Text, List<string> Options, string? Answer, decimal? Points, List<string>? Media = null);
}
