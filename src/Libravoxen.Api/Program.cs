using Libravoxen.Api.Infrastructure;
using Libravoxen.Api.Middleware;
using Libravoxen.Api.Swagger;
using Libravoxen.Application;
using Libravoxen.Application.Identity;
using Libravoxen.Infrastructure;
using Libravoxen.Infrastructure.Database;
using Libravoxen.Infrastructure.Options;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.Infrastructure.Qa;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

if (builder.Environment.IsEnvironment(QaDatabasePaths.QaEnvironmentName))
{
    var qaDatabasePath = QaDatabasePaths.GetDefaultQaDatabasePath();
    Directory.CreateDirectory(QaDatabasePaths.GetDefaultQaDatabaseDirectory());
    builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["ConnectionStrings:DefaultConnection"] = $"Data Source={qaDatabasePath}"
    });
}

builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = context =>
        {
            var problem = ApiProblemDetails.CreateValidation(context.HttpContext, context.ModelState);
            return new JsonResult(problem)
            {
                StatusCode = StatusCodes.Status400BadRequest,
                ContentType = "application/problem+json"
            };
        };
    });
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddLibravoxenSwagger();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddLibravoxenAuthentication(builder.Environment);

builder.Services.AddHealthChecks()
    .AddDbContextCheck<LibravoxenDbContext>(
        name: "database",
        failureStatus: HealthStatus.Unhealthy,
        tags: ["ready"]);

var app = builder.Build();

var databaseOptions = app.Configuration.GetSection(DatabaseOptions.SectionName).Get<DatabaseOptions>()
    ?? new DatabaseOptions();
var defaultConnectionString = app.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Connection string 'DefaultConnection' is not configured.");

if (app.Environment.IsDevelopment())
{
    DatabaseConnectionGuard.EnsureDevelopmentConnectionIsolated(
        defaultConnectionString,
        databaseOptions,
        app.Environment.ContentRootPath);
}

if (app.Environment.IsEnvironment(LibravoxenIntegrationTestEnvironment.Name))
{
    if (databaseOptions.UsesSqlServer())
    {
        DatabaseConnectionGuard.EnsureIntegrationTestSqlServerCatalog(defaultConnectionString);
    }
    else
    {
        DatabaseConnectionGuard.EnsureIntegrationTestSqliteDataSource(
            defaultConnectionString,
            app.Environment.ContentRootPath);
    }
}

if (app.Environment.IsEnvironment(QaDatabasePaths.QaEnvironmentName))
{
    DatabaseConnectionGuard.EnsureQaConnectionIsolated(
        defaultConnectionString,
        databaseOptions,
        app.Environment.ContentRootPath);
}

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
    db.Database.Migrate();

    var bootstrap = scope.ServiceProvider.GetRequiredService<IIdentityBootstrap>();
    await bootstrap.InitializeAsync();
}

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<RequestLoggingMiddleware>();
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment()
    || app.Environment.IsEnvironment(QaDatabasePaths.QaEnvironmentName)
    || app.Environment.IsEnvironment(LibravoxenIntegrationTestEnvironment.Name))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.MapHealthChecks("/health").AllowAnonymous();
app.MapHealthChecks("/health/live", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = _ => false
}).AllowAnonymous();
app.MapHealthChecks("/health/ready", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = registration => registration.Tags.Contains("ready"),
    ResultStatusCodes =
    {
        [HealthStatus.Healthy] = StatusCodes.Status200OK,
        [HealthStatus.Degraded] = StatusCodes.Status503ServiceUnavailable,
        [HealthStatus.Unhealthy] = StatusCodes.Status503ServiceUnavailable
    }
}).AllowAnonymous();

app.Run();

public partial class Program;