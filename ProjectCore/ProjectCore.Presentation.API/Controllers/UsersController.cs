using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProjectCore.Application.Common.Security;
using ProjectCore.Application.UseCases.Roles.Queries.GetAllRoles;
using ProjectCore.Application.UseCases.Users.Commands.CreateUser;
using ProjectCore.Application.UseCases.Users.Commands.DeleteUser;
using ProjectCore.Application.UseCases.Users.Commands.UpdateUser;
using ProjectCore.Application.UseCases.Users.Queries.GetDataUsers;
using ProjectCore.Application.UseCases.Users.Queries.GetUserById;
using ProjectCore.Domain.Interfaces.UserRepository;
using ProjectCore.Presentation.API.Models.Requests;
using ProjectCore.Presentation.API.Models.Responses;

namespace ProjectCore.Presentation.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class UsersController : ControllerBase
{
    private readonly GetDataUserHandler _getDataUserHandler;
    private readonly GetUserByIdHandler _getUserByIdHandler;
    private readonly GetAllRolesHandler _getAllRolesHandler;
    private readonly CreateUserHandler _createUserHandler;
    private readonly UpdateUserHandler _updateUserHandler;
    private readonly DeleteUserHandler _deleteUserHandler;
    private readonly IPasswordHasher _passwordHasher;

    public UsersController(
        GetDataUserHandler getDataUserHandler,
        GetUserByIdHandler getUserByIdHandler,
        GetAllRolesHandler getAllRolesHandler,
        CreateUserHandler createUserHandler,
        UpdateUserHandler updateUserHandler,
        DeleteUserHandler deleteUserHandler,
        IPasswordHasher passwordHasher)
    {
        _getDataUserHandler = getDataUserHandler;
        _getUserByIdHandler = getUserByIdHandler;
        _getAllRolesHandler = getAllRolesHandler;
        _createUserHandler = createUserHandler;
        _updateUserHandler = updateUserHandler;
        _deleteUserHandler = deleteUserHandler;
        _passwordHasher = passwordHasher;
    }

    private Guid CurrentUserId =>
        Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>
    /// Get paginated users with search/filter
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? keyword,
        [FromQuery] string? userName,
        [FromQuery] string? email,
        [FromQuery] string? fullName,
        [FromQuery] string? gender,
        [FromQuery] Guid? roleId,
        [FromQuery] string? sortBy,
        [FromQuery] bool sortDescending = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var search = new UserSearch
        {
            Keyword = keyword,
            UserName = userName,
            Email = email,
            FullName = fullName,
            Gender = gender,
            RoleId = roleId,
            SortBy = sortBy,
            SortDescending = sortDescending,
            Page = page,
            PageSize = pageSize
        };

        var result = await _getDataUserHandler.Handle(search, cancellationToken);
        return Ok(ApiResponse<object>.Ok(result));
    }

    /// <summary>
    /// Get user by ID
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var user = await _getUserByIdHandler.Handle(
            new GetUserByIdQuery { UserId = id },
            cancellationToken);

        if (user is null)
            return NotFound(ApiResponse.Fail("User not found"));

        return Ok(ApiResponse<object>.Ok(user));
    }

    /// <summary>
    /// Get all roles (for dropdown in user form)
    /// </summary>
    [HttpGet("roles")]
    public async Task<IActionResult> GetRoles()
    {
        var roles = await _getAllRolesHandler.Handle();
        return Ok(ApiResponse<object>.Ok(roles));
    }

    /// <summary>
    /// Create a new user
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateUserRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CreateUserCommand
        {
            UserName = request.UserName,
            Email = request.Email,
            PasswordHash = _passwordHasher.Hash(request.Password),
            CreatedBy = CurrentUserId
        };

        var userId = await _createUserHandler.Handle(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = userId },
            ApiResponse<object>.Ok(new { id = userId }, "User created successfully"));
    }

    /// <summary>
    /// Update an existing user
    /// </summary>
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdateUserRequest request,
        CancellationToken cancellationToken)
    {
        var command = new UpdateUserCommand
        {
            Id = id,
            FullName = request.FullName,
            PhoneNumber = request.PhoneNumber,
            Gender = request.Gender,
            DateOfBirth = request.DateOfBirth,
            Address = request.Address,
            AvatarUrl = request.AvatarUrl,
            UpdatedBy = CurrentUserId
        };

        await _updateUserHandler.Handle(command, cancellationToken);
        return Ok(ApiResponse.Ok("User updated successfully"));
    }

    /// <summary>
    /// Delete a user
    /// </summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(
        Guid id,
        CancellationToken cancellationToken)
    {
        await _deleteUserHandler.Handle(
            new DeleteUserCommand { Id = id },
            cancellationToken);

        return Ok(ApiResponse.Ok("User deleted successfully"));
    }
}
