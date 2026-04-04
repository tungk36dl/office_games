using System.Text;
using DotNetEnv;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using ProjectCore.Application;
using ProjectCore.Application.Common.Security;
using ProjectCore.Application.UseCases.Permissions.Scan;
using ProjectCore.Application.UseCases.SeedData;
using ProjectCore.Infrastructure;
using ProjectCore.Infrastructure.Security;
using ProjectCore.Presentation.API.Authentication;
using ProjectCore.Presentation.API.Middleware;
using ProjectCore.Presentation.API.Permissions;
using Serilog;

// Load .env file if exists
Env.Load();

// ========== Serilog Bootstrap ==========
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

Log.Information("Starting up application...");

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, services, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services));

// ========== Controllers ==========
builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        // Override default validation error response (ProblemDetails → ApiResponse)
        options.InvalidModelStateResponseFactory = context =>
        {
            var errors = context.ModelState
                .Where(e => e.Value?.Errors.Count > 0)
                .SelectMany(e => e.Value!.Errors.Select(err => err.ErrorMessage))
                .ToList();

            var response = ProjectCore.Presentation.API.Models.Responses
                .ApiResponse.Fail("Validation failed", errors);

            return new Microsoft.AspNetCore.Mvc.BadRequestObjectResult(response);
        };
    });

// ========== Swagger/OpenAPI ==========
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "ProjectCore API",
        Version = "v1",
        Description = "API for ProjectCore - User & Role Management"
    });

    // JWT Bearer auth in Swagger
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter your JWT token"
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// ========== JWT Authentication ==========
var jwtSettings = builder.Configuration.GetSection("JwtSettings");
builder.Services.Configure<JwtSettings>(jwtSettings);

var secretKey = jwtSettings["SecretKey"]!;
var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey));

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = jwtSettings["Issuer"],
        ValidAudience = jwtSettings["Audience"],
        IssuerSigningKey = key,
        ClockSkew = TimeSpan.Zero // No tolerance for token expiry
    };
});

builder.Services.AddAuthorization();

// ========== CORS ==========
builder.Services.AddCors(options =>
{
    options.AddPolicy("NextJs", policy =>
    {
        policy.WithOrigins("http://localhost:3000")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

// ========== Application & Infrastructure DI ==========
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApplication();

// ========== API-specific services ==========
builder.Services.AddScoped<IPasswordHasher, BCryptPasswordHasher>();
builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();
builder.Services.AddScoped<IPermissionScanner, ApiPermissionScanner>();
var app = builder.Build();

// ========== Seed Data ==========
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        Log.Information("Resolving SeedDataHandler from DI...");
        var seedDataHandler = services.GetRequiredService<SeedDataHandler>();
        Log.Information("SeedDataHandler resolved. Starting SeedAsync...");
        await seedDataHandler.SeedAsync();
        Log.Information("SeedAsync completed successfully.");
    }
    catch (Exception ex)
    {
        Log.Fatal(ex, "Seed data FAILED on startup");
    }
}

// ========== Middleware Pipeline ==========
app.UseSerilogRequestLogging();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "ProjectCore API v1");
    });
}

app.UseMiddleware<ExceptionMiddleware>();

app.UseHttpsRedirection();
app.UseCors("NextJs");
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
