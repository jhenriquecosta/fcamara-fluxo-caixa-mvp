using Cashflow.ServiceDefaults.Security;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Cashflow.ServiceDefaults.Web.OpenApi;

internal sealed class OAuth2SchemeDocumentTransformer(string tokenUrl) : IOpenApiDocumentTransformer
{
    public const string Nome = "OAuth2";

    public Task TransformAsync(
        OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[Nome] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.OAuth2,
            Flows = new OpenApiOAuthFlows
            {
                ClientCredentials = new OpenApiOAuthFlow
                {
                    TokenUrl = new Uri(tokenUrl),
                    Scopes = new Dictionary<string, string>
                    {
                        [Scopes.LancamentosWrite] = "registrar e estornar lançamentos",
                        [Scopes.LancamentosRead] = "listar os lançamentos do dia",
                        [Scopes.ConsolidadoRead] = "consultar o consolidado diário"
                    }
                }
            }
        };
        return Task.CompletedTask;
    }
}
