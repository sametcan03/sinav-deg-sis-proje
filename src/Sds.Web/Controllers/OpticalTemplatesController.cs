using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.OpticalTemplates;
using Sds.Web.Infrastructure;
using Sds.Web.Models;
using Sds.Web.Security;

namespace Sds.Web.Controllers;

[Authorize(Policy = Policies.Dean)]
public class OpticalTemplatesController(OpticalTemplateService templates) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct) => View(await templates.ListAsync(ct));

    public IActionResult Create() => View("Form", new OpticalTemplateFormViewModel(null));

    [HttpPost]
    public async Task<IActionResult> Create(OpticalTemplateRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View("Form", new OpticalTemplateFormViewModel(null, request));
        var created = await templates.CreateAsync(request, ct);
        TempData.Flash(FlashKind.Success, $"\"{created.Name}\" oluşturuldu. Örnek satırlarla deneyebilirsiniz.");
        return RedirectToAction(nameof(Preview), new { id = created.Id });
    }

    public async Task<IActionResult> Edit(Guid id, CancellationToken ct) =>
        View("Form", new OpticalTemplateFormViewModel(await templates.GetAsync(id, ct), null, await templates.VersionsAsync(id, ct)));

    [HttpPost]
    public async Task<IActionResult> Edit(Guid id, OpticalTemplateRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View("Form", new OpticalTemplateFormViewModel(await templates.GetAsync(id, ct), request));
        await templates.UpdateAsync(id, request, ct);
        TempData.Flash(FlashKind.Success, "Şablon güncellendi.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await templates.DeleteAsync(id, ct);
        TempData.Flash(FlashKind.Success, "Şablon silindi.");
        return RedirectToAction(nameof(Index));
    }

    // Önizleme yalnızca Dekanlık Yönetimine açık; öğretim elemanları sınav ekranında şablonun okuduğu değerleri görür.
    public async Task<IActionResult> Preview(Guid id, CancellationToken ct) =>
        View(new OpticalPreviewViewModel(await templates.GetAsync(id, ct), 20, "", null));

    [HttpPost]
    public async Task<IActionResult> Preview(Guid id, int questionCount, string? lines, CancellationToken ct)
    {
        var template = await templates.GetAsync(id, ct);
        var rows = (lines ?? "").Replace("\r", "").Split('\n').Where(l => l.Trim().Length > 0).Take(20).ToList();
        if (rows.Count == 0 || questionCount is < 1 or > 200)
        {
            TempData.Flash(FlashKind.Error, "Soru sayısı 1-200 arasında olmalı ve en az bir satır girilmeli.");
            return View(new OpticalPreviewViewModel(template, questionCount, lines ?? "", null));
        }
        var result = await templates.PreviewAsync(id, new OpticalPreviewRequest { QuestionCount = questionCount, Lines = rows }, ct);
        return View(new OpticalPreviewViewModel(template, questionCount, lines!, result));
    }
}
