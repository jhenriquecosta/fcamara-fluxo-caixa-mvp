using Cashflow.ServiceDefaults.Configuration;
using Cashflow.ServiceDefaults.Logging;
using Cashflow.ServiceDefaults.Persistence;
using Cashflow.ServiceDefaults.Security;
using Cashflow.ServiceDefaults.Web;
using Cashflow.ServiceDefaults.Web.OpenApi;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using OpenTelemetry.Metrics;
using Scalar.AspNetCore;
using Serilog;
using Serilog.Context;

namespace Cashflow.ServiceDefaults;

/// <summary>
/// Configuração transversal comum às duas APIs do Cashflow: defaults, Serilog, relógio e fuso de negócio,
/// pool PostgreSQL, JWT/OIDC, OpenTelemetry/Prometheus, OpenAPI/Scalar e sondas de saúde.
/// </summary>
public static class CashflowServiceDefaultsExtensions
{
    /// <summary>Registra todas as convenções operacionais e transversais da API <paramref name="serviceName"/>.</summary>
    public static WebApplicationBuilder AddCashflowServiceDefaults(
        this WebApplicationBuilder builder, string serviceName, params string[] meterNames)
    {
        CashflowDefaults.RegisterAsLowestPrioritySource(builder.Configuration);
        builder.Host.UseCashflowLogging(serviceName);

        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton(sp =>
        {
            var id = sp.GetRequiredService<IConfiguration>()["TimeZone:Business"] ?? "America/Sao_Paulo";
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        });

        builder.Services.AddSingleton(sp =>
        {
            var connectionString = sp.GetRequiredService<IConfiguration>().GetConnectionString("Default")
                ?? throw new InvalidOperationException("ConnectionStrings:Default não configurada");
            return new NpgsqlDataSourceBuilder(connectionString).Build();
        });
        builder.Services.AddScoped<DbSession>();

        builder.Services.AddCashflowAuth();
        builder.Services.AddOpenApi(options => options.AddCashflowOpenApiTransforms(builder.Configuration));

        builder.Services.AddOpenTelemetry()
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()
                .AddMeter(meterNames)
                .AddPrometheusExporter());

        return builder;
    }

    /// <summary>
    /// Ativa correlação (<c>X-Request-Id</c>, <c>request_id</c>, <c>correlation_id</c>, <c>trace_id</c>)
    /// antes do log HTTP, seguida de autenticação e autorização.
    /// </summary>
    public static WebApplication UseCashflowServiceDefaults(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            var requestId = context.Request.Headers["X-Request-Id"].FirstOrDefault()
                            ?? Guid.NewGuid().ToString("N");
            var traceId = System.Diagnostics.Activity.Current?.TraceId.ToString();

            using (LogContext.PushProperty("request_id", requestId))
            using (LogContext.PushProperty("correlation_id", traceId ?? requestId))
            using (LogContext.PushProperty("trace_id", traceId ?? string.Empty))
            {
                context.Response.Headers["X-Request-Id"] = requestId;
                await next();
            }
        });

        app.UseSerilogRequestLogging();
        app.UseAuthentication();
        app.UseAuthorization();
        return app;
    }

    /// <summary>
    /// Mapeia <c>/health</c>, <c>/health/live</c>, <c>/health/ready</c>, <c>/metrics</c>, <c>/openapi/v1.json</c>
    /// e, em <c>Development</c>, a UI Scalar (<c>/scalar</c>) e o emissor local <c>/dev/token</c> (exceto com OIDC ativo).
    /// </summary>
    public static WebApplication MapCashflowOperationalEndpoints(this WebApplication app)
    {
        app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
        app.MapGet("/health/live", () => Results.Ok(new { status = "live" })).AllowAnonymous();
        app.MapGet("/health/ready", async (IConfiguration configuration, CancellationToken cancellationToken) =>
        {
            var problema = await SaudeDoBanco.VerificarAsync(configuration, cancellationToken);
            return problema is null
                ? Results.Ok(new { status = "ready" })
                : Results.Json(new { status = "degraded", problemas = new[] { problema } },
                    statusCode: StatusCodes.Status503ServiceUnavailable);
        }).AllowAnonymous();

        if (app.Environment.IsDevelopment() && string.IsNullOrWhiteSpace(app.Configuration["Auth:Authority"]))
        {
            app.MapPost("/dev/token", (DevTokenRequest request, IConfiguration configuration) =>
                    Results.Ok(new
                    {
                        token = DevToken.Create(configuration, request.ComercianteId,
                            request.Scopes ?? Scopes.Todos)
                    }))
                .AllowAnonymous();
        }

        app.MapPrometheusScrapingEndpoint();
        app.MapOpenApi();

        if (app.Environment.IsDevelopment())
            app.MapScalarApiReference(options => options.AddDocument("v1"));

        return app;
    }
}
