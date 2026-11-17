using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Bologna;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Terms;
using Sds.Core.Enums;
using Sds.Web.Infrastructure;
using Sds.Web.Models;
using Sds.Web.Security;

namespace Sds.Web.Controllers;

/// <summary>"Bologna'dan Dersleri Getir": Bölüm Başkanlığı dosyayı yükler, değişiklikleri görür ve onaylar.</summary>
[Authorize(Policy = Policies.DepartmentHead)]
public class BolognaController(BolognaImportService bologna, CourseService courses, AcademicTermService terms) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct) => View(await FormAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Preview(Guid departmentId, Guid academicTermId, IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            throw new BadRequestException("Dosya seçilmedi.", "file");
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        var data = buffer.ToArray();
        var preview = await bologna.PreviewAsync(departmentId, academicTermId, file.FileName, data, ct);
        return View(new BolognaPreviewViewModel(preview, file.FileName, Convert.ToBase64String(data)));
    }

    [HttpPost]
    public async Task<IActionResult> Apply(Guid departmentId, Guid academicTermId, string fileName, string data, CancellationToken ct)
    {
        var result = await bologna.ApplyAsync(departmentId, academicTermId, fileName, Convert.FromBase64String(data), ct);
        TempData.Flash(FlashKind.Success,
            $"Bologna aktarımı uygulandı: {result.CoursesCreated} yeni ders, {result.CoursesUpdated} güncellenen ders, " +
            $"{result.OutcomesAdded} yeni ve {result.OutcomesUpdated} güncellenen öğrenme çıktısı" +
            (result.OutcomesVersioned > 0 ? $"; soruya bağlı {result.OutcomesVersioned} çıktının yeni sürümü açıldı (eski sınavlar eski sürümde)." : "."));
        return RedirectToAction("Index", "Courses");
    }

    private async Task<BolognaFormViewModel> FormAsync(CancellationToken ct) =>
        new(await courses.DefinableDepartmentsAsync(ct),
            (await terms.ListAsync(ct)).Where(t => t.Status == nameof(TermStatus.Open)).ToList());
}
