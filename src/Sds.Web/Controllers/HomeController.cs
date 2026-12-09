using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Courses;
using Sds.Application.Exams;
using Sds.Web.Models;
using Sds.Web.Infrastructure;

namespace Sds.Web.Controllers;

public class HomeController(CourseService courses, ExamService exams) : Controller
{
    /// <summary>Yönetici rolündekiler (Dekan, Bölüm Başkanı) için "verdiğim dersler" görünümünü tutan çerez.</summary>
    public const string TeachingViewCookie = "sds_gorunum";

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var courseList = await courses.ListAsync(ct);
        var examList = await exams.ListAsync(null, ct);
        if (User.IsAccountManager() && User.IsInRole(nameof(Sds.Core.Enums.UserRoles.Instructor)) && Request.Cookies[TeachingViewCookie] == "ogretim"
            && Guid.TryParse(User.FindFirst(Security.Claims.Subject)?.Value, out var me))
        {
            courseList = courseList.Where(c => c.Instructors.Any(i => i.UserId == me)).ToList();
            var ids = courseList.Select(c => c.Id).ToHashSet();
            examList = examList.Where(e => ids.Contains(e.CourseId)).ToList();
            ViewData["TeachingView"] = true;
        }
        return View(new DashboardViewModel(courseList, examList));
    }

    /// <summary>Dekan/Bölüm Başkanı: tüm dersler ile kendi verdiği dersler arasında geçiş.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult SwitchView(bool teaching)
    {
        if (teaching)
            Response.Cookies.Append(TeachingViewCookie, "ogretim", new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Lax, Secure = Request.IsHttps, MaxAge = TimeSpan.FromDays(180) });
        else
            Response.Cookies.Delete(TeachingViewCookie);
        return RedirectToAction(nameof(Index));
    }

    [AllowAnonymous]
    public IActionResult Status(int id)
    {
        Response.StatusCode = id;
        var message = id switch
        {
            404 => "Aradığınız sayfa bulunamadı.",
            403 => "Bu sayfayı görüntüleme yetkiniz yok.",
            429 => "Çok fazla istek gönderildi. Lütfen biraz bekleyin.",
            _ => "İstek tamamlanamadı."
        };
        return View("Error", new ErrorViewModel(id, message));
    }

    [AllowAnonymous]
    public IActionResult Error() =>
        View(new ErrorViewModel(500, "Beklenmeyen bir hata oluştu. Lütfen tekrar deneyin."));
}
