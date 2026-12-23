using Libravoxen.Api.Infrastructure;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Libravoxen.Api.Filters;

public sealed class ValidateAntiforgeryForMutatingRequestsFilter(IAntiforgery antiforgery) : IAsyncAuthorizationFilter
{
    private static readonly HashSet<string> MutatingMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        HttpMethods.Post,
        HttpMethods.Put,
        HttpMethods.Patch,
        HttpMethods.Delete
    };

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        if (!MutatingMethods.Contains(context.HttpContext.Request.Method))
        {
            return;
        }

        try
        {
            await antiforgery.ValidateRequestAsync(context.HttpContext);
        }
        catch (AntiforgeryValidationException)
        {
            var problem = ApiProblemDetails.Create(
                context.HttpContext,
                StatusCodes.Status400BadRequest,
                "A valid CSRF token is required for this request. Obtain one from GET /api/auth/csrf-token and send it in the X-CSRF-TOKEN header.");
            context.Result = new JsonResult(problem)
            {
                StatusCode = StatusCodes.Status400BadRequest,
                ContentType = "application/problem+json"
            };
        }
    }
}