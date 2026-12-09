using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Sds.Application.Grading;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.DataAccess.Seeding;

/// <summary>
/// Sunum/deneme için dolu demo verisi (Seed:DemoData=true; Seed:DemoPassword ile demo hesapları açılmış olmalı).
/// Demo öğretim elemanının bölümünde: açık dönemde iki ders (biri vize+final tamam, biri yalnız vize), geçen yılın
/// kapalı döneminde aynı ders, öğrenme çıktıları ve soru eşleştirmeleri, 40 öğrencinin optik sonuçları, bir önlem,
/// bir devamsızlık işareti ve onay bekleyen iki talep. Bir kez yüklenir (DEMO101 varsa atlanır); veriler "DEMO" ile başlar.
/// </summary>
public static class DemoDataSeeder
{
    private const string Code1 = "DEMO101", Code2 = "DEMO205";

    private static readonly string[] FirstNames =
        ["Ahmet", "Ayşe", "Mehmet", "Zeynep", "Mustafa", "Elif", "Emre", "Fatma", "Burak", "Merve", "Can", "Selin", "Yusuf", "Büşra", "Kerem", "Esra", "Onur", "Derya", "Hakan", "Gizem"];
    private static readonly string[] LastNames =
        ["Yılmaz", "Kaya", "Demir", "Şahin", "Çelik", "Yıldız", "Aydın", "Öztürk", "Arslan", "Doğan", "Kılıç", "Aslan", "Çetin", "Koç", "Kurt", "Özdemir"];

    public static async Task SeedAsync(IServiceProvider services, bool enabled, CancellationToken ct = default)
    {
        if (!enabled)
            return;
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var log = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DemoData");

        var instructor = await db.Users.Include(u => u.Department).FirstOrDefaultAsync(u => u.Email == "demo.ogretim@sds.local", ct);
        var assistant = await db.Users.FirstOrDefaultAsync(u => u.Email == "demo.yardimci@sds.local", ct);
        if (instructor?.Department is null)
        {
            log.LogWarning("Demo verisi yüklenmedi: önce Seed:DemoPassword ile demo hesapları açılmalı.");
            return;
        }
        var department = instructor.Department;
        if (await db.Courses.IgnoreQueryFilters().AnyAsync(c => c.Code == Code1 && c.DepartmentId == department.Id, ct))
            return;

        var rules = await scope.ServiceProvider.GetRequiredService<GradingRulesService>().LatestForFacultyAsync(department.FacultyId, ct);
        await db.SaveChangesAsync(ct);

        var open = await db.AcademicTerms.Where(t => t.FacultyId == department.FacultyId && t.Status == TermStatus.Open)
            .OrderByDescending(t => t.Year).ThenByDescending(t => t.Season).FirstOrDefaultAsync(ct);
        if (open is null)
        {
            open = new AcademicTerm { FacultyId = department.FacultyId, Year = "2026-2027", Season = Term.Fall, GradingRuleSetId = rules.Id };
            db.AcademicTerms.Add(open);
        }
        var pastYear = PreviousYear(open.Year);
        var past = await db.AcademicTerms.FirstOrDefaultAsync(t => t.FacultyId == department.FacultyId && t.Year == pastYear && t.Season == open.Season, ct);
        if (past is null)
        {
            past = new AcademicTerm
            {
                FacultyId = department.FacultyId, Year = pastYear, Season = open.Season, GradingRuleSetId = rules.Id,
                Status = TermStatus.Closed, ClosedAt = DateTime.UtcNow.AddMonths(-6)
            };
            db.AcademicTerms.Add(past);
        }

        var random = new Random(2026);
        var current = Students("DEMO24", 40, random);
        var previous = Students("DEMO23", 36, random);
        db.Students.AddRange(current.Concat(previous).Where(s => !db.Students.Any(x => x.StudentNo == s.StudentNo)));
        await db.SaveChangesAsync(ct);
        current = await db.Students.Where(s => s.StudentNo.StartsWith("DEMO24")).OrderBy(s => s.StudentNo).ToListAsync(ct);
        previous = await db.Students.Where(s => s.StudentNo.StartsWith("DEMO23")).OrderBy(s => s.StudentNo).ToListAsync(ct);

        var exams = new List<Exam>();
        // Geçen yıl: aynı ders, vize + final (çıktı 4 zayıf).
        var pastCourse = NewCourse(db, Code1, "Algoritma ve Programlama (Demo)", past, department, instructor, null);
        var pastOutcomes = Outcomes(db, pastCourse);
        exams.Add(NewExam(db, pastCourse, instructor, "Vize", ExamType.Midterm, new DateOnly(2025, 11, 12), previous, pastOutcomes, random, weak: 3, ability: 0.55));
        exams.Add(NewExam(db, pastCourse, instructor, "Final", ExamType.Final, new DateOnly(2026, 1, 14), previous, pastOutcomes, random, weak: 3, ability: 0.58));

        // Bu dönem: aynı ders (vize + final, önlem sonrası çıktı 4 iyileşmiş) ve yalnız vizesi yapılmış ikinci ders.
        var course1 = NewCourse(db, Code1, "Algoritma ve Programlama (Demo)", open, department, instructor, assistant);
        var outcomes1 = Outcomes(db, course1);
        var vize1 = NewExam(db, course1, instructor, "Vize", ExamType.Midterm, new DateOnly(2026, 11, 10), current, outcomes1, random, weak: -1, ability: 0.62);
        var final1 = NewExam(db, course1, instructor, "Final", ExamType.Final, new DateOnly(2027, 1, 12), current, outcomes1, random, weak: -1, ability: 0.64);
        exams.AddRange([vize1, final1]);
        var course2 = NewCourse(db, Code2, "Veri Yapıları (Demo)", open, department, instructor, null);
        exams.Add(NewExam(db, course2, instructor, "Vize", ExamType.Midterm, new DateOnly(2026, 11, 14), current.Take(32).ToList(), Outcomes(db, course2), random, weak: 1, ability: 0.5));
        await db.SaveChangesAsync(ct);

        var grading = scope.ServiceProvider.GetRequiredService<GradingService>();
        foreach (var exam in exams)
            await grading.GradeAsync(exam, ct);

        foreach (var (course, exam, rate) in new[] { (pastCourse, exams[1], 42m), (course1, final1, 68m) })
            db.ImprovementActions.Add(new ImprovementAction
            {
                ExamId = exam.Id, CourseId = course.Id, Source = "Manual", Status = "Own", OutcomeNumber = 4, QuestionNumbers = "4, 8, 12",
                Text = "ÖÇ4 (özyineleme) için haftalık uygulama saati eklenecek ve ara değerlendirme yapılacak.",
                BaselineRate = rate, CreatedByUserId = instructor.Id
            });
        db.CourseStudentFailures.Add(new CourseStudentFailure
        {
            CourseId = course1.Id, StudentId = current[^1].Id, Kind = CourseFailKind.Attendance,
            Note = "Devamsızlık sınırı aşıldı (demo).", MarkedByUserId = instructor.Id
        });
        db.ApprovalRequests.Add(new ApprovalRequest
        {
            Kind = ApprovalKind.CourseOpen, RequestedByUserId = instructor.Id, DepartmentId = department.Id, FacultyId = department.FacultyId,
            Title = "DEMO310 Yapay Zekaya Giriş (Demo)", RequestNote = "Seçmeli ders olarak açılması isteniyor.",
            Payload = JsonSerializer.Serialize(new { code = "DEMO310", name = "Yapay Zekaya Giriş (Demo)", semester = 5, credit = 3, ects = 5,
                academicTermId = open.Id, departmentId = department.Id })
        });
        db.ApprovalRequests.Add(new ApprovalRequest
        {
            Kind = ApprovalKind.OpticalTemplateChange, RequestedByUserId = instructor.Id, DepartmentId = department.Id, FacultyId = department.FacultyId,
            Title = "Yeni optik form: Demo 100 soruluk form", RequestNote = "Yeni optik okuyucu formu için.",
            Payload = JsonSerializer.Serialize(new { name = "Demo 100 soruluk form", studentNoStart = 1, studentNoEnd = 10, fullNameStart = 11,
                fullNameEnd = 40, bookletStart = 41, bookletEnd = 41, answersStart = 43, optionCount = 5, blankMarker = " ", multipleMarker = "*", isActive = true })
        });
        db.AuditLogs.Add(new AuditLog
        {
            OccurredAt = DateTime.UtcNow, UserEmail = "system", Action = AuditActions.Create, EntityType = "Course",
            EntityId = course1.Id.ToString(), Summary = "Demo verisi yüklendi (seed)."
        });
        await db.SaveChangesAsync(ct);
        log.LogInformation("Demo verisi yüklendi: {Department} bölümünde {Count} sınav.", department.Name, exams.Count);
    }

    /// <summary>
    /// Açık dönemde örnek ders kataloğu (Seed:DemoData=true): eksik dersleri açar ve öğretim elemanlarına atar.
    /// Demo hesaplarının birkaç dersi olur; kalan dersler bölümdeki diğer öğretim elemanlarına (kurum verisinden gelenler)
    /// sırayla dağıtılır. Kod dönemde zaten varsa (silinmiş olsa bile) dokunulmaz; her açılışta yalnız eksikler eklenir.
    /// </summary>
    public static async Task SeedCourseCatalogAsync(IServiceProvider services, bool enabled, CancellationToken ct = default)
    {
        if (!enabled)
            return;
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var log = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DemoData");
        var demo = await db.Users.Include(u => u.Department).Where(u => u.Email.StartsWith("demo.") && u.Email.EndsWith("@sds.local"))
            .ToDictionaryAsync(u => u.Email, ct);
        if (!demo.TryGetValue("demo.ogretim@sds.local", out var teacher) || teacher.Department is null)
            return;
        var department = teacher.Department;
        var open = await db.AcademicTerms.Where(t => t.FacultyId == department.FacultyId && t.Status == TermStatus.Open)
            .OrderByDescending(t => t.Year).ThenByDescending(t => t.Season).FirstOrDefaultAsync(ct);
        if (open is null)
            return;

        User? Demo(string name) => demo.GetValueOrDefault($"demo.{name}@sds.local");
        var head = Demo("bolumbaskani");
        var helper = Demo("yardimci");
        // Bölümdeki diğer öğretim elemanları (Dekanlık rolü olanlar hariç), ada göre sırayla.
        var staff = (await db.Users.Where(u => u.DepartmentId == department.Id && u.IsActive && !u.Email.StartsWith("demo."))
                .OrderBy(u => u.FullName).ToListAsync(ct))
            .Where(u => u.Roles.HasFlag(UserRoles.Instructor) && !u.Roles.HasFlag(UserRoles.Dean)).ToList();
        var assistants = staff.Where(u => u.FullName.StartsWith("Arş. Gör.")).ToList();
        var lecturers = staff.Except(assistants).ToList();

        (string Code, string Name, int Semester, int Credit, int Ects, User? Responsible, User? Assistant)[] demoCourses =
        [
            ("BM102", "Nesne Yönelimli Programlama", 2, 4, 6, teacher, helper),
            ("BM203", "Veri Tabanı Yönetim Sistemleri", 3, 3, 5, teacher, null),
            ("BM301", "İşletim Sistemleri", 5, 3, 5, head, helper),
            ("BM305", "Bilgisayar Ağları", 5, 3, 5, head, null),
            ("BM207", "Yazılım Mühendisliği", 3, 3, 5, helper, teacher)
        ];
        (string Code, string Name, int Semester, int Credit, int Ects)[] catalog =
        [
            ("BM101", "Bilgisayar Mühendisliğine Giriş", 1, 2, 3), ("BM104", "Ayrık Matematik", 2, 3, 5),
            ("BM201", "Mantık Devreleri", 3, 3, 5), ("BM204", "Mikroişlemciler", 4, 3, 5),
            ("BM206", "Algoritma Analizi", 4, 3, 5), ("BM302", "Biçimsel Diller ve Otomatlar", 5, 3, 5),
            ("BM303", "Yapay Zeka", 5, 3, 5), ("BM304", "Bilgisayar Grafikleri", 6, 3, 5),
            ("BM306", "Web Programlama", 6, 3, 5), ("BM401", "Görüntü İşleme", 7, 3, 5),
            ("BM402", "Makine Öğrenmesi", 7, 3, 5), ("BM403", "Bilgi Güvenliği", 7, 3, 5),
            ("BM404", "Mobil Programlama", 8, 3, 5), ("BM405", "Bulut Bilişim", 8, 3, 5),
            ("BM406", "Derin Öğrenme", 8, 3, 5), ("BM407", "Gömülü Sistemler", 7, 3, 5)
        ];
        var planned = demoCourses.ToList();
        for (var i = 0; i < catalog.Length && lecturers.Count > 0; i++)
        {
            var c = catalog[i];
            planned.Add((c.Code, c.Name, c.Semester, c.Credit, c.Ects, lecturers[i % lecturers.Count],
                assistants.Count > 0 ? assistants[i % assistants.Count] : null));
        }

        var existing = (await db.Courses.IgnoreQueryFilters().Where(c => c.AcademicTermId == open.Id).Select(c => c.Code).ToListAsync(ct)).ToHashSet();
        var added = 0;
        foreach (var c in planned.Where(c => c.Responsible is not null && !existing.Contains(c.Code)))
        {
            var course = new Course
            {
                Code = c.Code, Name = c.Name, AcademicTermId = open.Id, DepartmentId = department.Id,
                Semester = c.Semester, Credit = c.Credit, Ects = c.Ects, MidtermWeight = 40
            };
            db.Courses.Add(course);
            db.CourseInstructors.Add(new CourseInstructor { CourseId = course.Id, UserId = c.Responsible!.Id, Role = CourseRole.Responsible });
            if (c.Assistant is not null && c.Assistant.Id != c.Responsible.Id)
                db.CourseInstructors.Add(new CourseInstructor { CourseId = course.Id, UserId = c.Assistant.Id, Role = CourseRole.Assistant });
            added++;
        }
        if (added == 0)
            return;
        db.AuditLogs.Add(new AuditLog
        {
            OccurredAt = DateTime.UtcNow, UserEmail = "system", Action = AuditActions.Create, EntityType = "Course",
            EntityId = open.Id.ToString(), Summary = $"Örnek ders kataloğu yüklendi (seed): {added} ders."
        });
        await db.SaveChangesAsync(ct);
        log.LogInformation("Örnek ders kataloğu: {Count} ders açıldı ve öğretim elemanlarına atandı.", added);
    }

    private static string PreviousYear(string year) =>
        year.Split('-') is [var a, var b] && int.TryParse(a, out var x) && int.TryParse(b, out var y) ? $"{x - 1}-{y - 1}" : "2025-2026";

    private static List<Student> Students(string prefix, int count, Random random) =>
        Enumerable.Range(1, count).Select(i => new Student
        {
            StudentNo = $"{prefix}{i:D4}",
            FullName = $"{FirstNames[random.Next(FirstNames.Length)]} {LastNames[random.Next(LastNames.Length)]}"
        }).ToList();

    private static Course NewCourse(AppDbContext db, string code, string name, AcademicTerm term, Department department, User instructor, User? assistant)
    {
        var course = new Course
        {
            Code = code, Name = name, AcademicTerm = term, AcademicTermId = term.Id, DepartmentId = department.Id,
            Semester = 3, Credit = 3, Ects = 5, MidtermWeight = 40
        };
        db.Courses.Add(course);
        db.CourseInstructors.Add(new CourseInstructor { CourseId = course.Id, UserId = instructor.Id, Role = CourseRole.Responsible });
        if (assistant is not null)
            db.CourseInstructors.Add(new CourseInstructor { CourseId = course.Id, UserId = assistant.Id, Role = CourseRole.Assistant });
        return course;
    }

    private static List<LearningOutcome> Outcomes(AppDbContext db, Course course)
    {
        string[] texts =
        [
            "Problemleri çözmek için algoritma tasarlar.",
            "Temel veri türlerini ve kontrol yapılarını kullanır.",
            "Fonksiyonlarla modüler program yazar.",
            "Özyinelemeli çözümler geliştirir ve analiz eder."
        ];
        var list = texts.Select((t, i) => new LearningOutcome { CourseId = course.Id, Number = i + 1, Description = t }).ToList();
        db.LearningOutcomes.AddRange(list);
        return list;
    }

    /// <param name="weak">Başarısı düşük tutulacak çıktının sırası (0 tabanlı); -1 = yok.</param>
    private static Exam NewExam(AppDbContext db, Course course, User instructor, string name, ExamType type, DateOnly date,
        List<Student> students, List<LearningOutcome> outcomes, Random random, int weak, double ability)
    {
        const int questionCount = 20;
        var exam = new Exam
        {
            CourseId = course.Id, Name = name, Type = type, Format = ExamFormat.MultipleChoice, Status = ExamStatus.Completed,
            ExamDate = date, QuestionCount = questionCount, MaxScore = 100, BookletCount = 1, CreatedByUserId = instructor.Id
        };
        db.Exams.Add(exam);

        var key = new string(Enumerable.Range(0, questionCount).Select(_ => (char)('A' + random.Next(5))).ToArray());
        var answerKey = new AnswerKey { ExamId = exam.Id, Booklet = "A" };
        for (var i = 1; i <= questionCount; i++)
        {
            var question = new ExamQuestion { ExamId = exam.Id, Number = i, MaxPoints = 5, Topic = $"Konu {(i - 1) % 4 + 1}" };
            db.ExamQuestions.Add(question);
            db.QuestionOutcomes.Add(new QuestionOutcome
            {
                ExamQuestionId = question.Id, LearningOutcomeId = outcomes[(i - 1) % outcomes.Count].Id,
                Status = LinkStatus.Approved, Source = LinkSource.Manual, IsPrimary = true
            });
            answerKey.Items.Add(new AnswerKeyItem { Position = i, CorrectOptions = key[i - 1].ToString() });
        }
        db.AnswerKeys.Add(answerKey);

        var lines = new StringBuilder();
        var file = new ExamFile
        {
            ExamId = exam.Id, Kind = FileKind.OpticalData, OriginalFileName = $"{course.Code}-{name.ToLowerInvariant()}-optik.txt",
            ContentType = "text/plain", Encoding = "UTF-8", UploadedByUserId = instructor.Id
        };
        var row = 0;
        foreach (var student in students)
        {
            db.ExamStudents.Add(new ExamStudent { ExamId = exam.Id, StudentId = student.Id });
            if (random.NextDouble() < 0.05)
                continue; // sınava girmedi
            var level = Math.Clamp(ability + (random.NextDouble() - 0.5) * 0.6, 0.1, 0.98);
            var answers = new char[questionCount];
            for (var i = 0; i < questionCount; i++)
            {
                var p = (i % outcomes.Count) == weak ? level * 0.55 : level;
                var roll = random.NextDouble();
                answers[i] = roll < p ? key[i] : roll < p + 0.08 ? '-' : (char)('A' + (key[i] - 'A' + 1 + random.Next(4)) % 5);
            }
            var text = new string(answers);
            lines.AppendLine($"{student.StudentNo,-10}{student.FullName,-30}A {text}");
            db.OpticalRecords.Add(new OpticalRecord
            {
                ExamId = exam.Id, ExamFileId = file.Id, RowNumber = ++row, RawStudentNo = student.StudentNo, RawFullName = student.FullName,
                Booklet = "A", RawAnswers = text, MatchStatus = MatchStatus.AutoMatched, SuggestedStudentId = student.Id
            });
        }
        var data = Encoding.UTF8.GetBytes(lines.ToString());
        file.SizeBytes = data.Length;
        file.Sha256 = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(data));
        file.Content = new ExamFileContent { ExamFileId = file.Id, Data = data };
        db.ExamFiles.Add(file);
        return exam;
    }
}
