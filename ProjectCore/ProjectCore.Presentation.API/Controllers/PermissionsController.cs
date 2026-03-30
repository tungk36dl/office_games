using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProjectCore.Application.UseCases.Permissions.Scan;
using ProjectCore.Presentation.API.Models.Responses;

namespace ProjectCore.Presentation.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class PermissionsController : ControllerBase
{
    private readonly SyncPermissionsHandler _syncPermissionsHandler;

    public PermissionsController(SyncPermissionsHandler syncPermissionsHandler)
    {
        _syncPermissionsHandler = syncPermissionsHandler;
    }

    /// <summary>
    /// Scan all API controllers and sync permissions to database
    /// </summary>
    [HttpPost("scan")]
    public async Task<IActionResult> Scan(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var adminId = Guid.TryParse(userId, out var id) ? id : Guid.Empty;

        await _syncPermissionsHandler.Handle(adminId, cancellationToken);

        return Ok(ApiResponse.Ok("Permissions scanned successfully"));
    }
}
