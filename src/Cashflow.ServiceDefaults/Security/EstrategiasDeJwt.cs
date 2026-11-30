using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Serilog;

namespace Cashflow.ServiceDefaults.Security;

internal abstract class EstrategiaDeJwt : IConfigureNamedOptions<JwtBearerOptions>
{
    public void Configure(string? name, JwtBearerOptions options)
    {
        if (name != JwtBearerDefaults.AuthenticationScheme)
            return;

        options.MapInboundClaims = false;
        options.Events = Eventos();
        Aplicar(options);
    }

    public void Configure(JwtBearerOptions options) => Configure(JwtBearerDefaults.AuthenticationScheme, options);

    protected abstract void Aplicar(JwtBearerOptions options);

    private static JwtBearerEvents Eventos() => new()
    {
        OnAuthenticationFailed = context =>
        {
            Log.Warning("autenticação falhou: {Reason}", context.Exception.Message);
            return Task.CompletedTask;
        },
        OnForbidden = context =>
        {
            Log.Warning("autorização negada para {Path}", context.Request.Path);
            return Task.CompletedTask;
        }
    };
}

internal sealed class OidcAuthorityStrategy(string authority, string? audience) : EstrategiaDeJwt
{
    protected override void Aplicar(JwtBearerOptions options)
    {
        options.Authority = authority;
        options.RequireHttpsMetadata = authority.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
        options.Audience = audience;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidAudience = audience,
            ValidateAudience = true,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero
        };
    }
}

internal sealed class ChaveDeDesenvolvimentoStrategy(SymmetricSecurityKey chave, string? issuer, string? audience)
    : EstrategiaDeJwt
{
    protected override void Aplicar(JwtBearerOptions options) =>
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = issuer,
            ValidAudience = audience,
            IssuerSigningKey = chave,
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ClockSkew = TimeSpan.Zero
        };
}
