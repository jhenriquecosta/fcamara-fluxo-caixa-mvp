using Microsoft.Extensions.Hosting;
using Serilog;
using Serilog.Formatting.Compact;

namespace Cashflow.ServiceDefaults.Logging;

/// <summary>Configuração padronizada de logs estruturados em Compact JSON (docs/ultron/agents/logging.md).</summary>
public static class CashflowLogging
{
    /// <summary>
    /// Configura Serilog em JSON compacto no console e em arquivo rotativo diário (14 dias, 100 MB).
    /// Quando <c>Serilog:ElasticsearchUrl</c> está preenchida, replica também para o Elasticsearch.
    /// </summary>
    public static IHostBuilder UseCashflowLogging(this IHostBuilder host, string serviceName) =>
        host.UseSerilog((context, _, configuration) =>
        {
            configuration
                .ReadFrom.Configuration(context.Configuration)
                .Enrich.FromLogContext()
                .Enrich.WithProperty("service", serviceName)
                .Enrich.WithProperty("env", context.HostingEnvironment.EnvironmentName)
                .WriteTo.Console(new CompactJsonFormatter())
                .WriteTo.File(new CompactJsonFormatter(), $"logs/{serviceName}-.log",
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: 14,
                    fileSizeLimitBytes: 104857600,
                    rollOnFileSizeLimit: true);

            var elasticsearchUrl = context.Configuration["Serilog:ElasticsearchUrl"];
            if (!string.IsNullOrWhiteSpace(elasticsearchUrl))
            {
                configuration.WriteTo.Elasticsearch(
                    new Serilog.Sinks.Elasticsearch.ElasticsearchSinkOptions(new Uri(elasticsearchUrl))
                    {
                        AutoRegisterTemplate = false,
                        IndexFormat = "cashflow-logs-{0:yyyy.MM.dd}"
                    });
            }
        });
}
