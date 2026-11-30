using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Cashflow.ServiceDefaults.Security;

/// <summary>
/// Autenticação JWT Bearer e políticas de escopo OAuth 2.0 (<c>lancamentos.write</c>,
/// <c>lancamentos.read</c>, <c>consolidado.read</c>). O <c>comercianteId</c> vem exclusivamente do token.
/// </summary>
public static class CashflowAuth
{
    /// <summary>
    /// Registra a validação JWT com escolha de estratégia por configuração (ADR-0012): OIDC/JWKS quando
    /// <c>Auth:Authority</c> está preenchida (Cognito), ou chave simétrica local caso contrário.
    /// </summary>
    public static IServiceCollection AddCashflowAuth(this IServiceCollection services)
    {
        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();

        services.AddSingleton<IConfigureOptions<JwtBearerOptions>>(sp =>
        {
            var configuration = sp.GetRequiredService<IConfiguration>();
            var authority = configuration["Auth:Authority"];
            if (!string.IsNullOrWhiteSpace(authority))
                return new OidcAuthorityStrategy(authority, configuration["Auth:Audience"]);

            var signingKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(configuration["Auth:SigningKey"]
                    ?? throw new InvalidOperationException("Auth:SigningKey não configurada")));
            return new ChaveDeDesenvolvimentoStrategy(
                signingKey, configuration["Auth:Issuer"], configuration["Auth:Audience"]);
        });

        services.AddAuthorization(options =>
        {
            options.AddPolicy(Scopes.LancamentosWrite, policy =>
                policy.RequireAssertion(context => HasScope(context.User, Scopes.LancamentosWrite)));
            options.AddPolicy(Scopes.LancamentosRead, policy =>
                policy.RequireAssertion(context => HasScope(context.User, Scopes.LancamentosRead)));
            options.AddPolicy(Scopes.ConsolidadoRead, policy =>
                policy.RequireAssertion(context => HasScope(context.User, Scopes.ConsolidadoRead)));
        });

        return services;
    }

    /// <summary>Verifica se a claim <c>scope</c> contém <paramref name="scope"/>.</summary>
    public static bool HasScope(ClaimsPrincipal user, string scope) =>
        user.FindFirst("scope")?.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(scope) == true;

    /// <summary>Extrai o <c>comercianteId</c> da claim homônima do token, ou <c>null</c> se ausente/inválido.</summary>
    public static Guid? ComercianteId(ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirst("comercianteId")?.Value, out var id) ? id : null;
}

/// <summary>Escopos OAuth 2.0 reconhecidos pelos contratos HTTP da solução.</summary>
public static class Scopes
{
    /// <summary>Registrar e estornar lançamentos.</summary>
    public const string LancamentosWrite = "lancamentos.write";

    /// <summary>Listar lançamentos do dia.</summary>
    public const string LancamentosRead = "lancamentos.read";

    /// <summary>Consultar o consolidado diário.</summary>
    public const string ConsolidadoRead = "consolidado.read";

    /// <summary>Conjunto completo emitido por padrão em <c>/dev/token</c> quando não informado.</summary>
    public static readonly string[] Todos = [LancamentosWrite, LancamentosRead, ConsolidadoRead];
}
