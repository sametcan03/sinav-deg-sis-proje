using System.Globalization;
using ClosedXML.Excel;
using Sds.Application.Abstractions;
using Sds.Application.Exams;
using Sds.Application.Grading;
using Sds.Application.Reports;

namespace Sds.Infrastructure.Spreadsheets;

/// <summary>Excel çıktıları (ClosedXML). Sınav analiz formu kurumun kâğıt formunun düzenini izler.</summary>
public sealed class ClosedXmlExcelExporter : IExcelExporter
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly XLColor HeaderFill = XLColor.FromHtml("#7f7f7f");
    private static readonly XLColor SubtleFill = XLColor.FromHtml("#f2f2f2");
    private const string Font = "Cambria";

    public byte[] ExamScores(ExamDto exam, List<ExamResultDto> results)
    {
        using var workbook = new XLWorkbook();
        var ws = workbook.AddWorksheet("SinavSonuclari");
        string[] headers = ["OGRENCINO", "ADSOYAD", "SINAVNOTU", "HAMPUAN", "EKPUAN", "HARFNOTU", "DURUM"];
        for (var i = 0; i < headers.Length; i++)
            ws.Cell(1, i + 1).Value = headers[i];
        ws.Row(1).Style.Font.Bold = true;

        var row = 2;
        foreach (var r in results.OrderBy(r => r.StudentNo))
        {
            ws.Cell(row, 1).SetValue(r.StudentNo).Style.NumberFormat.Format = "@";
            ws.Cell(row, 2).Value = r.StudentName;
            var present = r.Attendance == "Present";
            if (present && r.FinalScore is { } final) ws.Cell(row, 3).Value = final;
            if (present && r.RawScore is { } raw) ws.Cell(row, 4).Value = raw;
            if (r.AdjustmentTotal != 0) ws.Cell(row, 5).Value = r.AdjustmentTotal;
            ws.Cell(row, 6).Value = r.Letter ?? "";
            ws.Cell(row, 7).Value = present ? (r.RawScore is null ? "Puanlanmadı" : "Girdi") : "Girmedi";
            row++;
        }
        ws.Columns().AdjustToContents();
        ws.SheetView.FreezeRows(1);
        return Save(workbook);
    }

    public byte[] ExamAnalysis(ExcelFormHeader header, ExamReportDto report, ExamScoreSheetDto sheet)
    {
        using var workbook = new XLWorkbook();
        workbook.Style.Font.FontName = Font;
        var info = report.Exam;
        var title = $"{info.CourseName} DERSİ – {info.Name}";

        // ---------- Analiz ----------
        var ws = workbook.AddWorksheet("Analiz");
        var lastCol = 8;
        var row = FormHeader(ws, header, info.DepartmentName, title, "SINAV BAŞARISI ANALİZ VE DEĞERLENDİRME FORMU", lastCol) + 1;

        row = Section(ws, row, "GENEL BİLGİLER", lastCol);
        var s = report.Summary;
        (string, object)[] general =
        [
            .. (header.Report is { } rh ? rh.Fields.Select(f => (f.Label, (object)f.Value))
                : [("Ders", $"{info.CourseCode} – {info.CourseName}"), ("Akademik yıl", info.AcademicYear ?? "")]),
            ("Sınav", $"{info.Name} ({ExamType(info.Type)})"), ("Sınav biçimi", Format(info.Format)),
            ("Sınav tarihi", info.ExamDate.ToString("dd.MM.yyyy", Tr)), ("Soru sayısı", info.QuestionCount),
            ("Toplam puan", info.MaxScore), ("Sınava giren", info.StudentCount), ("Sınava girmeyen", info.AbsentCount),
            ("Ortalama", s.Mean), ("Medyan", s.Median), ("Standart sapma", s.StdDev), ("En düşük / en yüksek", $"{s.Min:0.##} / {s.Max:0.##}"),
            ($"Başarı oranı (≥ {s.PassThreshold:0.##})", s.SuccessRate / 100)
        ];
        foreach (var (label, value) in general)
        {
            ws.Cell(row, 1).Value = label;
            ws.Range(row, 1, row, 3).Merge().Style.Font.Bold = true;
            var cell = ws.Cell(row, 4);
            SetValue(cell, value);
            if (label.StartsWith("Başarı oranı")) cell.Style.NumberFormat.Format = "0.0%";
            ws.Range(row, 4, row, lastCol).Merge().Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
            row++;
        }
        Border(ws.Range(row - general.Length, 1, row - 1, lastCol));

        row = Section(ws, row + 1, "SORU ANALİZİ", lastCol);
        string[] qHeaders = ["Soru", "Puan", "Doğru %", "Yanlış %", "Boş %", "Ayırt edicilik", "En çok seçilen yanlış", "Öğrenme çıktıları", "Güçlük (p)"];
        row = TableHeader(ws, row, qHeaders);
        var qStart = row;
        foreach (var q in report.Questions)
        {
            ws.Cell(row, 1).Value = q.Number;
            ws.Cell(row, 2).Value = q.MaxPoints;
            if (q.Canceled)
            {
                ws.Cell(row, 3).Value = "İptal";
                ws.Range(row, 3, row, 7).Merge();
            }
            else
            {
                ws.Cell(row, 3).Value = q.CorrectRate / 100;
                ws.Cell(row, 4).Value = q.WrongRate / 100;
                ws.Cell(row, 5).Value = q.BlankRate / 100;
                ws.Range(row, 3, row, 5).Style.NumberFormat.Format = "0.0%";
                if (q.Discrimination is { } d) ws.Cell(row, 6).Value = d; else ws.Cell(row, 6).Value = q.DiscriminationLevel;
                if (q.Difficulty is { } p) ws.Cell(row, 9).Value = p; else ws.Cell(row, 9).Value = q.DifficultyLevel;
                ws.Cell(row, 7).Value = q.MostCommonWrongOption is { } w ? $"{w} (%{q.MostCommonWrongRate:0.#})" : "";
            }
            ws.Cell(row, 8).Value = string.Join(", ", q.OutcomeCodes);
            row++;
        }
        if (row > qStart) Border(ws.Range(qStart, 1, row - 1, qHeaders.Length));

        if (report.LetterDistribution is { Count: > 0 } letters)
        {
            row = Section(ws, row + 1, "HARF NOTU DAĞILIMI", lastCol);
            row = TableHeader(ws, row, ["Harf", "Öğrenci", "Oran"]);
            var lStart = row;
            var total = Math.Max(1, letters.Sum(l => l.Count));
            foreach (var l in letters)
            {
                ws.Cell(row, 1).Value = l.Letter;
                ws.Cell(row, 2).Value = l.Count;
                ws.Cell(row, 3).Value = (double)l.Count / total;
                ws.Cell(row, 3).Style.NumberFormat.Format = "0.0%";
                row++;
            }
            Border(ws.Range(lStart, 1, row - 1, 3));
        }
        if (report.Warnings.Count > 0)
        {
            row = Section(ws, row + 1, "NOTLAR", lastCol);
            foreach (var w in report.Warnings)
            {
                ws.Cell(row, 1).Value = w;
                ws.Range(row, 1, row, lastCol).Merge().Style.Alignment.WrapText = true;
                ws.Row(row).Height = 30;
                row++;
            }
        }
        ws.Column(1).Width = 8; ws.Column(2).Width = 9; ws.Column(3).Width = 10;
        for (var c = 4; c <= 7; c++) ws.Column(c).Width = 13;
        ws.Column(8).Width = 30;

        // ---------- Liste ----------
        var list = workbook.AddWorksheet("Liste");
        var qCount = sheet.QuestionNumbers.Count;
        var listLast = Math.Max(4 + qCount, 8);
        var listRow = FormHeader(list, header, info.DepartmentName, title, "SINAV BAŞARISI ANALİZ VE DEĞERLENDİRME FORMU", listLast) + 2;

        list.Cell(listRow, 1).Value = "SORULARA GÖRE ORT. PUANLAR";
        list.Range(listRow, 1, listRow, 3).Merge();
        var avgRow = list.Range(listRow, 1, listRow, 4 + qCount);
        avgRow.Style.Fill.BackgroundColor = HeaderFill;
        avgRow.Style.Font.FontColor = XLColor.White;
        avgRow.Style.Font.Bold = true;
        if (sheet.Students.Count > 0)
        {
            list.Cell(listRow, 4).Value = decimal.Round(sheet.Students.Average(st => st.Score), 2);
            for (var i = 0; i < qCount; i++)
            {
                var values = sheet.Students.Select(st => st.QuestionScores[i]).Where(v => v is not null).Select(v => v!.Value).ToList();
                if (values.Count > 0) list.Cell(listRow, 5 + i).Value = decimal.Round(values.Average(), 2);
            }
        }
        list.Range(listRow, 4, listRow, 4 + qCount).Style.NumberFormat.Format = "0.00";
        listRow += 2;

        string[] listHeaders = ["SN", "ÖĞR. NO", "ÖĞRENCİ ADI SOYADI", "PUAN", .. sheet.QuestionNumbers.Select(n => $"S{n}")];
        listRow = TableHeader(list, listRow, listHeaders);
        var firstData = listRow;
        var sn = 1;
        foreach (var st in sheet.Students)
        {
            list.Cell(listRow, 1).Value = sn++;
            list.Cell(listRow, 2).SetValue(st.StudentNo).Style.NumberFormat.Format = "@";
            list.Cell(listRow, 3).Value = st.FullName;
            list.Cell(listRow, 4).Value = st.Score;
            list.Cell(listRow, 4).Style.Font.Bold = true;
            for (var i = 0; i < qCount; i++)
                if (st.QuestionScores[i] is { } v) list.Cell(listRow, 5 + i).Value = v;
            if (sn % 2 == 1) list.Range(listRow, 1, listRow, 4 + qCount).Style.Fill.BackgroundColor = SubtleFill;
            listRow++;
        }
        if (listRow > firstData)
        {
            Border(list.Range(firstData, 1, listRow - 1, 4 + qCount));
            list.Range(firstData, 5, listRow - 1, 4 + qCount).Style.Font.Italic = true;
            list.Range(firstData, 4, listRow - 1, 4 + qCount).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }
        list.Column(1).Width = 5; list.Column(2).Width = 12; list.Column(3).Width = 30; list.Column(4).Width = 8;
        for (var c = 5; c <= 4 + qCount; c++) list.Column(c).Width = 5.5;
        list.SheetView.FreezeRows(firstData - 1);
        list.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        list.PageSetup.FitToPages(1, 0);

        // ---------- Öğrenme çıktıları ----------
        var oc = workbook.AddWorksheet("ÖÇ Analizi");
        var ocRow = FormHeader(oc, header, info.DepartmentName, title, "ÖĞRENME ÇIKTILARI BAŞARI ANALİZİ", 7) + 1;
        ocRow = TableHeader(oc, ocRow, ["Kod", "Öğrenme çıktısı", "Sorular", "Başarı %",
            $"%{report.Outcomes.FirstOrDefault()?.Threshold ?? 50:0.##} altı öğrenci", "Düzey", "Öğrenci"]);
        var ocStart = ocRow;
        foreach (var o in report.Outcomes)
        {
            oc.Cell(ocRow, 1).Value = o.Code;
            oc.Cell(ocRow, 2).Value = o.Description;
            oc.Cell(ocRow, 2).Style.Alignment.WrapText = true;
            oc.Cell(ocRow, 3).Value = string.Join(", ", o.QuestionNumbers);
            if (o.SuccessRate is { } sr) oc.Cell(ocRow, 4).Value = sr / 100;
            if (o.StudentsBelowThresholdRate is { } br) oc.Cell(ocRow, 5).Value = br / 100;
            oc.Range(ocRow, 4, ocRow, 5).Style.NumberFormat.Format = "0.0%";
            oc.Cell(ocRow, 6).Value = o.Level;
            if (o.StudentCount > 0) oc.Cell(ocRow, 7).Value = o.StudentCount;
            ocRow++;
        }
        if (ocRow > ocStart) Border(oc.Range(ocStart, 1, ocRow - 1, 7));
        oc.Column(1).Width = 7; oc.Column(2).Width = 60; oc.Column(3).Width = 18;
        oc.Column(4).Width = 11; oc.Column(5).Width = 16; oc.Column(6).Width = 12;

        if (report.AiAnalysis is { } ai)
        {
            ocRow = Section(oc, ocRow + 1, "YAPAY ZEKA DEĞERLENDİRMESİ", 6);
            foreach (var line in new[] { ai.Summary }.Concat(ai.Findings.Select(f => $"• {f.Title}: {f.Detail}"))
                         .Concat(ai.Recommendations.Select(r => $"→ {r}")))
            {
                oc.Cell(ocRow, 1).Value = line;
                oc.Range(ocRow, 1, ocRow, 6).Merge().Style.Alignment.WrapText = true;
                oc.Row(ocRow).Height = Math.Max(15, Math.Ceiling(line.Length / 110.0) * 15);
                ocRow++;
            }
        }
        return Save(workbook);
    }

    public byte[] TermAnalysis(ExcelFormHeader header, TermReportDto report)
    {
        using var workbook = new XLWorkbook();
        var c = report.Course;
        var sm = report.Summary;

        var summary = workbook.AddWorksheet("Kurs Özeti");
        var row = FormHeader(summary, header, c.DepartmentName, $"{c.Name} DERSİ", "DÖNEM BAŞARI ANALİZİ", 4) + 1;
        (string, object)[] items =
        [
            // 6.2 Üst bilgi verilmişse aynı alanlar aynı sırayla (yıl, dönem, bölüm, ders, öğretim elemanı, sınav türü, tarih).
            .. (header.Report is { } rh ? rh.Fields.Select(f => (f.Label, (object)f.Value))
                : [("Ders kodu", c.Code), ("Ders adı", c.Name), ("Akademik yıl", c.AcademicYear), ("Dönem", Term(c.Term)), ("Bölüm", c.DepartmentName)]),
            ("Değerlendirme planı", c.Plan is { Count: > 0 } ? string.Join(" · ", c.Plan.Select(p => $"{PlanName(p.Type)} %{p.Weight}")) : $"Vize %{c.MidtermWeight} · Final %{c.FinalWeight}"),
            ("Toplam öğrenci", sm.StudentCount), ("Ağırlıklı ortalama", sm.WeightedMean), ("Medyan", sm.WeightedMedian),
            ("Standart sapma", sm.WeightedStdDev), ("En düşük / en yüksek", $"{sm.WeightedMin:0.##} / {sm.WeightedMax:0.##}"),
            ("Başarılı", sm.PassedCount), ("Başarısız", sm.FailedCount), ("Başarı oranı", sm.SuccessRate / 100)
        ];
        var start = row;
        foreach (var (label, value) in items)
        {
            summary.Cell(row, 1).Value = label;
            summary.Cell(row, 1).Style.Font.Bold = true;
            SetValue(summary.Cell(row, 2), value);
            if (label == "Başarı oranı") summary.Cell(row, 2).Style.NumberFormat.Format = "0.0%";
            summary.Cell(row, 2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
            row++;
        }
        Border(summary.Range(start, 1, row - 1, 2));
        row = TableHeader(summary, row + 1, ["Harf notu", "Öğrenci"]);
        start = row;
        foreach (var l in report.LetterDistribution)
        {
            summary.Cell(row, 1).Value = l.Letter;
            summary.Cell(row, 2).Value = l.Count;
            row++;
        }
        Border(summary.Range(start, 1, row - 1, 2));
        summary.Column(1).Width = 24; summary.Column(2).Width = 40; summary.Column(3).Width = 12; summary.Column(4).Width = 12;

        var students = workbook.AddWorksheet("Öğrenci Puanları");
        string[] headers = ["Öğrenci No", "Ad Soyad", "Vize (Puan)", "Vize (Harf)", "Final (Puan)", "Final (Harf)",
            "Bütünleme (Puan)", "Bütünleme (Harf)", "Ağırlıklı Not", "Harf Notu", "Durum", "Not"];
        TableHeader(students, 1, headers);
        row = 2;
        foreach (var s in report.Students)
        {
            students.Cell(row, 1).SetValue(s.StudentNo).Style.NumberFormat.Format = "@";
            students.Cell(row, 2).Value = s.FullName;
            if (s.Midterm is { } m) students.Cell(row, 3).Value = m;
            students.Cell(row, 4).Value = s.MidtermLetter ?? (s.Midterm is null ? "G" : "");
            if (s.Final is { } f) students.Cell(row, 5).Value = f;
            students.Cell(row, 6).Value = s.FinalLetter ?? "";
            if (s.Makeup is { } k) students.Cell(row, 7).Value = k;
            students.Cell(row, 8).Value = s.MakeupLetter ?? "";
            students.Cell(row, 9).Value = s.Weighted;
            students.Cell(row, 10).Value = s.Letter;
            students.Cell(row, 11).Value = s.Passed ? "Başarılı" : "Başarısız";
            students.Cell(row, 12).Value = s.Note ?? "";
            row++;
        }
        students.Columns().AdjustToContents();
        students.SheetView.FreezeRows(1);

        var exams = workbook.AddWorksheet("Sınav İstatistikleri");
        TableHeader(exams, 1, ["Sınav Türü", "Max Puan", "Öğrenci", "Girmeyen", "Ortalama", "Min", "Max", "Medyan", "Std Sapma", "Geçme Oranı (%)"]);
        row = 2;
        foreach (var e in report.Exams)
        {
            exams.Cell(row, 1).Value = ExamType(e.Type);
            exams.Cell(row, 2).Value = e.MaxScore;
            exams.Cell(row, 3).Value = e.StudentCount;
            exams.Cell(row, 4).Value = e.AbsentCount;
            exams.Cell(row, 5).Value = e.Mean;
            exams.Cell(row, 6).Value = e.Min;
            exams.Cell(row, 7).Value = e.Max;
            exams.Cell(row, 8).Value = e.Median;
            exams.Cell(row, 9).Value = e.StdDev;
            exams.Cell(row, 10).Value = e.PassRate;
            row++;
        }
        exams.Columns().AdjustToContents();

        var outcomes = workbook.AddWorksheet("Öğrenme Çıktıları");
        TableHeader(outcomes, 1, ["Sınav Türü", "Kod", "Öğrenme Çıktısı", "Başarı Oranı (%)", "Düzey"]);
        row = 2;
        foreach (var o in report.Outcomes)
        {
            outcomes.Cell(row, 1).Value = ExamType(o.ExamType);
            outcomes.Cell(row, 2).Value = o.Code;
            outcomes.Cell(row, 3).Value = o.Description;
            if (o.SuccessRate is { } sr) outcomes.Cell(row, 4).Value = sr;
            outcomes.Cell(row, 5).Value = o.Level;
            row++;
        }
        outcomes.Column(1).Width = 12; outcomes.Column(2).Width = 7; outcomes.Column(3).Width = 80;
        outcomes.Column(4).Width = 16; outcomes.Column(5).Width = 12;
        return Save(workbook);
    }

    // ---------- Yardımcılar ----------

    /// <summary>T.C. / kurum / bölüm / ders / form adı başlığı, solda logo, sağda doküman bilgileri. Son satırı döner.</summary>
    private static int FormHeader(IXLWorksheet ws, ExcelFormHeader header, string? department, string course, string form, int lastCol)
    {
        var hasDocBox = header.DocumentNo is not null && lastCol >= 7;
        var textLast = hasDocBox ? lastCol - 2 : lastCol;
        string[] lines = ["T.C.", header.Organization.ToUpper(Tr), (department ?? "").ToUpper(Tr) + " BÖLÜMÜ", course.ToUpper(Tr), form];
        for (var i = 0; i < lines.Length; i++)
        {
            var cell = ws.Cell(i + 1, 3);
            cell.Value = lines[i];
            var range = ws.Range(i + 1, 3, i + 1, Math.Max(3, textLast));
            range.Merge();
            range.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            range.Style.Font.Bold = true;
            range.Style.Font.FontSize = i == lines.Length - 1 ? 12 : 11;
        }

        if (header.Logo is { Length: > 0 } logo)
        {
            try
            {
                ws.AddPicture(new MemoryStream(logo)).MoveTo(ws.Cell(1, 1), 4, 2).WithSize(70, 70);
            }
            catch (ArgumentException)
            {
                // Logo okunamazsa form logosuz üretilir.
            }
        }

        if (hasDocBox)
        {
            (string, string?)[] doc = [("Doküman No:", header.DocumentNo), ("Revizyon Tarihi:", header.RevisionDate),
                ("Revizyon No:", header.RevisionNo), ("Sayfa No:", "")];
            for (var i = 0; i < doc.Length; i++)
            {
                ws.Cell(i + 2, lastCol - 1).Value = doc[i].Item1;
                ws.Cell(i + 2, lastCol).Value = doc[i].Item2 ?? "";
            }
            var box = ws.Range(2, lastCol - 1, 5, lastCol);
            box.Style.Font.FontSize = 9;
            Border(box);
        }

        var line = ws.Range(6, 1, 6, lastCol);
        line.Style.Border.BottomBorder = XLBorderStyleValues.Medium;
        return 6;
    }

    private static int Section(IXLWorksheet ws, int row, string title, int lastCol)
    {
        ws.Cell(row, 1).Value = title;
        var range = ws.Range(row, 1, row, lastCol);
        range.Merge();
        range.Style.Fill.BackgroundColor = HeaderFill;
        range.Style.Font.FontColor = XLColor.White;
        range.Style.Font.Bold = true;
        return row + 1;
    }

    private static int TableHeader(IXLWorksheet ws, int row, IReadOnlyList<string> headers)
    {
        for (var i = 0; i < headers.Count; i++)
            ws.Cell(row, i + 1).Value = headers[i];
        var range = ws.Range(row, 1, row, headers.Count);
        range.Style.Fill.BackgroundColor = HeaderFill;
        range.Style.Font.FontColor = XLColor.White;
        range.Style.Font.Bold = true;
        range.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        range.Style.Alignment.WrapText = true;
        Border(range);
        return row + 1;
    }

    private static void Border(IXLRange range)
    {
        range.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        range.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
    }

    private static void SetValue(IXLCell cell, object value)
    {
        switch (value)
        {
            case decimal d: cell.Value = d; break;
            case int i: cell.Value = i; break;
            default: cell.Value = value.ToString(); break;
        }
    }

    private static byte[] Save(XLWorkbook workbook)
    {
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static string ExamType(string type) => type switch
    {
        "Midterm" => "Vize", "Final" => "Final", "Makeup" => "Bütünleme", _ => type
    };

    private static string Format(string format) => format == "OpenEnded" ? "Açık Uçlu" : "Çoktan Seçmeli";

    private static string Term(string term) => term switch
    {
        "Fall" => "Güz", "Spring" => "Bahar", "Summer" => "Yaz", _ => term
    };

    private static string PlanName(string type) => type switch
    {
        "Midterm" => "Vize", "Final" => "Final", "Project" => "Proje", "Homework" => "Ödev",
        "Practice" => "Uygulama", "Quiz" => "Kısa Sınav", _ => type
    };
}
