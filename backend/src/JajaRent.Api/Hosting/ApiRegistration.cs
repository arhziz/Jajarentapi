using System.Text.Json;
using System.Text.Json.Serialization;
using Asp.Versioning;
using Microsoft.OpenApi.Models;

namespace JajaRent.Api.Hosting;

public static class ApiRegistration
{
    public static void Configure(this WebApplicationBuilder builder)
    {
        builder
            .Services.AddControllers(o =>
                o.ModelBinderProviders.Insert(0, new EnumBindingProvider())
            )
            .AddJsonOptions(o =>
                o.JsonSerializerOptions.Converters.Add(
                    new JsonStringEnumConverter(
                        JsonNamingPolicy.SnakeCaseLower,
                        allowIntegerValues: false
                    )
                )
            );
        builder
            .Services.AddApiVersioning(o =>
            {
                o.DefaultApiVersion = new ApiVersion(1, 0);
                o.ReportApiVersions = true;
                o.ApiVersionReader = new UrlSegmentApiVersionReader();
            })
            .AddMvc()
            .AddApiExplorer(o =>
            {
                o.GroupNameFormat = "'v'V";
                o.SubstituteApiVersionInUrl = true;
            });
        builder.Services.AddProblemDetails(o =>
            o.CustomizeProblemDetails = c =>
                c.ProblemDetails.Extensions["traceId"] = c.HttpContext.TraceIdentifier
        );
        builder.Services.AddExceptionHandler<Errors>();
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen(o =>
        {
            o.SwaggerDoc(
                "v1",
                new()
                {
                    Title = "JajaRent API",
                    Version = "v1",
                    Description =
                        "Shared website and mobile backend. PATCH property/profile requests supply the complete editable representation. Errors use ProblemDetails.",
                }
            );
            o.AddSecurityDefinition(
                "Bearer",
                new()
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                }
            );
            o.OperationFilter<SwaggerSecurity>();
            o.CustomSchemaIds(t => t.FullName?.Replace('+', '.'));
        });
        builder.Services.AddHealthChecks().AddCheck<DatabaseHealth>("database", tags: ["ready"]);
    }
}
