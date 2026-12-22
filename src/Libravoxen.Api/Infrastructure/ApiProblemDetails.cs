using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Libravoxen.Api.Infrastructure;

public static class ApiProblemDetails
{
    public const string TraceIdExtensionKey = "traceId";
    public const string GenericServerErrorDetail = "An unexpected error occurred.";

    public static ProblemDetails Create(HttpContext context, int statusCode, string detail, string? title = null)
    {
        var problem = new ProblemDetails
        {
            Type = $"https://httpstatuses.com/{statusCode}",
            Title = title ?? GetDefaultTitle(statusCode),
            Status = statusCode,
            Detail = detail,
            Instance = context.Request.Path
        };
        AddTraceId(problem, context);
        return problem;
    }

    public static ValidationProblemDetails CreateValidation(HttpContext context, ModelStateDictionary modelState)
    {
        var problem = new ValidationProblemDetails(modelState)
        {
            Type = "https://httpstatuses.com/400",
            Title = "Bad Request",
            Status = StatusCodes.Status400BadRequest,
            Instance = context.Request.Path
        };
        AddTraceId(problem, context);
        return problem;
    }

    public static ValidationProblemDetails CreateValidation(HttpContext context, string message)
    {
        var problem = new ValidationProblemDetails
        {
            Type = "https://httpstatuses.com/400",
            Title = "Bad Request",
            Status = StatusCodes.Status400BadRequest,
            Instance = context.Request.Path
        };
        problem.Errors[string.Empty] = [message];
        AddTraceId(problem, context);
        return problem;
    }

    public static void AddTraceId(ProblemDetails problem, HttpContext context)
    {
        var traceId = CorrelationId.Get(context);
        if (!string.IsNullOrEmpty(traceId))
            problem.Extensions[TraceIdExtensionKey] = traceId;
    }

    public static string GetDefaultTitle(int statusCode) => statusCode switch
    {
        StatusCodes.Status400BadRequest => "Bad Request",
        StatusCodes.Status404NotFound => "Not Found",
        StatusCodes.Status409Conflict => "Conflict",
        StatusCodes.Status500InternalServerError => "Error",
        _ => "Error"
    };
}