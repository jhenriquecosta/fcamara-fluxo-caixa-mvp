using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Cashflow.ServiceDefaults.Web.OpenApi;

internal sealed class ProblemDetailsOperationTransformer : IOpenApiOperationTransformer
{
    public const string Componente = "ProblemDetails";

    public async Task TransformAsync(
        OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        var anonima = context.Description.ActionDescriptor.EndpointMetadata
            .OfType<AllowAnonymousAttribute>()
            .Any();
        if (anonima)
            return;

        var problema = await context.GetOrCreateSchemaAsync(typeof(ProblemDetails), null, cancellationToken);
        context.Document?.AddComponent(Componente, problema);

        operation.Responses ??= new OpenApiResponses();
        operation.Responses.TryAdd("401", Erro("token ausente, inválido ou expirado", context.Document));
        operation.Responses.TryAdd("403", Erro("token sem o escopo exigido", context.Document));
    }

    public static OpenApiResponse Erro(string descricao, OpenApiDocument? documento) => new()
    {
        Description = descricao,
        Content = new Dictionary<string, OpenApiMediaType>
        {
            ["application/problem+json"] = new OpenApiMediaType
            {
                Schema = new OpenApiSchemaReference(Componente, documento)
            }
        }
    };
}
