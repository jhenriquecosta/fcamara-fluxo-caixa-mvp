using Cashflow.Consolidado.Api;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Cashflow.Testing;

/// <summary>
/// O <c>Cashflow.Consolidado.Api</c> como o compose o sobe. Com <paramref name="kafkaBootstrap"/>, o
/// consumidor embutido roda (com esperas de retry curtas); sem ele, só a leitura HTTP.
/// </summary>
public sealed class ConsolidadoApiFactory(
    string connectionString,
    string ambiente = "Testing",
    string? authority = null,
    string? kafkaBootstrap = null) : WebApplicationFactory<ConsolidadoApiEntryPoint>
{
    /// <summary>Sobe o host e os hosted services; o WebApplicationFactory só os inicia no primeiro acesso.</summary>
    public ConsolidadoApiFactory Iniciar()
    {
        _ = Server;
        return this;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        HostSettings.Aplicar(connectionString, kafkaBootstrap, authority,
            new Dictionary<string, string?> { ["Kafka__RetryDelaysMs"] = "200,200,200" });
        builder.UseEnvironment(ambiente);
    }
}
