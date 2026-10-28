using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Courses;
using Sds.Application.Exams;
using Sds.Web.Models;

namespace Sds.Web.Controllers;

public class HomeController(CourseService courses, ExamService exams) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var courseList = await courses.ListAsync(ct);
        var examList = await exams.ListAsync(null, ct);
        return View(new DashboardViewModel(courseList, examList));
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
