using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Audit;
using Sds.Web.Models;
using Sds.Web.Security;

namespace Sds.Web.Controllers;

/// <summary>Denetim kayıtları (yalnızca okuma): Dekanlık Yönetimi.</summary>
[Authorize(Policy = Policies.Dean)]
public class AuditLogsController(AuditLogService audit) : Controller
{
    // [FromQuery]: "Action" alanı aksi halde rota değerinden ("Index") bağlanır ve işlem filtresi hiç çalışmaz.
    public async Task<IActionResult> Index([FromQuery] AuditLogFilter filter, CancellationToken ct)
    {
        var query = new AuditLogQuery
        {
            UserEmail = filter.UserEmail,
            Action = filter.Action,
            EntityType = filter.EntityType,
            EntityId = filter.EntityId,
            // Tarih kutuları yerel gün verir; gün başı/sonu UTC'ye çevrilir.
            From = filter.From?.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local).ToUniversalTime(),
            To = filter.To?.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Local).ToUniversalTime(),
            Page = Math.Max(1, filter.Page),
            PageSize = 50
        };
        return View(new AuditLogListViewModel(filter, await audit.ListAsync(query, ct)));
    }

    public async Task<IActionResult> Details(long id, CancellationToken ct) => View(await audit.GetAsync(id, ct));
}
