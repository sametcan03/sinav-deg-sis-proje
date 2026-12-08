using Microsoft.Extensions.DependencyInjection;
using Sds.Application.Abstractions;
using Sds.Application.Audit;

namespace Sds.Application.Tests;

/// <summary>Dekanlığın izlediği hata kaydı: yol ve tür yazılır, kişisel veri maskelenir, kayıt numarası döner.</summary>
public class ErrorLogTests
{
    private sealed class Writer : IAuditLogWriter
    {
        public List<AuditEntry> Entries { get; } = [];
        public Task WriteAsync(AuditEntry entry, CancellationToken ct) { Entries.Add(entry); return Task.CompletedTask; }
    }

    [Fact]
    public async Task Unexpected_error_is_recorded_without_personal_data()
    {
        var writer = new Writer();
        var services = new ServiceCollection().AddSingleton<IAuditLogWriter>(writer)
            .AddSingleton<ICurrentUser>(new FakeCurrentUser()).BuildServiceProvider();
        var ex = new InvalidOperationException("Öğrenci 203302001 (ali@ornek.edu.tr) bulunamadı\nyığın satırı");
        var id = await ErrorLog.RecordAsync(services, ex, "POST", "/Exams/Scores/1", "10.0.0.1");

        var e = Assert.Single(writer.Entries);
        Assert.Equal(("Error", "Sistem", id), (e.Action, e.EntityType, e.EntityId!.Value));
        Assert.Equal("POST /Exams/Scores/1 · InvalidOperationException: Öğrenci *** (***@***) bulunamadı", e.Summary);
        Assert.Equal("test@test.local", e.UserEmail);
    }

    [Fact]
    public async Task Failing_writer_does_not_throw()
    {
        var services = new ServiceCollection().BuildServiceProvider(); // yazıcı yok
        var id = await ErrorLog.RecordAsync(services, new Exception("x"), "GET", "/", null);
        Assert.NotEqual(Guid.Empty, id);
    }
}
