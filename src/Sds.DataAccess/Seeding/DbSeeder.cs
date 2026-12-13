using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Sds.Application.Abstractions;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.DataAccess.Seeding;

public static class DbSeeder
{
    /// <summary>
    /// Bekleyen migration'ları uygular (canlı ortamda açılışta çalışır). 7.6: <paramref name="migrationConnection"/>
    /// verilirse şema değişikliği bu (tablo sahibi) hesapla yapılır; uygulama kısıtlı hesapla (yalnız veri okuma/yazma,
    /// DDL yok) çalışır. Bkz. scripts/kisitli-kullanici.sql.
    /// </summary>
    public static async Task MigrateAsync(IServiceProvider services, string? migrationConnection = null, CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(migrationConnection))
        {
            var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(migrationConnection).UseSnakeCaseNamingConvention().Options;
            await using var owner = new AppDbContext(options);
            await owner.Database.MigrateAsync(ct);
            return;
        }
        using var scope = services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync(ct);
    }

    /// <summary>
    /// İlk Dekanlık Yönetimi hesabını oluşturur (geçici şifre, ilk girişte değişmek zorunda). Yönergede teknik yönetici
    /// rolü yoktur; kurulumdaki ilk hesap fakültenin Dekanlığıdır. Hesap, verilen bölüme (yoksa ilk bölüme) bağlanır;
    /// hiç fakülte/bölüm yoksa ayardaki adlarla oluşturulur. Daha önce bu yolla hesap oluşturulduysa ya da e-posta
    /// kayıtlıysa bir şey yapmaz. Kurum verisi dosyasından sonra çağrılır.
    /// </summary>
    public const string AdminSeedSummary = "İlk Dekanlık Yönetimi hesabı oluşturuldu (seed)";

    public static async Task SeedAdminAsync(IServiceProvider services, string? email, string? password,
        string? facultyName = null, string? departmentName = null, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return;

        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        email = email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email, ct)) return;
        // Yalnız bu yolla (ilk Dekanlık) açılmış hesap varsa durulur; kurum verisi dosyasının ve demo hesaplarının
        // "system" kayıtları bunu engellemez.
        if (await db.AuditLogs.AnyAsync(l => l.UserEmail == "system" && l.EntityType == "User" && l.Summary == AdminSeedSummary, ct)) return;

        var department = await FindOrCreateDepartmentAsync(db, facultyName, departmentName, ct);
        var dean = new User
        {
            Email = email,
            PasswordHash = hasher.Hash(password),
            FullName = "Dekanlık Yönetimi",
            Roles = UserRoles.Dean,
            Department = department,
            IsActive = true,
            MustChangePassword = true
        };
        db.Users.Add(dean);
        db.AuditLogs.Add(new AuditLog
        {
            OccurredAt = DateTime.UtcNow,
            UserEmail = "system",
            Action = AuditActions.Create,
            EntityType = "User",
            EntityId = dean.Id.ToString(),
            Summary = AdminSeedSummary
        });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>E-posta → (ad, roller) — demo hesapları. Yardımcılık derse göre atanır (rol değil).</summary>
    public static readonly IReadOnlyList<(string Email, string Name, UserRoles Roles)> DemoAccounts =
    [
        ("demo.bolumbaskani@sds.local", "Demo Bölüm Başkanı", UserRoles.DepartmentHead | UserRoles.Instructor),
        ("demo.ogretim@sds.local", "Demo Öğretim Elemanı", UserRoles.Instructor),
        ("demo.yardimci@sds.local", "Demo Yardımcı Öğretim Elemanı", UserRoles.Instructor)
    ];

    /// <summary>
    /// Tanıtım için isteğe bağlı demo hesapları (Seed:DemoPassword verilirse): ilk Dekanlık hesabının bölümünde bir
    /// Bölüm Başkanı ve iki öğretim elemanı; hepsi aynı şifreyle, şifre değiştirme zorunluluğu olmadan. Şifre depoda
    /// değil ayarda/gizli anahtarda durur; 12 karakterden kısaysa hesap açılmaz. Var olan e-postaya dokunulmaz.
    /// Yalnız sentetik veriyle çalışan tanıtım ortamında kullanılır.
    /// </summary>
    public static async Task SeedDemoAccountsAsync(IServiceProvider services, string? adminEmail, string? password,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 12)
            return;
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        // Verilen Dekanlık hesabının bölümü; yoksa (ör. daha önce başka adresle kurulmuşsa) ilk Dekanlık hesabının bölümü.
        var adminAddress = adminEmail?.Trim().ToLowerInvariant();
        var departmentId = await db.Users.Where(u => u.Email == adminAddress).Select(u => u.DepartmentId).FirstOrDefaultAsync(ct)
            ?? await db.Users.Where(u => u.DepartmentId != null && ((int)u.Roles & (int)UserRoles.Dean) != 0)
                .OrderBy(u => u.CreatedAt).Select(u => u.DepartmentId).FirstOrDefaultAsync(ct);
        if (departmentId is null)
            return;
        foreach (var (email, name, roles) in DemoAccounts)
        {
            if (await db.Users.AnyAsync(u => u.Email == email, ct))
                continue;
            var user = new User
            {
                Email = email, PasswordHash = hasher.Hash(password), FullName = name, Roles = roles,
                DepartmentId = departmentId, IsActive = true, MustChangePassword = false
            };
            db.Users.Add(user);
            db.AuditLogs.Add(new AuditLog
            {
                OccurredAt = DateTime.UtcNow, UserEmail = "system", Action = AuditActions.Create, EntityType = "User",
                EntityId = user.Id.ToString(), Summary = $"Demo hesabı oluşturuldu (seed): {name}"
            });
        }
        await db.SaveChangesAsync(ct);
    }

    private static async Task<Department> FindOrCreateDepartmentAsync(
        AppDbContext db, string? facultyName, string? departmentName, CancellationToken ct)
    {
        facultyName = string.IsNullOrWhiteSpace(facultyName) ? null : facultyName.Trim();
        departmentName = string.IsNullOrWhiteSpace(departmentName) ? null : departmentName.Trim();

        var existing = await db.Departments.Include(d => d.Faculty)
            .Where(d => (facultyName == null || d.Faculty.Name == facultyName) && (departmentName == null || d.Name == departmentName))
            .OrderBy(d => d.CreatedAt)
            .FirstOrDefaultAsync(ct);
        if (existing is not null)
            return existing;

        var faculty = await db.Faculties.FirstOrDefaultAsync(f => f.Name == (facultyName ?? DefaultFaculty), ct)
                      ?? new Faculty { Name = facultyName ?? DefaultFaculty };
        if (db.Entry(faculty).State == EntityState.Detached)
            db.Faculties.Add(faculty);
        var department = new Department { Faculty = faculty, Name = departmentName ?? DefaultDepartment };
        db.Departments.Add(department);
        return department;
    }

    private const string DefaultFaculty = "Teknoloji Fakültesi";
    private const string DefaultDepartment = "Bilgisayar Mühendisliği";

    /// <summary>
    /// Hiç optik şablon yoksa standart bir şablon ekler (öğrenci no 1-12, ad soyad 13-30, kitapçık 31,
    /// cevaplar 32. karakterden itibaren, 5 şık). Yönetici bunu düzenleyebilir ya da yenisini ekleyebilir.
    /// </summary>
    public static async Task SeedDefaultTemplateAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (await db.OpticalTemplates.AnyAsync(ct))
            return;
        var template = new OpticalTemplate
        {
            Name = "Standart Optik Form",
            StudentNoStart = 1, StudentNoEnd = 12,
            FullNameStart = 13, FullNameEnd = 30,
            BookletStart = 31, BookletEnd = 31,
            AnswersStart = 32, OptionCount = 5,
            BlankMarker = " ", MultipleMarker = "*",
            Encoding = "UTF-8",
            IsActive = true
        };
        db.OpticalTemplates.Add(template);
        // 3.5: kurulumdaki şablonun da 1. sürümü olur (kaydeden: sistem).
        await Sds.Application.Common.Versioning.AddAsync(db, Sds.Application.Common.Versioning.OpticalTemplate, template.Id, "",
            Sds.Application.OpticalTemplates.OpticalTemplateService.SnapshotContent(template), null, ct);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Kurum verisi dosyasındaki fakülte, bölüm ve öğretim elemanlarından eksik olanları ekler; var olanlara dokunmaz.
    /// Her dosya bir kez uygulanır (audit_logs'a işlenir); sonraki düzeltmeler (ör. e-posta) arayüzden yapılır ve
    /// yeniden başlatmada geri alınmaz. Kişi, aynı e-posta ya da bölümde aynı ad soyadla kayıtlıysa atlanır.
    /// Hesaplar tahmin edilemeyen bir şifreyle açılır: yönetici "Şifreyi sıfırla" ile geçici şifre verir
    /// ya da kişi "Şifremi Unuttum" ile talep gönderir.
    /// </summary>
    public static async Task SeedOrganizationAsync(IServiceProvider services, string? file, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(file)) return;
        // Birden çok dosya ";" ile verilebilir (ör. bölüm görev dağılımı ve Bologna'dan çıkarılan kurum verisi).
        var files = file.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (files.Length > 1)
        {
            foreach (var f in files)
                await SeedOrganizationAsync(services, f, ct);
            return;
        }

        var path = ResolvePath(file)
            ?? throw new FileNotFoundException($"Kurum verisi dosyası bulunamadı (Seed:OrganizationFile): {file}");
        await using var stream = File.OpenRead(path);
        var data = await JsonSerializer.DeserializeAsync<OrganizationSeed>(stream,
                       new JsonSerializerOptions(JsonSerializerDefaults.Web), ct)
                   ?? throw new InvalidDataException($"Kurum verisi dosyası boş: {path}");

        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DbSeeder));

        var fileName = Path.GetFileName(path);
        if (await db.AuditLogs.AnyAsync(l => l.EntityType == OrganizationSeedEntity && l.EntityId == fileName, ct)) return;

        var emails = (await db.Users.Select(u => u.Email).ToListAsync(ct)).ToHashSet();
        // Tüm yeni hesaplara, kimsenin bilmediği tek bir rastgele şifrenin özeti verilir (bin kişilik dosyada
        // her hesap için ayrı bcrypt hesaplamak açılışı dakikalarca uzatırdı). Giriş için yönetici şifre sıfırlar.
        string? unusableHash = null;
        int faculties = 0, departments = 0, users = 0;

        foreach (var f in data.Faculties)
        {
            var faculty = await db.Faculties.Include(x => x.Departments)
                .FirstOrDefaultAsync(x => x.Name == f.Name.Trim(), ct);
            if (faculty is null)
            {
                faculty = new Faculty { Name = f.Name.Trim() };
                db.Faculties.Add(faculty);
                faculties++;
            }

            foreach (var d in f.Departments)
            {
                var department = faculty.Departments.FirstOrDefault(x => x.Name == d.Name.Trim());
                if (department is null)
                {
                    department = new Department { Faculty = faculty, Name = d.Name.Trim() };
                    db.Departments.Add(department);
                    departments++;
                }

                var names = db.Entry(department).State == EntityState.Added
                    ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                    : (await db.Users.Where(u => u.DepartmentId == department.Id).Select(u => u.FullName).ToListAsync(ct))
                        .ToHashSet(StringComparer.OrdinalIgnoreCase);

                foreach (var s in d.Staff)
                {
                    var email = s.Email.Trim().ToLowerInvariant();
                    if (emails.Contains(email) || !names.Add(s.FullName.Trim())) continue;
                    emails.Add(email);

                    db.Users.Add(new User
                    {
                        Email = email,
                        FullName = s.FullName.Trim(),
                        StaffNumber = s.StaffNumber?.Trim() ?? string.Empty,
                        Roles = ParseRoles(s.Roles, email),
                        Department = department,
                        PasswordHash = unusableHash ??= hasher.Hash(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))),
                        IsActive = true,
                        MustChangePassword = true
                    });
                    users++;
                }
            }
        }

        var summary = $"Kurum verisi yüklendi: {faculties} fakülte, {departments} bölüm, {users} kullanıcı eklendi.";
        db.AuditLogs.Add(new AuditLog
        {
            OccurredAt = DateTime.UtcNow,
            UserEmail = "system",
            Action = AuditActions.Create,
            EntityType = OrganizationSeedEntity,
            EntityId = fileName,
            Summary = summary
        });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is DbUpdateException or Sds.Application.Common.ConflictException)
        {
            // Web ve API aynı veritabanıyla birlikte açılınca dosyayı ikisi birden yüklemeye çalışabilir;
            // önce bitiren yazar, diğeri işi tamamlanmış sayar.
            if (!await AppliedByOtherAsync(services, fileName, ct))
                throw;
            logger.LogInformation("Kurum verisi başka bir süreç tarafından yüklendi ({File}).", fileName);
            return;
        }
        logger.LogInformation("{Summary} ({File})", summary, fileName);
    }

    private const string OrganizationSeedEntity = "OrganizationSeed";

    private static async Task<bool> AppliedByOtherAsync(IServiceProvider services, string fileName, CancellationToken ct)
    {
        for (var attempt = 0; attempt < 30; attempt++)
        {
            using var scope = services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            if (await db.AuditLogs.AnyAsync(l => l.EntityType == OrganizationSeedEntity && l.EntityId == fileName, ct))
                return true;
            await Task.Delay(1000, ct);
        }
        return false;
    }

    private static string? ResolvePath(string file)
    {
        if (Path.IsPathRooted(file)) return File.Exists(file) ? file : null;
        return new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() }
            .Select(dir => Path.Combine(dir, file))
            .FirstOrDefault(File.Exists);
    }

    private static UserRoles ParseRoles(string[]? names, string email)
    {
        if (names is null || names.Length == 0) return UserRoles.Instructor;
        var roles = UserRoles.None;
        foreach (var name in names)
        {
            if (!Enum.TryParse<UserRoles>(name, ignoreCase: true, out var role) || role == UserRoles.None || !Enum.IsDefined(role))
                throw new InvalidDataException($"Kurum verisinde geçersiz rol ({email}): {name}");
            roles |= role;
        }
        return roles;
    }

    private sealed record OrganizationSeed(List<FacultySeed> Faculties);
    private sealed record FacultySeed(string Name, List<DepartmentSeed> Departments);
    private sealed record DepartmentSeed(string Name, List<StaffSeed> Staff);
    private sealed record StaffSeed(string FullName, string Email, string? StaffNumber, string[]? Roles);
}
