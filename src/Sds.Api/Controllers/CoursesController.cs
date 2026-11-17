using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Api.Security;
using Sds.Application.Courses;

namespace Sds.Api.Controllers;

[ApiController]
[Route("api/courses")]
public class CoursesController(CourseService courses) : ControllerBase
{
    // Okuma: giriş yapmış herkes, ama yalnızca kendi kapsamındaki dersleri görür.
    [HttpGet]
    public async Task<ActionResult<List<CourseDto>>> List(CancellationToken ct) =>
        await courses.ListAsync(ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CourseDto>> Get(Guid id, CancellationToken ct) =>
        await courses.GetAsync(id, ct);

    [HttpPost]
    [Authorize(Policy = Policies.DepartmentHead)]
    public async Task<IActionResult> Create(CourseRequest request, CancellationToken ct)
    {
        var created = await courses.CreateAsync(request, ct);
        return Created($"/api/courses/{created.Id}", created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.DepartmentHead)]
    public async Task<ActionResult<CourseDto>> Update(Guid id, CourseRequest request, CancellationToken ct) =>
        await courses.UpdateAsync(id, request, ct);

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.DepartmentHead)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await courses.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/instructors")]
    [Authorize(Policy = Policies.DepartmentHead)]
    public async Task<ActionResult<CourseDto>> AddInstructor(
        Guid id, AssignInstructorRequest request, CancellationToken ct) =>
        await courses.AddInstructorAsync(id, request.UserId, ct, request.Role);

    [HttpDelete("{id:guid}/instructors/{userId:guid}")]
    [Authorize(Policy = Policies.DepartmentHead)]
    public async Task<ActionResult<CourseDto>> RemoveInstructor(Guid id, Guid userId, CancellationToken ct) =>
        await courses.RemoveInstructorAsync(id, userId, ct);

    /// <summary>Sorumlu öğretim elemanı dersine yardımcı atar (servis katmanında kontrol edilir).</summary>
    [HttpPost("{id:guid}/assistants")]
    public async Task<ActionResult<CourseDto>> AddAssistant(Guid id, AssignInstructorRequest request, CancellationToken ct) =>
        await courses.AddAssistantAsync(id, request.UserId, ct);

    /// <summary>Yardımcının yetkisini kaldırır: sorumlu öğretim elemanı ya da Bölüm Başkanlığı.</summary>
    [HttpDelete("{id:guid}/assistants/{userId:guid}")]
    public async Task<ActionResult<CourseDto>> RemoveAssistant(Guid id, Guid userId, CancellationToken ct) =>
        await courses.RemoveAssistantAsync(id, userId, ct);
}
