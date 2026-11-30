using Cashflow.Contracts;
using Cashflow.Lancamentos.Api.Data;
using Cashflow.Lancamentos.Api.Observability;
using Cashflow.ServiceDefaults.Logging;
using Cashflow.ServiceDefaults.Persistence;
using Confluent.Kafka;

namespace Cashflow.Lancamentos.Api.Outbox;

/// <summary>
/// Worker embutido no serviço de Lançamentos que drena eventos pendentes do outbox (<c>FOR UPDATE SKIP LOCKED</c>)
/// e os publica no Kafka com <c>acks=all</c> e produtor idempotente, preservando ordenação por <c>comercianteId</c>.
/// </summary>
public sealed class OutboxPublisherWorker(
    IServiceProvider services,
    IConfiguration configuration,
    TimeProvider timeProvider,
    LancamentosMetrics metrics,
    ILogger<OutboxPublisherWorker> logger) : BackgroundService
{
    private const int TamanhoDoLote = 100;
    private static readonly TimeSpan EsperaComOutboxVazio = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan EsperaAposFalha = TimeSpan.FromSeconds(1);

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var bootstrapServers = configuration["Kafka:BootstrapServers"];
        if (string.IsNullOrWhiteSpace(bootstrapServers))
        {
            logger.LogDebug("Kafka:BootstrapServers não configurado; publicador de outbox inativo neste processo");
            return;
        }

        var topic = configuration["Kafka:Topic"] ?? Topics.Lancamentos;
        using var producer = new ProducerBuilder<string?, string>(new ProducerConfig
        {
            BootstrapServers = bootstrapServers,
            Acks = Acks.All,
            EnableIdempotence = true
        }).Build();

        logger.LogInformation("publicador do outbox iniciado para o tópico {Topic}", topic);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var enviados = await PublicarLoteAsync(producer, topic, stoppingToken);
                    if (enviados == 0)
                        await Task.Delay(EsperaComOutboxVazio, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "falha no publicador do outbox; tentando novamente em {Espera}", EsperaAposFalha);
                    try { await Task.Delay(EsperaAposFalha, stoppingToken); }
                    catch (OperationCanceledException) { break; }
                }
            }
        }
        finally
        {
            producer.Flush(TimeSpan.FromSeconds(5));
        }
    }

    private async Task<int> PublicarLoteAsync(IProducer<string?, string> producer, string topic, CancellationToken ct)
    {
        await using var scope = services.CreateAsyncScope();
        var session = scope.ServiceProvider.GetRequiredService<DbSession>();
        var outbox = scope.ServiceProvider.GetRequiredService<OutboxRepository>();

        int enviados;
        using (await session.BeginTransactionAsync(cancellationToken: ct))
        {
            var pendentes = await outbox.GetPendentesAsync(TamanhoDoLote, ct);
            foreach (var item in pendentes)
            {
                var entrega = await producer.ProduceAsync(topic, new Message<string?, string>
                {
                    Key = item.PartitionKey,
                    Value = item.PayloadJson
                }, ct);
                RegistrarPublicado(logger, item, entrega.Status.ToString(), entrega.Partition.Value, entrega.Offset.Value);

                await outbox.MarcarPublicadoAsync(item.Id, timeProvider.GetUtcNow(), ct);
            }

            await session.CommitTransactionAsync(ct);
            enviados = pendentes.Count;
        }

        metrics.RegistrarPublicados(enviados);
        metrics.RegistrarIdadeDoPendenteMaisAntigo(await outbox.IdadeDoPendenteMaisAntigoAsync(ct));
        return enviados;
    }

    /// <summary>
    /// Registra um evento publicado (<c>logging.md</c>): <c>EventId</c>, o pseudônimo do comerciante — nunca o id
    /// cru — e o resultado da entrega. O payload não entra no log.
    /// </summary>
    internal static void RegistrarPublicado(ILogger logger, OutboxPendingMessage item, string resultado, int particao, long offset)
    {
        var comercianteNoLog = Guid.TryParse(item.PartitionKey, out var comercianteId)
            ? PseudonimoDeLog.DoComerciante(comercianteId)
            : PseudonimoDeLog.DaChaveDeIdempotencia(item.PartitionKey);

        logger.LogInformation("evento publicado {EventId} {ComercianteHash} {Resultado} {Particao} {Offset}",
            item.Id, comercianteNoLog, resultado, particao, offset);
    }
}
