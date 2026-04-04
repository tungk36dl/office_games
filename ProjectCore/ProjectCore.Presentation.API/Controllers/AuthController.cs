using System.Collections.Concurrent;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProjectCore.Application.UseCases.Users.Commands.Login;
using ProjectCore.Presentation.API.Authentication;
using ProjectCore.Presentation.API.Models.Requests;
using ProjectCore.Presentation.API.Models.Responses;

namespace ProjectCore.Presentation.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly LoginUserHandler _loginUserHandler;
    private readonly IJwtTokenService _jwtTokenService;

    // In-memory refresh token store (production: use DB or Redis)
    private static readonly ConcurrentDictionary<string, RefreshTokenEntry> _refreshTokens = new();

    public AuthController(
        LoginUserHandler loginUserHandler,
        IJwtTokenService jwtTokenService)
    {
        _loginUserHandler = loginUserHandler;
        _jwtTokenService = jwtTokenService;
    }

    /// <summary>
    /// Login and receive JWT tokens
    /// </summary>
    [HttpPost("login")]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _loginUserHandler.Handle(
            new LoginUserCommand
            {
                UserNameOrEmail = request.UserNameOrEmail,
                Password = request.Password
            },
            cancellationToken);

        var accessToken = _jwtTokenService.GenerateAccessToken(
            result.UserId,
            result.UserName,
            result.Email,
            result.Permissions);

        var refreshToken = _jwtTokenService.GenerateRefreshToken();

        // Store refresh token
        _refreshTokens[refreshToken] = new RefreshTokenEntry
        {
            UserId = result.UserId,
            UserName = result.UserName,
            Email = result.Email,
            Permissions = result.Permissions,
            ExpiresAt = DateTime.UtcNow.AddDays(7)
        };

        var response = new LoginResponse
        {
            AccessToken = accessToken,
            RefreshToken = refreshToken,
            User = new AuthUserInfo
            {
                Id = result.UserId,
                UserName = result.UserName,
                Email = result.Email,
                Permissions = result.Permissions
            }
        };

        return Ok(ApiResponse<LoginResponse>.Ok(response, "Login successful"));
    }

    /// <summary>
    /// Refresh access token using refresh token
    /// </summary>
    [HttpPost("refresh")]
    public IActionResult Refresh([FromBody] RefreshTokenRequest request)
    {
        // Validate the expired access token structure
        var principal = _jwtTokenService.ValidateExpiredToken(request.AccessToken);
        if (principal is null)
            return Unauthorized(ApiResponse.Fail("Invalid access token"));

        // Validate refresh token
        if (!_refreshTokens.TryGetValue(request.RefreshToken, out var entry) ||
            entry.ExpiresAt < DateTime.UtcNow)
        {
            _refreshTokens.TryRemove(request.RefreshToken, out _);
            return Unauthorized(ApiResponse.Fail("Invalid or expired refresh token"));
        }

        // Generate new tokens
        var newAccessToken = _jwtTokenService.GenerateAccessToken(
            entry.UserId,
            entry.UserName,
            entry.Email,
            entry.Permissions);

        var newRefreshToken = _jwtTokenService.GenerateRefreshToken();

        // Rotate refresh token
        _refreshTokens.TryRemove(request.RefreshToken, out _);
        _refreshTokens[newRefreshToken] = entry with
        {
            ExpiresAt = DateTime.UtcNow.AddDays(7)
        };

        var response = new RefreshTokenResponse
        {
            AccessToken = newAccessToken,
            RefreshToken = newRefreshToken
        };

        return Ok(ApiResponse<RefreshTokenResponse>.Ok(response, "Token refreshed"));
    }

    /// <summary>
    /// Get current user info from token
    /// </summary>
    [HttpGet("me")]
    [Authorize]
    public IActionResult Me()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var userName = User.FindFirstValue(ClaimTypes.Name);
        var email = User.FindFirstValue(ClaimTypes.Email);
        var permissions = User.FindAll("permission").Select(c => c.Value).ToList();

        var response = new AuthUserInfo
        {
            Id = Guid.Parse(userId!),
            UserName = userName!,
            Email = email!,
            Permissions = permissions
        };

        return Ok(ApiResponse<AuthUserInfo>.Ok(response));
    }

    /// <summary>
    /// Logout - invalidate refresh token
    /// </summary>
    [HttpPost("logout")]
    [Authorize]
    public IActionResult Logout([FromBody] RefreshTokenRequest? request)
    {
        if (request?.RefreshToken is not null)
        {
            _refreshTokens.TryRemove(request.RefreshToken, out _);
        }

        return Ok(ApiResponse.Ok("Logged out successfully"));
    }

    private sealed record RefreshTokenEntry
    {
        public Guid UserId { get; init; }
        public string UserName { get; init; } = default!;
        public string Email { get; init; } = default!;
        public IReadOnlyList<string> Permissions { get; init; } = [];
        public DateTime ExpiresAt { get; init; }
    }
}
