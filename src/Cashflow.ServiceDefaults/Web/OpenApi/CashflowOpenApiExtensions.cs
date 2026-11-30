using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.Configuration;

namespace Cashflow.ServiceDefaults.Web.OpenApi;

/// <summary>Transformers que enriquecem o documento OpenAPI 3 com OAuth2, escopos, ProblemDetails e <c>Idempotency-Key</c>.</summary>
public static class CashflowOpenApiExtensions
{
    /// <summary>Seção opcional de configuração do OpenAPI.</summary>
    public const string Secao = "OpenApi";

    /// <summary>URL padrão do emissor local de desenvolvimento.</summary>
    public const string TokenUrlPadrao = "http://localhost:8080/dev/token";

    /// <summary>Registra os quatro transformers canônicos do contrato HTTP.</summary>
    public static OpenApiOptions AddCashflowOpenApiTransforms(this OpenApiOptions options, IConfiguration configuration)
    {
        var tokenUrl = configuration[$"{Secao}:TokenUrl"] ?? TokenUrlPadrao;
        options.AddDocumentTransformer(new OAuth2SchemeDocumentTransformer(tokenUrl));
        options.AddOperationTransformer(new EscopoOperationTransformer());
        options.AddOperationTransformer(new ProblemDetailsOperationTransformer());
        options.AddOperationTransformer(new IdempotencyKeyOperationTransformer());
        return options;
    }
}
