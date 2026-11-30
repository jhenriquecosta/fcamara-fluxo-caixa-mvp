using Cashflow.Consolidado.Api.Messaging;
using Cashflow.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Cashflow.Consolidado.IntegrationTests;

/// <summary>O serviço de Consolidado é autônomo (ADR-0014): carrega o próprio consumidor do barramento.</summary>
[Collection("integracao")]
public sealed class IsolamentoTests(PostgresFixture db)
{
    [Fact]
    public void Consolidado_api_embute_o_consumidor_e_nenhum_outro_trabalho_de_fundo()
    {
        using var api = new ConsolidadoApiFactory(db.ConnectionString);

        var trabalhosDeFundo = api.Services.GetServices<IHostedService>()
            .Select(s => s.GetType())
            .Where(t => t.FullName?.StartsWith("Cashflow.", StringComparison.Ordinal) == true)
            .ToList();

        Assert.Equal([typeof(LancamentoEventConsumerWorker)], trabalhosDeFundo);
    }
}
