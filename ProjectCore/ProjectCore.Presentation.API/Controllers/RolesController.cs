using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProjectCore.Application.UseCases.Roles.Commands.CreateRole;
using ProjectCore.Application.UseCases.Roles.Commands.DeleteRole;
using ProjectCore.Application.UseCases.Roles.Commands.UpdateRole;
using ProjectCore.Application.UseCases.Roles.Queries.GetAllRoles;
using ProjectCore.Application.UseCases.Roles.Queries.GetDataRoles;
using ProjectCore.Application.UseCases.Roles.Queries.GetRoleById;
using ProjectCore.Domain.Interfaces.RoleRepository;
using ProjectCore.Presentation.API.Models.Requests;
using ProjectCore.Presentation.API.Models.Responses;

namespace ProjectCore.Presentation.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class RolesController : ControllerBase
{
    private readonly GetAllRolesHandler _getAllRolesHandler;
    private readonly GetDataRolesHandler _getDataRolesHandler;
    private readonly GetRoleByIdHandler _getRoleByIdHandler;
    private readonly CreateRoleHandler _createRoleHandler;
    private readonly UpdateRoleHandler _updateRoleHandler;
    private readonly DeleteRoleHandler _deleteRoleHandler;

    public RolesController(
        GetAllRolesHandler getAllRolesHandler,
        GetDataRolesHandler getDataRolesHandler,
        GetRoleByIdHandler getRoleByIdHandler,
        CreateRoleHandler createRoleHandler,
        UpdateRoleHandler updateRoleHandler,
        DeleteRoleHandler deleteRoleHandler)
    {
        _getAllRolesHandler = getAllRolesHandler;
        _getDataRolesHandler = getDataRolesHandler;
        _getRoleByIdHandler = getRoleByIdHandler;
        _createRoleHandler = createRoleHandler;
        _updateRoleHandler = updateRoleHandler;
        _deleteRoleHandler = deleteRoleHandler;
    }

    private Guid CurrentUserId =>
        Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>
    /// Get paginated roles with search
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? keyword,
        [FromQuery] string? name,
        [FromQuery] string? sortBy,
        [FromQuery] bool sortDescending = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var search = new RoleSearch
        {
            Keyword = keyword,
            Name = name,
            SortBy = sortBy,
            SortDescending = sortDescending,
            Page = page,
            PageSize = pageSize
        };

        var result = await _getDataRolesHandler.Handle(search, cancellationToken);
        return Ok(ApiResponse<object>.Ok(result));
    }

    /// <summary>
    /// Get role by ID
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var role = await _getRoleByIdHandler.Handle(
            new GetRoleByIdQuery { Id = id },
            cancellationToken);

        if (role is null)
            return NotFound(ApiResponse.Fail("Role not found"));

        return Ok(ApiResponse<object>.Ok(role));
    }

    /// <summary>
    /// Create a new role
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateRoleRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CreateRoleCommand
        {
            RoleName = request.RoleName,
            Description = request.Description,
            CreatedBy = CurrentUserId
        };

        var roleId = await _createRoleHandler.Handle(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = roleId },
            ApiResponse<object>.Ok(new { id = roleId }, "Role created successfully"));
    }

    /// <summary>
    /// Update an existing role
    /// </summary>
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdateRoleRequest request,
        CancellationToken cancellationToken)
    {
        var command = new UpdateRoleCommand
        {
            Id = id,
            Name = request.Name,
            Description = request.Description,
            UpdatedBy = CurrentUserId
        };

        await _updateRoleHandler.Handle(command, cancellationToken);
        return Ok(ApiResponse.Ok("Role updated successfully"));
    }

    /// <summary>
    /// Delete a role
    /// </summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(
        Guid id,
        CancellationToken cancellationToken)
    {
        await _deleteRoleHandler.Handle(
            new DeleteRoleCommand { Id = id },
            cancellationToken);

        return Ok(ApiResponse.Ok("Role deleted successfully"));
    }
}
