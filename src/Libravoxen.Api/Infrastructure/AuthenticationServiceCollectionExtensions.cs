using Libravoxen.Application.Identity;
using Libravoxen.Api.Filters;
using Libravoxen.Infrastructure.Database;
using Libravoxen.Infrastructure.Qa;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Threading.RateLimiting;

namespace Libravoxen.Api.Infrastructure;

public static class LibravoxenAuthenticationExtensions
{
    public const string LoginRateLimitPolicy = "Login";

    public static IServiceCollection AddLibravoxenAuthentication(
        this IServiceCollection services,
        IHostEnvironment environment)
    {
        services.Configure<SecurityStampValidatorOptions>(options =>
        {
            options.ValidationInterval = TimeSpan.Zero;
        });

        var localHttpCookies = environment.IsDevelopment()
            || environment.IsEnvironment(QaDatabasePaths.QaEnvironmentName)
            || environment.IsEnvironment(LibravoxenIntegrationTestEnvironment.Name);

        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = localHttpCookies
                ? CookieSecurePolicy.SameAsRequest
                : CookieSecurePolicy.Always;
            options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
            options.SlidingExpiration = true;

            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };

            options.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        });

        services.AddAntiforgery(options =>
        {
            options.HeaderName = "X-CSRF-TOKEN";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = localHttpCookies
                ? CookieSecurePolicy.SameAsRequest
                : CookieSecurePolicy.Always;
        });

        services.AddAuthorization(options =>
        {
            options.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build();

            options.AddPolicy(
                AuthorizationPolicies.LibraryStaff,
                policy => policy.RequireRole(RoleNames.Admin, RoleNames.Librarian));

            options.AddPolicy(
                AuthorizationPolicies.AdminOnly,
                policy => policy.RequireRole(RoleNames.Admin));
        });

        services.Configure<MvcOptions>(options =>
        {
            options.Filters.Add<ValidateAntiforgeryForMutatingRequestsFilter>();
        });

        services.AddRateLimiter(options =>
        {
            options.AddPolicy(LoginRateLimitPolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 20,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0
                    }));

            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        });

        return services;
    }
}