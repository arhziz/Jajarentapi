using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace JajaRent.Api.Hosting;

public sealed class SwaggerSecurity : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var attributes = context
            .MethodInfo.GetCustomAttributes(true)
            .Concat(context.MethodInfo.DeclaringType?.GetCustomAttributes(true) ?? [])
            .ToList();
        operation.Summary ??= context.MethodInfo.Name;
        // Error metadata on the base controller suppresses MVC's inferred 200 response.
        // Restore the declared DTO contract for methods that do not set a success status.
        if (!operation.Responses.Keys.Any(code => code.StartsWith('2')))
        {
            var responseType = context.MethodInfo.ReturnType;
            if (
                responseType.IsGenericType
                && responseType.GetGenericTypeDefinition() == typeof(Task<>)
            )
                responseType = responseType.GetGenericArguments()[0];
            operation.Responses["200"] = new OpenApiResponse
            {
                Description = "Success",
                Content = new Dictionary<string, OpenApiMediaType>
                {
                    ["application/json"] = new()
                    {
                        Schema = context.SchemaGenerator.GenerateSchema(
                            responseType,
                            context.SchemaRepository
                        ),
                    },
                },
            };
        }
        foreach (
            var response in operation.Responses.Where(r =>
                r.Key.StartsWith('4') || r.Key.StartsWith('5')
            )
        )
        {
            response.Value.Content.Clear();
            response.Value.Content["application/problem+json"] = new()
            {
                Schema = context.SchemaGenerator.GenerateSchema(
                    typeof(Microsoft.AspNetCore.Mvc.ProblemDetails),
                    context.SchemaRepository
                ),
            };
        }
        if (context.MethodInfo.Name is "Paystack" or "Dojah")
        {
            operation.RequestBody = new OpenApiRequestBody
            {
                Required = true,
                Description =
                    "Raw provider webhook JSON. Signature is validated before parsing; do not transform the body.",
                Content = new Dictionary<string, OpenApiMediaType>
                {
                    {
                        "application/json",
                        new()
                        {
                            Schema = new OpenApiSchema
                            {
                                Type = "object",
                                AdditionalPropertiesAllowed = true,
                            },
                        }
                    },
                },
            };
            operation.Parameters ??= [];
            operation.Parameters.Add(
                new()
                {
                    Name =
                        context.MethodInfo.Name == "Paystack"
                            ? "Paystack-Signature"
                            : "x-dojah-signature",
                    In = ParameterLocation.Header,
                    Required = true,
                    Schema = new() { Type = "string" },
                }
            );
        }

        if (attributes.OfType<AllowAnonymousAttribute>().Any())
            return;
        operation.Security =
        [
            new OpenApiSecurityRequirement
            {
                [
                    new OpenApiSecurityScheme
                    {
                        Reference = new OpenApiReference
                        {
                            Type = ReferenceType.SecurityScheme,
                            Id = "Bearer",
                        },
                    }
                ] = [],
            },
        ];
        var roles = attributes
            .OfType<AuthorizeAttribute>()
            .Select(a => a.Roles ?? a.Policy)
            .Where(x => x != null);
        operation.Description = "Requires bearer authentication. " + string.Join("; ", roles);
    }
}
