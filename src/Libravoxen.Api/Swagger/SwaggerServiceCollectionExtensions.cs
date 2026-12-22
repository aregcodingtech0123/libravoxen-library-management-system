using System.Reflection;
using Microsoft.OpenApi.Models;

namespace Libravoxen.Api.Swagger;

public static class SwaggerServiceCollectionExtensions
{
    public static IServiceCollection AddLibravoxenSwagger(this IServiceCollection services)
    {
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Libravoxen API",
                Version = "v1",
                Description =
                    "Library management and lending HTTP API. " +
                    "List endpoints return paginated results (`PagedResult<T>`). " +
                    "Errors use RFC 7807 Problem Details with a `traceId` extension matching `X-Correlation-ID`."
            });

            options.OperationFilter<StandardErrorResponsesOperationFilter>();

            IncludeXmlCommentsIfPresent(options, Assembly.GetExecutingAssembly());
            var applicationXml = Path.Combine(AppContext.BaseDirectory, "Libravoxen.Application.xml");
            if (File.Exists(applicationXml))
                options.IncludeXmlComments(applicationXml);
        });

        return services;
    }

    private static void IncludeXmlCommentsIfPresent(Swashbuckle.AspNetCore.SwaggerGen.SwaggerGenOptions options, Assembly assembly)
    {
        var xml = Path.Combine(AppContext.BaseDirectory, $"{assembly.GetName().Name}.xml");
        if (File.Exists(xml))
            options.IncludeXmlComments(xml, includeControllerXmlComments: true);
    }
}