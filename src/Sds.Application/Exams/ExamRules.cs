using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Exams;

public static class ExamRules
{
    /// <summary>Optik ve cevap anahtarıyla puanlanan soru sayısı: çoktan seçmelide hepsi, karmada ilk k soru.</summary>
    public static int McCount(Exam exam) => exam.Format switch
    {
        ExamFormat.MultipleChoice => exam.QuestionCount,
        ExamFormat.Mixed => exam.MultipleChoiceCount ?? 0,
        _ => 0
    };

    /// <summary>Optik okunan sorusu var mı (çoktan seçmeli ya da karma).</summary>
    public static bool HasOptical(Exam exam) => exam.Format is ExamFormat.MultipleChoice or ExamFormat.Mixed;

    /// <summary>Ekrandan/Excel'den puanı girilen soru var mı (açık uçlu ya da karma).</summary>
    public static bool HasOpenEnded(Exam exam) => exam.Format is ExamFormat.OpenEnded or ExamFormat.Mixed;

    /// <summary>Açık uçlu soru mu (karmada k'dan sonrakiler).</summary>
    public static bool IsOpenQuestion(Exam exam, int number) => exam.Format switch
    {
        ExamFormat.OpenEnded => true,
        ExamFormat.Mixed => number > (exam.MultipleChoiceCount ?? 0),
        _ => false
    };

    /// <summary>Taslak ve tamamlanmış sınavda veri (optik, sınıf listesi, not, ek puan) değiştirilebilir.</summary>
    public static void EnsureGradable(Exam exam)
    {
        if (exam.Status is not (ExamStatus.Draft or ExamStatus.Completed))
            throw new ConflictException("Kilitli ya da arşivlenmiş sınavda değişiklik yapılamaz.");
    }
}
