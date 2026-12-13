using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Sds.Api.OpenApi;

/// <summary>Swagger arayüzüne "Authorize" düğmesi ekler (JWT Bearer).</summary>
internal sealed class TasiyiciGuvenlikDonusturucusu : IOpenApiDocumentTransformer
{
    public Task TransformAsync(OpenApiDocument belge, OpenApiDocumentTransformerContext baglam,
        CancellationToken iptalBelirteci)
    {
        belge.Components ??= new OpenApiComponents();
        belge.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        belge.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Login'den dönen accessToken değerini yapıştırın."
        };

        belge.Security =
        [
            new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", belge)] = []
            }
        ];

        return Task.CompletedTask;
    }
}
