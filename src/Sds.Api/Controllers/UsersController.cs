using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Api.Security;
using Sds.Application.Users;

namespace Sds.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Policy = Policies.AccountManager)]
public class UsersController(UserService users) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<UserDto>>> List([FromQuery] string? search, CancellationToken ct) =>
        await users.ListAsync(search, ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<UserDto>> Get(Guid id, CancellationToken ct) =>
        await users.GetAsync(id, ct);

    [HttpPost]
    public async Task<IActionResult> Create(CreateUserRequest request, CancellationToken ct)
    {
        var result = await users.CreateAsync(request, ct);
        return Created($"/api/users/{result.User.Id}", result);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<UserDto>> Update(Guid id, UpdateUserRequest request, CancellationToken ct) =>
        await users.UpdateAsync(id, request, ct);

    [HttpPost("{id:guid}/reset-password")]
    public async Task<ActionResult<ResetPasswordResult>> ResetPassword(Guid id, CancellationToken ct) =>
        await users.ResetPasswordAsync(id, ct);
}
