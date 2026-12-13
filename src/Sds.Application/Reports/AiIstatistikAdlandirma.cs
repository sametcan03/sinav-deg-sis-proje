using System.Text.Json;

namespace Sds.Application.Reports;

/// <summary>
/// Yapay zekâya gönderilen rapor istatistikleri: sistem istemi alanları İngilizce adlarıyla anlatır
/// (successRate, mostCommonWrongOption...). C# adları Türkçe olduğundan JSON anahtarları bu sözlükle çevrilir.
/// </summary>
internal sealed class AiIstatistikAdlandirma : JsonNamingPolicy
{
    public static readonly JsonSerializerOptions Secenekler = new(JsonSerializerDefaults.Web) { PropertyNamingPolicy = new AiIstatistikAdlandirma() };

    private static readonly Dictionary<string, string> Adlar = new()
    {
        ["aciklama"] = "description",
        ["ad"] = "name",
        ["aiAnalizi"] = "aiAnalysis",
        ["akademikYil"] = "academicYear",
        ["atfedilenPuan"] = "attributedPoints",
        ["ayirtEdicilik"] = "discrimination",
        ["ayirtEdicilikDuzeyi"] = "discriminationLevel",
        ["basariOrani"] = "successRate",
        ["bicim"] = "format",
        ["bolumAdi"] = "departmentName",
        ["bosOran"] = "blankRate",
        ["ciktiId"] = "outcomeId",
        ["ciktiKodlari"] = "outcomeCodes",
        ["ciktiToplamlari"] = "outcomeTotals",
        ["ciktilar"] = "outcomes",
        ["dersAdi"] = "courseName",
        ["dersKodu"] = "courseCode",
        ["devamsizSayi"] = "absentCount",
        ["dogruOran"] = "correctRate",
        ["durum"] = "status",
        ["duzey"] = "level",
        ["enAz"] = "min",
        ["enCokOrtakYanlisOran"] = "mostCommonWrongRate",
        ["enCokOrtakYanlisSecenek"] = "mostCommonWrongOption",
        ["enFazla"] = "max",
        ["enFazlaPuan"] = "maxScore",
        ["enYuksekPuan"] = "maxPoints",
        ["enZayifSorular"] = "weakestQuestions",
        ["esik"] = "threshold",
        ["esikOraniAltindaOgrenciler"] = "studentsBelowThresholdRate",
        ["eslenenPuan"] = "mappedPoints",
        ["etiket"] = "label",
        ["fakulteAdi"] = "facultyName",
        ["gecmeEsigi"] = "passThreshold",
        ["genelBasari"] = "overallSuccess",
        ["gucluk"] = "difficulty",
        ["guclukDuzeyi"] = "difficultyLevel",
        ["guvenirlik"] = "reliability",
        ["harf"] = "letter",
        ["harfDagilimi"] = "letterDistribution",
        ["iptal"] = "canceled",
        ["katkilar"] = "contributions",
        ["katsayi"] = "coefficient",
        ["kimden"] = "from",
        ["kime"] = "to",
        ["kod"] = "code",
        ["konu"] = "topic",
        ["konular"] = "topics",
        ["medyan"] = "median",
        ["metin"] = "text",
        ["numara"] = "number",
        ["ogeSayisi"] = "itemCount",
        ["ogrenciSayisi"] = "studentCount",
        ["oran"] = "rate",
        ["ortalama"] = "mean",
        ["ortalamaKazanilan"] = "averageEarned",
        ["ozet"] = "summary",
        ["pay"] = "share",
        ["puan"] = "points",
        ["puanDagilimi"] = "scoreDistribution",
        ["puanKutulari"] = "scoreBins",
        ["sayi"] = "count",
        ["secenekOranlari"] = "optionRates",
        ["sinav"] = "exam",
        ["sinavTarihi"] = "examDate",
        ["soruNumaralari"] = "questionNumbers",
        ["soruNumarasi"] = "questionNumber",
        ["soruPuanlari"] = "questionPoints",
        ["soruSayisi"] = "questionCount",
        ["sorular"] = "questions",
        ["stdSapmaDev"] = "stdDev",
        ["tur"] = "type",
        ["uyarilar"] = "warnings",
        ["yanlisOran"] = "wrongRate",
        ["yanlisVeyaBosOran"] = "wrongOrBlankRate",
        ["yontem"] = "method",
        ["yorum"] = "interpretation"
    };

    public override string ConvertName(string name)
    {
        var deve = JsonNamingPolicy.CamelCase.ConvertName(name);
        return Adlar.GetValueOrDefault(deve, deve);
    }
}
