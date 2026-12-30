using System.Text.Json;
using Libravoxen.Api.Infrastructure;
using Libravoxen.Application.Common.Exceptions;

namespace Libravoxen.Api.Middleware;

public class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (NotFoundException ex)
        {
            await WriteProblemAsync(context, ApiProblemDetails.Create(context, StatusCodes.Status404NotFound, ex.Message));
        }
        catch (ConflictException ex)
        {
            await WriteProblemAsync(context, ApiProblemDetails.Create(context, StatusCodes.Status409Conflict, ex.Message));
        }
        catch (TransientPersistenceException ex)
        {
            await WriteProblemAsync(
                context,
                ApiProblemDetails.Create(context, StatusCodes.Status503ServiceUnavailable, ex.Message));
        }
        catch (ValidationException ex)
        {
            await WriteValidationAsync(context, ApiProblemDetails.CreateValidation(context, ex.Message));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled exception. CorrelationId={CorrelationId}", CorrelationId.Get(context));
            await WriteProblemAsync(
                context,
                ApiProblemDetails.Create(
                    context,
                    StatusCodes.Status500InternalServerError,
                    ApiProblemDetails.GenericServerErrorDetail));
        }
    }

    private static async Task WriteProblemAsync(HttpContext context, Microsoft.AspNetCore.Mvc.ProblemDetails problem)
    {
        context.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        await WriteProblemJsonAsync(context, problem);
    }

    private static async Task WriteValidationAsync(HttpContext context, Microsoft.AspNetCore.Mvc.ValidationProblemDetails problem)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await WriteProblemJsonAsync(context, problem);
    }

    private static async Task WriteProblemJsonAsync(HttpContext context, object problem)
    {
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsync(JsonSerializer.Serialize(problem));
    }
}