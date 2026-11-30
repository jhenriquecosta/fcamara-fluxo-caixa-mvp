using System.Net;
using Cashflow.Lancamentos.Api.Outbox;
using Cashflow.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Cashflow.Lancamentos.IntegrationTests;

/// <summary>
/// O serviço de Lançamentos é autônomo (ADR-0014): não expõe o consolidado e carrega o próprio
/// publicador do outbox, sem depender de um host de trabalho de fundo compartilhado.
/// </summary>
[Collection("integracao")]
public sealed class IsolamentoTests(PostgresFixture db)
{
    [Fact]
    [Trait("Criterio", "AC8")]
    public async Task Lancamentos_api_nao_expoe_a_rota_do_consolidado()
    {
        using var api = new LancamentosApiFactory(db.ConnectionString);
        using var cliente = api.CreateClient().Autenticado(Guid.NewGuid(), "consolidado.read");

        var resposta = await cliente.GetAsync("/api/v1/consolidado/2026-11-17", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    [Fact]
    public void Lancamentos_api_embute_o_publicador_do_outbox_e_nenhum_outro_trabalho_de_fundo()
    {
        using var api = new LancamentosApiFactory(db.ConnectionString);

        var trabalhosDeFundo = api.Services.GetServices<IHostedService>()
            .Select(s => s.GetType())
            .Where(t => t.FullName?.StartsWith("Cashflow.", StringComparison.Ordinal) == true)
            .ToList();

        Assert.Equal([typeof(OutboxPublisherWorker)], trabalhosDeFundo);
    }
}
