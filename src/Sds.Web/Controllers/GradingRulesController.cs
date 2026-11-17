using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Grading;
using Sds.Application.Terms;
using Sds.Core.Enums;
using Sds.Web.Infrastructure;
using Sds.Web.Models;
using Sds.Web.Security;

namespace Sds.Web.Controllers;

/// <summary>Not kuralları: Dekanlık Yönetimi yeni sürüm yayımlar; geçmiş sürümler ve bağlı dönemler görünür.</summary>
[Authorize(Policy = Policies.Dean)]
public class GradingRulesController(GradingRulesService rules, AcademicTermService terms) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct) => View(await ModelAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Publish(GradingRulesRequest request, CancellationToken ct)
    {
        // Boş bırakılan harf satırları gönderilmiş sayılmaz; aralıkların kuralları serviste doğrulanır.
        foreach (var key in ModelState.Keys.Where(k => k.StartsWith("LetterGrades[")).ToList())
            ModelState.Remove(key);
        request = new GradingRulesRequest
        {
            LetterGrades = request.LetterGrades.Where(b => !string.IsNullOrWhiteSpace(b.Letter)).ToList(),
            PassingLetter = request.PassingLetter, PassingScore = request.PassingScore, MinFinalScore = request.MinFinalScore,
            DefaultMidtermWeight = request.DefaultMidtermWeight, OutcomeWeakThreshold = request.OutcomeWeakThreshold,
            OutcomeGoodThreshold = request.OutcomeGoodThreshold, ApplyFromTermId = request.ApplyFromTermId, Note = request.Note
        };
        if (!ModelState.IsValid)
            return View(nameof(Index), await ModelAsync(ct, request));
        var created = await rules.PublishAsync(request, ct);
        TempData.Flash(FlashKind.Success,
            $"Not kuralları {created.Version}. sürüm yayımlandı; {created.Terms.Count} açık döneme uygulandı.");
        return RedirectToAction(nameof(Index));
    }

    private async Task<GradingRulesViewModel> ModelAsync(CancellationToken ct, GradingRulesRequest? posted = null) =>
        new(await rules.ListAsync(ct),
            (await terms.ListAsync(ct)).Where(t => t.Status == nameof(TermStatus.Open)).ToList(),
            posted);
}
