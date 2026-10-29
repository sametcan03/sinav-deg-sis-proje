using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Exams;

public static class ExamRules
{
    /// <summary>Taslak ve tamamlanmış sınavda veri (optik, sınıf listesi, not, ek puan) değiştirilebilir.</summary>
    public static void EnsureGradable(Exam exam)
    {
        if (exam.Status is not (ExamStatus.Draft or ExamStatus.Completed))
            throw new ConflictException("Kilitli ya da arşivlenmiş sınavda değişiklik yapılamaz.");
    }
}
