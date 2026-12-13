namespace Sds.Application.Audit;

/// <summary>
/// Denetim kaydındaki varlık türü, varlık sınıfının adıdır. Sınıflar Türkçeleştirilmeden önceki kayıtlar
/// İngilizce adla kalır (denetim kaydı değiştirilmez); filtre iki adı da bulur.
/// </summary>
public static class DenetimVarlikAdlari
{
    public static readonly IReadOnlyDictionary<string, string> EskiAdlar = new Dictionary<string, string>
    {
        ["AkademikDonem"] = "AcademicTerm", ["Bolum"] = "Department", ["CevapAnahtarOgesi"] = "AnswerKeyItem",
        ["CevapAnahtari"] = "AnswerKey", ["Ders"] = "Course", ["DersOgrenciBasarisizligi"] = "CourseStudentFailure",
        ["DersOgretimElemani"] = "CourseInstructor", ["Fakulte"] = "Faculty", ["IyilestirmeIslemi"] = "ImprovementAction",
        ["KitapcikSoruHaritasi"] = "BookletQuestionMap", ["Kullanici"] = "User", ["NotlandirmaKuralSeti"] = "GradingRuleSet",
        ["Ogrenci"] = "Student", ["OgrenmeCiktisi"] = "LearningOutcome", ["OnayIstegi"] = "ApprovalRequest",
        ["OptikKayit"] = "OpticalRecord", ["OptikSablon"] = "OpticalTemplate", ["PuanDegisikligi"] = "ScoreChange",
        ["PuanDuzeltmesi"] = "ScoreAdjustment", ["DogrulamaKodu"] = "VerificationCode",
        // Kaldırılan eski kayıt türleri (geçmiş denetim kayıtları için).
        ["SifreSifirlamaIstegi"] = "PasswordResetRequest", ["SifreSifirlamaKodu"] = "PasswordResetCode", ["Sinav"] = "Exam", ["SinavAnalizi"] = "ExamAnalysis",
        ["SinavCevabi"] = "ExamAnswer", ["SinavDosyaIcerigi"] = "ExamFileContent", ["SinavDosyasi"] = "ExamFile",
        ["SinavOgrencisi"] = "ExamStudent", ["SinavSonucu"] = "ExamResult", ["SinavSorusu"] = "ExamQuestion",
        ["SoruCiktisi"] = "QuestionOutcome", ["SurumAnligi"] = "VersionSnapshot"
    };

    /// <summary>Verilen tür adının (Türkçe ya da eski İngilizce) karşılık geldiği tüm adlar.</summary>
    public static string[] Esdegerler(string tur)
    {
        if (EskiAdlar.TryGetValue(tur, out var eski))
            return [tur, eski];
        var yeni = EskiAdlar.FirstOrDefault(p => p.Value == tur).Key;
        return yeni is null ? [tur] : [yeni, tur];
    }
}
