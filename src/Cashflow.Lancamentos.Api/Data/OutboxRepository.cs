using Cashflow.Contracts;
using Cashflow.Lancamentos.Api.Domain;
using Cashflow.ServiceDefaults.Persistence;
using Dapper;

namespace Cashflow.Lancamentos.Api.Data;

/// <summary>Registro pendente lido do outbox para publicação no Kafka.</summary>
public sealed record OutboxPendingMessage(Guid Id, string PartitionKey, string PayloadJson);

/// <summary>Persistência do Transactional Outbox na tabela <c>outbox_event</c>.</summary>
public sealed class OutboxRepository(DbSession session)
{
    private sealed record OutboxRow(Guid Id, string PartitionKey, string PayloadJson);

    /// <summary>Grava o evento de lançamento ou estorno no outbox dentro da transação aberta.</summary>
    public async Task AddLancamentoEventAsync(Lancamento lancamento, DateTimeOffset ocorridoEm, CancellationToken ct = default)
    {
        var eventId = Guid.NewGuid();
        var eventType = lancamento.EhEstorno ? EventTypes.LancamentoEstornado : EventTypes.LancamentoRegistrado;

        var envelope = new CashflowEvent<LancamentoEventPayload>(
            eventId,
            eventType,
            ocorridoEm,
            1,
            new LancamentoEventPayload(
                lancamento.Id,
                lancamento.ComercianteId,
                lancamento.Tipo.NoContrato(),
                lancamento.Valor,
                lancamento.Data,
                lancamento.EstornoDe));

        var conn = await session.GetConnectionAsync(ct);
        await conn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO outbox_event (id, event_id, event_type, object_id, payload, criado_em)
            VALUES (@Id, @Id, @EventType, @ObjectId, CAST(@PayloadJson AS jsonb), @CriadoEm)
            """, new
        {
            Id = eventId,
            EventType = eventType,
            ObjectId = lancamento.Id.ToString(),
            PayloadJson = CashflowEventSerializer.Serialize(envelope),
            CriadoEm = ocorridoEm
        }, session.CurrentTransaction, cancellationToken: ct));
    }

    /// <summary>Obtém até <paramref name="limite"/> eventos não publicados com <c>FOR UPDATE SKIP LOCKED</c>.</summary>
    public async Task<IReadOnlyList<OutboxPendingMessage>> GetPendentesAsync(int limite, CancellationToken ct = default)
    {
        var conn = await session.GetConnectionAsync(ct);
        var rows = await conn.QueryAsync<OutboxRow>(new CommandDefinition("""
            SELECT id AS Id,
                   payload->'payload'->>'comercianteId' AS PartitionKey,
                   payload::text AS PayloadJson
            FROM outbox_event
            WHERE publicado_em IS NULL
            ORDER BY criado_em
            LIMIT @limite
            FOR UPDATE SKIP LOCKED
            """, new { limite }, session.CurrentTransaction, cancellationToken: ct));
        return rows.Select(r => new OutboxPendingMessage(r.Id, r.PartitionKey, r.PayloadJson)).ToList();
    }

    /// <summary>Marca um evento do outbox como publicado na transação do lote.</summary>
    public async Task MarcarPublicadoAsync(Guid id, DateTimeOffset publicadoEm, CancellationToken ct = default)
    {
        var conn = await session.GetConnectionAsync(ct);
        await conn.ExecuteAsync(new CommandDefinition(
            "UPDATE outbox_event SET publicado_em = @publicadoEm WHERE id = @id",
            new { id, publicadoEm }, session.CurrentTransaction, cancellationToken: ct));
    }

    /// <summary>Calcula a idade em segundos do evento pendente mais antigo (0 quando a fila está vazia).</summary>
    public async Task<double> IdadeDoPendenteMaisAntigoAsync(CancellationToken ct = default)
    {
        var conn = await session.GetConnectionAsync(ct);
        return await conn.ExecuteScalarAsync<double>(new CommandDefinition("""
            SELECT COALESCE(EXTRACT(EPOCH FROM (now() - MIN(criado_em))), 0)::float8
            FROM outbox_event WHERE publicado_em IS NULL
            """, transaction: session.CurrentTransaction, cancellationToken: ct));
    }
}
