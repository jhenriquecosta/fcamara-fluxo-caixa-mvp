using Cashflow.ServiceDefaults.Persistence;
using Dapper;

namespace Cashflow.Lancamentos.Api.Data;

/// <summary>Estado da tentativa de reserva de uma <c>Idempotency-Key</c>.</summary>
public enum SituacaoDaChave
{
    /// <summary>Chave adquirida por esta requisição.</summary>
    Reservada,
    /// <summary>Chave já finalizada com o mesmo corpo — devolver resposta gravada.</summary>
    JaConcluida,
    /// <summary>Chave já usada com outro corpo/lançamento — recusar com 422.</summary>
    UsadaComOutroPedido,
    /// <summary>Outra requisição ativa está processando a mesma chave — recusar com 409.</summary>
    EmProcessamento
}

/// <summary>Resultado da tentativa de reserva de <c>Idempotency-Key</c>.</summary>
public sealed record ReservaDaChave(SituacaoDaChave Situacao, string? RespostaGravada = null);

/// <summary>Controle transacional de chaves de idempotência na tabela <c>idempotencia</c>.</summary>
public sealed class IdempotenciaRepository(DbSession session)
{
    private static readonly TimeSpan ReservaAbandonadaApos = TimeSpan.FromSeconds(30);

    private sealed record IdempotenciaRow(string CorpoHash, string Status, string? Resposta);

    /// <summary>
    /// Reivindica a chave fora da transação do lançamento (<c>INSERT ... ON CONFLICT DO NOTHING</c>),
    /// permitindo que requisições concorrentes enxerguem imediatamente o estado <c>processando</c> (409).
    /// </summary>
    public async Task<ReservaDaChave> ReservarAsync(
        Guid comercianteId, string chave, string impressaoDoPedido, CancellationToken ct = default)
    {
        var conn = await session.GetConnectionAsync(ct);

        var inserida = await conn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO idempotencia (comerciante_id, chave, corpo_hash, status, processando_desde)
            VALUES (@comercianteId, @chave, @impressaoDoPedido, 'processando', now())
            ON CONFLICT (comerciante_id, chave) DO NOTHING
            """, new { comercianteId, chave, impressaoDoPedido }, cancellationToken: ct));

        if (inserida == 1)
            return new ReservaDaChave(SituacaoDaChave.Reservada);

        var existente = await conn.QuerySingleAsync<IdempotenciaRow>(new CommandDefinition("""
            SELECT corpo_hash AS CorpoHash, status AS Status, resposta::text AS Resposta
            FROM idempotencia
            WHERE comerciante_id = @comercianteId AND chave = @chave
            """, new { comercianteId, chave }, cancellationToken: ct));

        if (existente.CorpoHash != impressaoDoPedido)
            return new ReservaDaChave(SituacaoDaChave.UsadaComOutroPedido);

        if (existente.Status is not ("processando" or "falhou"))
            return new ReservaDaChave(SituacaoDaChave.JaConcluida, existente.Resposta);

        var retomada = await conn.ExecuteAsync(new CommandDefinition("""
            UPDATE idempotencia
            SET status = 'processando', processando_desde = now()
            WHERE comerciante_id = @comercianteId AND chave = @chave
              AND (status = 'falhou'
                   OR (status = 'processando' AND processando_desde < now() - @abandonadaApos))
            """, new { comercianteId, chave, abandonadaApos = ReservaAbandonadaApos }, cancellationToken: ct));

        return retomada == 0
            ? new ReservaDaChave(SituacaoDaChave.EmProcessamento)
            : new ReservaDaChave(SituacaoDaChave.Reservada);
    }

    /// <summary>Grava a resposta JSON final da chave dentro da mesma transação do lançamento.</summary>
    public async Task ConcluirAsync(Guid comercianteId, string chave, Guid lancamentoId, string respostaJson,
        CancellationToken ct = default)
    {
        var conn = await session.GetConnectionAsync(ct);
        await conn.ExecuteAsync(new CommandDefinition("""
            UPDATE idempotencia
            SET status = 'concluido', lancamento_id = @lancamentoId, resposta = CAST(@respostaJson AS jsonb)
            WHERE comerciante_id = @comercianteId AND chave = @chave
            """, new { comercianteId, chave, lancamentoId, respostaJson },
            session.CurrentTransaction, cancellationToken: ct));
    }

    /// <summary>Libera a reserva (estado <c>falhou</c>) fora da transação desfeita para permitir nova tentativa do mesmo pedido.</summary>
    public async Task MarcarFalhaAsync(Guid comercianteId, string chave, CancellationToken ct = default)
    {
        var conn = await session.GetConnectionAsync(ct);
        await conn.ExecuteAsync(new CommandDefinition("""
            UPDATE idempotencia SET status = 'falhou'
            WHERE comerciante_id = @comercianteId AND chave = @chave
            """, new { comercianteId, chave }, cancellationToken: ct));
    }
}
