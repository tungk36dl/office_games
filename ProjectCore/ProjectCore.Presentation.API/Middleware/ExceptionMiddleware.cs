using System.Net;
using System.Text.Json;
using ProjectCore.Domain.Exceptions;
using ProjectCore.Presentation.API.Models.Responses;

namespace ProjectCore.Presentation.API.Middleware;

public sealed class ExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionMiddleware> _logger;

    public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception: {Message}", ex.Message);
            await HandleExceptionAsync(context, ex);
        }
    }

    private static async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        context.Response.ContentType = "application/json";

        var (statusCode, message) = exception switch
        {
            // Domain: Not Found (404)
            UserNotFoundException => (HttpStatusCode.NotFound, exception.Message),
            RoleNotFoundException => (HttpStatusCode.NotFound, exception.Message),

            // Domain: Conflict / Business rule violation (409)
            UserEmailAlreadyExistsException => (HttpStatusCode.Conflict, exception.Message),
            UserNameAlreadyExistsException => (HttpStatusCode.Conflict, exception.Message),
            RoleNameAlreadyExistsException => (HttpStatusCode.Conflict, exception.Message),

            // Domain: Bad Request / Business rule (400)
            RoleInUseException => (HttpStatusCode.BadRequest, exception.Message),
            CannotDeleteAdminRoleException => (HttpStatusCode.BadRequest, exception.Message),
            InvalidRoleOperationException => (HttpStatusCode.BadRequest, exception.Message),
            UserAlreadyHasRoleException => (HttpStatusCode.BadRequest, exception.Message),
            UserDoesNotHaveRoleException => (HttpStatusCode.BadRequest, exception.Message),
            UserMustHaveAtLeastOneRoleException => (HttpStatusCode.BadRequest, exception.Message),

            // Domain: Unauthorized (401)
            InvalidLoginException => (HttpStatusCode.Unauthorized, exception.Message),

            // Catch-all for any other DomainException
            DomainException => (HttpStatusCode.BadRequest, exception.Message),

            // Framework exceptions
            UnauthorizedAccessException => (HttpStatusCode.Unauthorized, "Unauthorized"),
            KeyNotFoundException => (HttpStatusCode.NotFound, "Resource not found"),
            ArgumentException ex => (HttpStatusCode.BadRequest, ex.Message),
            InvalidOperationException ex => (HttpStatusCode.BadRequest, ex.Message),

            // Unknown
            _ => (HttpStatusCode.InternalServerError, "An unexpected error occurred")
        };

        context.Response.StatusCode = (int)statusCode;

        var response = ApiResponse.Fail(message);
        var json = JsonSerializer.Serialize(response, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        await context.Response.WriteAsync(json);
    }
}
