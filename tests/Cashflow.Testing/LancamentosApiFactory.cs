using Cashflow.Lancamentos.Api;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Cashflow.Testing;

/// <summary>
/// O <c>Cashflow.Lancamentos.Api</c> como o compose o sobe. Com <paramref name="kafkaBootstrap"/>, o
/// publicador do outbox embutido roda; sem ele, só a API HTTP.
/// </summary>
public sealed class LancamentosApiFactory(
    string connectionString,
    DateTimeOffset? agora = null,
    string ambiente = "Testing",
    string? authority = null,
    string? kafkaBootstrap = null) : WebApplicationFactory<LancamentosApiEntryPoint>
{
    /// <summary>Sobe o host e os hosted services; o WebApplicationFactory só os inicia no primeiro acesso.</summary>
    public LancamentosApiFactory Iniciar()
    {
        _ = Server;
        return this;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        HostSettings.Aplicar(connectionString, kafkaBootstrap, authority);
        builder.UseEnvironment(ambiente);

        if (agora is { } instante)
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(new FixedTimeProvider(instante));
            });
        }
    }
}
