using Cashflow.Testing;

namespace Cashflow.EndToEndTests;

/// <summary>
/// A topologia do compose dentro do processo de teste: os dois serviços autônomos, cada um com o
/// seu worker embutido — o publicador do outbox em Lançamentos e o consumidor em Consolidado.
/// </summary>
internal sealed class Topologia : IDisposable
{
    /// <summary>O relógio da lancamentos-api: 02h30 de 18/11 em UTC, que é 23h30 de 17/11 em São Paulo.</summary>
    public static readonly DateTimeOffset Agora = new(2026, 11, 18, 2, 30, 0, TimeSpan.Zero);

    /// <summary>O dia de negócio em que os lançamentos feitos às <see cref="Agora"/> caem.</summary>
    public const string Dia = "2026-11-17";

    private readonly LancamentosApiFactory _lancamentos;
    private readonly ConsolidadoApiFactory _consolidado;

    public Topologia(PostgresFixture db, KafkaFixture kafka)
    {
        _lancamentos = new LancamentosApiFactory(db.ConnectionString, Agora, kafkaBootstrap: kafka.BootstrapServers).Iniciar();
        _consolidado = new ConsolidadoApiFactory(db.ConnectionString, kafkaBootstrap: kafka.BootstrapServers).Iniciar();
    }

    /// <summary>Um cliente da lancamentos-api, com escopo de escrita e uma chave de idempotência nova.</summary>
    public HttpClient Lancamentos(Guid comerciante) =>
        _lancamentos.CreateClient().Autenticado(comerciante, "lancamentos.write", Guid.NewGuid().ToString());

    /// <summary>Um cliente da consolidado-api, com escopo de leitura.</summary>
    public HttpClient Consolidado(Guid comerciante) =>
        _consolidado.CreateClient().Autenticado(comerciante, "consolidado.read");

    public void Dispose()
    {
        _consolidado.Dispose();
        _lancamentos.Dispose();
    }
}
