using Microsoft.AspNetCore.Mvc;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Outcomes;
using Sds.Core.Enums;
using Sds.Web.Infrastructure;
using Sds.Web.Models;

namespace Sds.Web.Controllers;

/// <summary>Ders kazanımları. Yetki kuralları (Admin ya da derse atanmış öğretim üyesi) serviste uygulanır.</summary>
public class OutcomesController(OutcomeService outcomes, CourseService courses) : Controller
{
    [HttpPost]
    public async Task<IActionResult> Create(Guid courseId, LearningOutcomeRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return BackWithErrors(courseId);
        var created = await outcomes.CreateAsync(courseId, request, ct);
        TempData.Flash(FlashKind.Success, $"{created.Code} eklendi.");
        return BackToCourse(courseId);
    }

    public async Task<IActionResult> Edit(Guid courseId, Guid id, CancellationToken ct)
    {
        var course = await courses.GetAsync(courseId, ct);
        var outcome = (await outcomes.ListAsync(courseId, ct)).FirstOrDefault(o => o.Id == id)
            ?? throw new NotFoundException("Kazanım bulunamadı.");
        return View(new OutcomeEditViewModel(courseId, $"{course.Code} · {course.Name}", outcome));
    }

    [HttpPost]
    public async Task<IActionResult> Edit(Guid courseId, Guid id, LearningOutcomeRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return BackWithErrors(courseId);
        await outcomes.UpdateAsync(courseId, id, request, ct);
        TempData.Flash(FlashKind.Success, "Kazanım güncellendi.");
        return BackToCourse(courseId);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(Guid courseId, Guid id, CancellationToken ct)
    {
        await outcomes.DeleteAsync(courseId, id, ct);
        TempData.Flash(FlashKind.Success, "Kazanım silindi.");
        return BackToCourse(courseId);
    }

    [HttpPost]
    public async Task<IActionResult> Import(Guid courseId, OutcomeImportRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return BackWithErrors(courseId);
        Report(await outcomes.ImportAsync(courseId, Normalize(request.Replace, request.Source, request.Text), ct));
        return BackToCourse(courseId);
    }

    [HttpPost]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<IActionResult> ImportFile(Guid courseId, IFormFile? file, bool replace, OutcomeSource source, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
        {
            TempData.Flash(FlashKind.Error, "Bir dosya seçin.");
            return BackToCourse(courseId);
        }
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        Report(await outcomes.ImportFileAsync(courseId, file.FileName, buffer.ToArray(), replace,
            source == 0 ? OutcomeSource.Manual : source, ct));
        return BackToCourse(courseId);
    }

    private static OutcomeImportRequest Normalize(bool replace, OutcomeSource source, string text) =>
        new() { Text = text, Replace = replace, Source = source == 0 ? OutcomeSource.Manual : source };

    private void Report(OutcomeImportResultDto result) =>
        TempData.Flash(FlashKind.Success,
            $"İçe aktarıldı: {result.Created} yeni, {result.Updated} güncellendi" +
            (result.Deleted > 0 ? $", {result.Deleted} silindi." : "."));

    private IActionResult BackWithErrors(Guid courseId)
    {
        TempData.Flash(FlashKind.Error, string.Join("\n", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).Distinct()));
        return BackToCourse(courseId);
    }

    /// <summary>Formda "returnUrl" varsa (ör. sınav sihirbazı) oraya, yoksa ders sayfasına döner.</summary>
    private IActionResult BackToCourse(Guid courseId) =>
        this.ReturnOr(RedirectToAction("Details", "Courses", new { id = courseId }));
}
