using System.Text.Json;
using Sds.Application.Abstractions;
using Sds.Application.Mapping;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Common;

/// <summary>Yapay zekâ özelliklerinin denetim kaydındaki adları.</summary>
public static class AiFeatures
{
    public const string OutcomeMapping = "Soru–çıktı eşleştirme önerisi";
    public const string AnswerKeyParse = "Cevap anahtarı ayrıştırma";
    public const string ReportAnalysis = "Rapor yorumu ve iyileştirme önerisi";
}

/// <summary>Taranmış (metni çıkarılamayan) PDF yapay zekâya ancak açık onayla gönderilir.</summary>
public class AiConfirmationRequiredException(string message) : BadRequestException(message);

/// <summary>
/// 4.3 Yapay zekâya giden her istek buradan geçer:
/// <list type="bullet">
/// <item>Metin kimliksizleştirilir (<see cref="AiPrivacy"/>).</item>
/// <item>PDF olduğu gibi gönderilecekse önce çıkarılan metni denetlenir. Kişisel veri varsa PDF yerine
/// kimliksizleştirilmiş metin gider. Metni çıkarılamayan (taranmış) PDF denetlenemez; öğretim elemanının
/// "kişisel veri içermiyor" onayı olmadan gönderilmez.</item>
/// <item>Her çağrı denetim kaydına yazılır, başarısız olanlar da. Kayıtta özellik, sağlayıcı, model ve sürümü,
/// sınav, kullanıcı, zaman, gönderim biçimi ve kimliksizleştirilen alan sayısı bulunur.</item>
/// </list>
/// Yapay zekâ yanıtı yalnızca öneridir; çağıran servisler sonucu taslak/öneri olarak saklar.
/// </summary>
public class AiGateway(IAppDbContext db, IAiClient ai, ICurrentUser currentUser)
{
    public const string AuditAction = "AiCall";
    public const string ScannedPdfMessage =
        "Soru dosyası taranmış görünüyor: metni çıkarılamadığı için kişisel veri denetlenemiyor. Dosyada öğrenci adı, " +
        "numarası ya da imza bulunmadığını onaylayarak gönderin ya da soru metnini elle yapıştırın.";

    private static readonly JsonSerializerOptions LogJson = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private static readonly string[] Masks = [AiPrivacy.StudentNoMask, AiPrivacy.NameMask, AiPrivacy.EmailMask, AiPrivacy.IdMask];

    public bool IsConfigured => ai.IsConfigured;

    /// <param name="buildPrompt">Kullanıcı istemini kurar; argüman kağıt metnidir (PDF belge olarak gidiyorsa null).</param>
    /// <param name="confirmDocument">Taranmış PDF için öğretim elemanının açık onayı.</param>
    public async Task<AiResponse> CompleteAsync(
        string feature, Guid examId, string systemPrompt, Func<string?, string> buildPrompt, string? schema,
        ExamPaperService.PaperContent? paper, bool confirmDocument, CancellationToken ct)
    {
        var students = await AiPrivacy.StudentsAsync(db, examId, ct);
        var mode = "metin";
        var sendPdf = false;
        if (paper is not null)
        {
            var text = paper.Text.Trim();
            var isPdf = ai.SupportsPdf && paper.File.ContentType == "application/pdf";
            if (text.Length == 0)
            {
                if (!isPdf)
                    throw new BadRequestException("Sınav kağıdından metin çıkarılamadı (taranmış PDF olabilir).");
                if (!confirmDocument)
                    throw new AiConfirmationRequiredException(ScannedPdfMessage);
                sendPdf = true;
                mode = "taranmış PDF (öğretim elemanı onayıyla)";
            }
            else if (isPdf && AiPrivacy.ContainsPersonalData(text, students))
                mode = "kimliksizleştirilmiş metin (PDF'te kişisel veri bulundu, belge gönderilmedi)";
            else if (isPdf)
            {
                sendPdf = true;
                mode = "PDF (metni denetlendi, kişisel veri yok)";
            }
        }

        var raw = new AiRequest(systemPrompt, buildPrompt(sendPdf || paper is null ? null : paper.Text),
            sendPdf ? [new AiDocument("application/pdf", paper!.Data, paper.File.OriginalFileName)] : [], schema);
        var request = AiPrivacy.Redact(raw, students);
        var redactions = CountMasks(request.SystemPrompt + request.UserPrompt) - CountMasks(raw.SystemPrompt + raw.UserPrompt);

        try
        {
            var response = await ai.CompleteAsync(request, ct);
            await LogAsync(feature, examId, response.Model, mode, redactions, null, ct);
            return response;
        }
        catch (AiUnavailableException ex)
        {
            await LogAsync(feature, examId, null, mode, redactions, ex.Message, ct);
            throw new ServiceUnavailableException(ex.Message);
        }
    }

    private static int CountMasks(string text) =>
        Masks.Sum(m => (text.Length - text.Replace(m, "", StringComparison.Ordinal).Length) / m.Length);

    private async Task LogAsync(string feature, Guid examId, string? model, string mode, int redactions, string? error, CancellationToken ct)
    {
        var values = new Dictionary<string, object?>
        {
            ["Ozellik"] = feature,
            ["Saglayici"] = ai.ProviderName,
            ["Model"] = model,
            ["Gonderim"] = mode,
            ["KimliksizlestirilenAlan"] = redactions,
            ["Sonuc"] = error is null ? "Başarılı" : "Başarısız: " + error
        };
        db.AuditLogs.Add(new AuditLog
        {
            OccurredAt = DateTime.UtcNow,
            UserId = currentUser.UserId,
            UserEmail = currentUser.Email ?? "system",
            Action = AuditAction,
            EntityType = nameof(Exam),
            EntityId = examId.ToString(),
            NewValues = JsonSerializer.Serialize(values, LogJson),
            Summary = $"{feature} · {ai.ProviderName}{(model is null ? "" : " " + model)} · {mode} · " +
                      $"{redactions} alan kimliksizleştirildi{(error is null ? "" : " · başarısız")}",
            IpAddress = currentUser.IpAddress
        });
        // Çağrı, servis henüz veri değiştirmeden yapılır; kayıt hemen yazılır ki çağrı sonrası hata olsa da kalsın.
        await db.SaveChangesAsync(ct);
    }
}
