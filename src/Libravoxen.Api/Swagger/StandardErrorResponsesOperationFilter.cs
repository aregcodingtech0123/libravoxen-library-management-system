using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Libravoxen.Api.Swagger;

/// <summary>
/// Documents standardized RFC 7807 error responses (including <c>traceId</c>) on API operations.
/// </summary>
public sealed class StandardErrorResponsesOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        if (context.ApiDescription.ActionDescriptor.RouteValues.TryGetValue("controller", out var controller) &&
            string.Equals(controller, "Health", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        AddProblem(operation, "400", "Bad Request — validation failure (`ValidationProblemDetails` with `errors`) or business rule violation.");
        AddProblem(operation, "404", "Not Found — the requested resource does not exist.");
        AddProblem(operation, "401", "Unauthorized — authentication is required or the session is invalid.");
        AddProblem(operation, "403", "Forbidden — the authenticated account does not have permission for this operation.");
        AddProblem(operation, "409", "Conflict — the request conflicts with current state (for example duplicate checkout or active loan limit).");
        AddProblem(operation, "500", "Internal Server Error — unexpected failure; response detail is generic and does not expose internals.");
    }

    private static void AddProblem(OpenApiOperation operation, string statusCode, string description)
    {
        if (!operation.Responses.ContainsKey(statusCode))
        {
            operation.Responses.Add(statusCode, new OpenApiResponse { Description = description });
        }

        var schema = contextProblemSchema();
        operation.Responses[statusCode].Content ??= new Dictionary<string, OpenApiMediaType>();
        if (!operation.Responses[statusCode].Content.ContainsKey("application/problem+json"))
        {
            operation.Responses[statusCode].Content["application/problem+json"] = new OpenApiMediaType
            {
                Schema = schema
            };
        }
    }

    private static OpenApiSchema contextProblemSchema() =>
        new()
        {
            Type = "object",
            Properties = new Dictionary<string, OpenApiSchema>
            {
                ["type"] = new() { Type = "string" },
                ["title"] = new() { Type = "string" },
                ["status"] = new() { Type = "integer", Format = "int32" },
                ["detail"] = new() { Type = "string" },
                ["instance"] = new() { Type = "string" },
                ["traceId"] = new() { Type = "string", Description = "Correlation id (matches X-Correlation-ID response header)." },
                ["errors"] = new()
                {
                    Type = "object",
                    Description = "Present on validation failures (ValidationProblemDetails).",
                    AdditionalProperties = new OpenApiSchema { Type = "array", Items = new OpenApiSchema { Type = "string" } }
                }
            },
            AdditionalPropertiesAllowed = true
        };
}