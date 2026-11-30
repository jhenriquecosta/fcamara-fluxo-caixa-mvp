using Cashflow.Consolidado.Api.Data;
using Cashflow.Consolidado.Api.Domain;
using Cashflow.Consolidado.Api.Observability;
using Cashflow.Consolidado.Api.UseCases;
using Cashflow.Contracts;
using Confluent.Kafka;

namespace Cashflow.Consolidado.Api.Messaging;

/// <summary>
/// Worker embutido no serviço de Consolidado que consome <c>cashflow.lancamentos.v1</c> e projeta cada evento
/// no saldo diário. Nenhum evento se perde em silêncio (ADR-0005): cada mensagem tem as tentativas de
/// <see cref="TentativasDeConsumo"/> e, esgotadas, vai para a DLT. O offset só avança depois de projetar ou
/// de desviar para a DLT.
/// </summary>
/// <remarks>
/// Commit manual e entrega at-least-once: uma queda entre projetar e commitar reentrega a mensagem, e a
/// projeção é idempotente pelo <c>eventId</c> (<c>evento_processado</c>).
/// </remarks>
public sealed class LancamentoEventConsumerWorker(
    IServiceProvider services,
    IConfiguration configuration,
    ConsolidadoMetrics metrics,
    ILogger<LancamentoEventConsumerWorker> logger) : BackgroundService
{
    private static readonly TimeSpan PrazoDoBroker = TimeSpan.FromSeconds(5);
    private const long IntervaloDoLagMs = 5_000;

    private readonly Dictionary<TopicPartition, long> _ultimaAmostraDeLag = new();

    /// <inheritdoc />
    /// <remarks>O <c>Consume</c> bloqueia, por isso o laço roda fora da thread de subida para não travar o host.</remarks>
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var bootstrapServers = configuration["Kafka:BootstrapServers"];
        if (string.IsNullOrWhiteSpace(bootstrapServers))
        {
            logger.LogDebug("Kafka:BootstrapServers não configurado; consumidor inativo neste processo");
            return Task.CompletedTask;
        }

        return Task.Run(() => ConsumirAsync(bootstrapServers, stoppingToken), stoppingToken);
    }

    private async Task ConsumirAsync(string bootstrapServers, CancellationToken ct)
    {
        var topic = configuration["Kafka:Topic"] ?? Topics.Lancamentos;
        var dlt = configuration["Kafka:DeadLetterTopic"] ?? Topics.LancamentosDlt;
        var tentativas = new TentativasDeConsumo(LerEsperas(configuration), logger);

        using var consumer = new ConsumerBuilder<string?, string>(new ConsumerConfig
        {
            BootstrapServers = bootstrapServers,
            GroupId = configuration["Kafka:GroupId"] ?? Topics.GrupoConsolidado,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false
        }).Build();

        using var dltProducer = new ProducerBuilder<string?, string>(new ProducerConfig
        {
            BootstrapServers = bootstrapServers,
            Acks = Acks.All
        }).Build();

        consumer.Subscribe(topic);
        logger.LogInformation("consumidor do consolidado iniciado em {Topic} (DLT {Dlt})", topic, dlt);

        try
        {
            while (!ct.IsCancellationRequested)
            {
                ConsumeResult<string?, string>? consumida;
                try
                {
                    consumida = consumer.Consume(ct);
                }
                catch (ConsumeException ex)
                {
                    logger.LogError(ex, "erro ao consumir a mensagem");
                    continue;
                }

                if (consumida is null || consumida.IsPartitionEOF)
                    continue;

                RegistrarLag(consumer, consumida);

                if (await tentativas.ExecutarAsync(c => ProjetarAsync(consumida.Message.Value, c), ct)
                    || await EnviarParaDltAsync(dltProducer, dlt, consumida, ct))
                {
                    consumer.Commit(consumida);
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // parada do host: o offset da mensagem em curso não foi commitado e ela volta na próxima subida
        }
        finally
        {
            consumer.Close();
        }
    }

    /// <summary>
    /// As esperas entre tentativas, de <c>Kafka:RetryDelaysMs</c> (ex.: <c>100,100,100</c>) ou o
    /// <see cref="TentativasDeConsumo.Padrao"/>. Os testes de integração as encurtam.
    /// </summary>
    internal static IReadOnlyList<TimeSpan> LerEsperas(IConfiguration configuration) =>
        configuration["Kafka:RetryDelaysMs"] is { Length: > 0 } texto
            ? texto.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(ms => TimeSpan.FromMilliseconds(int.Parse(ms, System.Globalization.CultureInfo.InvariantCulture)))
                .ToArray()
            : TentativasDeConsumo.Padrao;

    /// <summary>Abre o envelope e projeta num escopo de DI próprio (uma conexão por mensagem).</summary>
    private async Task ProjetarAsync(string json, CancellationToken ct)
    {
        var evento = CashflowEventSerializer.Deserialize<LancamentoEventPayload>(json)
                     ?? throw new InvalidOperationException("mensagem vazia no tópico");

        await using var scope = services.CreateAsyncScope();
        var useCase = scope.ServiceProvider.GetRequiredService<ProjetarMovimentoUseCase>();
        var resultado = await useCase.ExecutarAsync(MovimentoDoDia.De(evento), ct);
        metrics.ContarProjetado(resultado == ResultadoDaProjecao.EventoJaProcessado);
    }

    /// <summary>Copia a mensagem original, com a mesma chave, para a DLT. Falso se a DLT recusou.</summary>
    private async Task<bool> EnviarParaDltAsync(
        IProducer<string?, string> producer, string dlt, ConsumeResult<string?, string> consumida, CancellationToken ct)
    {
        try
        {
            await producer.ProduceAsync(dlt, new Message<string?, string>
            {
                Key = consumida.Message.Key,
                Value = consumida.Message.Value
            }, ct);
            metrics.ContarDeadLetter();
            logger.LogError("evento desviado para a DLT {Dlt} {Particao} {Offset}",
                dlt, consumida.Partition.Value, consumida.Offset.Value);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "falha ao enviar para a DLT; offset não commitado");
            return false;
        }
    }

    /// <summary>
    /// Mede quanto falta consumir na partição, no máximo a cada 5 s por partição (duas idas ao broker por amostra).
    /// É observação: se o broker não responder, o consumo segue sem ela.
    /// </summary>
    private void RegistrarLag(IConsumer<string?, string> consumer, ConsumeResult<string?, string> consumida)
    {
        var agora = Environment.TickCount64;
        if (_ultimaAmostraDeLag.TryGetValue(consumida.TopicPartition, out var ultima) && agora - ultima < IntervaloDoLagMs)
            return;
        _ultimaAmostraDeLag[consumida.TopicPartition] = agora;

        try
        {
            var watermark = consumer.QueryWatermarkOffsets(consumida.TopicPartition, PrazoDoBroker);
            var commitado = consumer.Committed([consumida.TopicPartition], PrazoDoBroker).FirstOrDefault();
            metrics.RegistrarLag(CalcularLag(watermark.High.Value, watermark.Low.Value,
                commitado?.Offset.Value ?? Offset.Unset.Value));
        }
        catch (KafkaException)
        {
            // sem a métrica o consumo continua
        }
    }

    /// <summary>
    /// Quantas mensagens faltam consumir na partição: do offset commitado até o <paramref name="high"/> watermark.
    /// Sem offset commitado, o Kafka devolve um valor especial negativo (<c>Offset.Unset</c>, −1001), e a conta
    /// parte do <paramref name="low"/> watermark — subtrair o valor especial inflaria o lag em ~1000 e dispararia
    /// o alerta de consumidor atrasado sem atraso nenhum.
    /// </summary>
    internal static long CalcularLag(long high, long low, long commitado) =>
        Math.Max(0, high - (commitado >= 0 ? commitado : low));
}
