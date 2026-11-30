using Cashflow.Consolidado.Api.Domain;
using Cashflow.ServiceDefaults.Persistence;
using Dapper;

namespace Cashflow.Consolidado.Api.Data;

/// <summary>O desfecho de projetar um movimento.</summary>
public enum ResultadoDaProjecao
{
    /// <summary>O movimento foi somado ao dia e propagado aos dias seguintes.</summary>
    Somado,

    /// <summary>O <c>eventId</c> já tinha sido processado; nada mudou.</summary>
    EventoJaProcessado
}

/// <summary>A projeção em SQL (Dapper, ADR-0006). A idempotência e a soma ficam no banco, numa transação.</summary>
public sealed class ConsolidadoRepository(DbSession session)
{
    private sealed record ConsolidadoRow(decimal SaldoDia, decimal SaldoAcumulado);

    /// <summary>O consolidado gravado de <paramref name="data"/>, ou <c>null</c> se o dia não teve movimento.</summary>
    public async Task<ConsolidadoDiario?> ObterDoDiaAsync(Guid comercianteId, DateOnly data, CancellationToken ct = default)
    {
        var conn = await session.GetConnectionAsync(ct);
        var linha = await conn.QuerySingleOrDefaultAsync<ConsolidadoRow>(new CommandDefinition("""
            SELECT saldo_dia AS SaldoDia, saldo_acumulado AS SaldoAcumulado
            FROM consolidado_diario
            WHERE comerciante_id = @comercianteId AND data = @data
            """, new { comercianteId, data }, session.CurrentTransaction, cancellationToken: ct));

        return linha is null ? null : new ConsolidadoDiario(comercianteId, data, linha.SaldoDia, linha.SaldoAcumulado);
    }

    /// <summary>O acumulado do último dia anterior a <paramref name="data"/> com movimento, ou zero.</summary>
    public async Task<decimal> SaldoDeAberturaAsync(Guid comercianteId, DateOnly data, CancellationToken ct = default)
    {
        var conn = await session.GetConnectionAsync(ct);
        return await conn.ExecuteScalarAsync<decimal?>(new CommandDefinition("""
            SELECT saldo_acumulado FROM consolidado_diario
            WHERE comerciante_id = @comercianteId AND data < @data
            ORDER BY data DESC LIMIT 1
            """, new { comercianteId, data }, session.CurrentTransaction, cancellationToken: ct)) ?? 0m;
    }

    /// <summary>Soma o movimento no dia dele, uma vez por <c>eventId</c>, na transação do chamador.</summary>
    /// <remarks>
    /// Três comandos: o <c>INSERT ... ON CONFLICT DO NOTHING</c> em <c>evento_processado</c> é a deduplicação
    /// (inseriu zero linhas, o evento é repetido); depois, o upsert soma o movimento no dia, abrindo o dia com
    /// o acumulado do último anterior quando ele é novo; por fim, o efeito é propagado ao acumulado dos dias
    /// posteriores que já existirem. Cada evento custa O(1) no dia dele mais um UPDATE indexado nos seguintes.
    /// </remarks>
    public async Task<ResultadoDaProjecao> ProjetarAsync(MovimentoDoDia movimento, CancellationToken ct = default)
    {
        var conn = await session.GetConnectionAsync(ct);

        var eventoNovo = await conn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO evento_processado (event_id, processado_em)
            VALUES (@EventId, now())
            ON CONFLICT (event_id) DO NOTHING
            """, new { movimento.EventId }, session.CurrentTransaction, cancellationToken: ct));

        if (eventoNovo == 0)
            return ResultadoDaProjecao.EventoJaProcessado;

        var parametros = new { movimento.ComercianteId, movimento.Data, Efeito = movimento.EfeitoNoSaldo };

        await conn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO consolidado_diario (comerciante_id, data, saldo_dia, saldo_acumulado)
            VALUES (@ComercianteId, @Data, @Efeito,
                    COALESCE((SELECT saldo_acumulado FROM consolidado_diario
                              WHERE comerciante_id = @ComercianteId AND data < @Data
                              ORDER BY data DESC LIMIT 1), 0) + @Efeito)
            ON CONFLICT (comerciante_id, data) DO UPDATE
            SET saldo_dia = consolidado_diario.saldo_dia + EXCLUDED.saldo_dia,
                saldo_acumulado = consolidado_diario.saldo_acumulado + EXCLUDED.saldo_dia
            """, parametros, session.CurrentTransaction, cancellationToken: ct));

        // Chegada tardia (virada da meia-noite, reprocessamento da DLT): os dias seguintes já abertos
        // herdaram um acumulado sem este movimento. Não é retroativo — o dia é o do registro (ADR-0005).
        await conn.ExecuteAsync(new CommandDefinition("""
            UPDATE consolidado_diario
            SET saldo_acumulado = saldo_acumulado + @Efeito
            WHERE comerciante_id = @ComercianteId AND data > @Data
            """, parametros, session.CurrentTransaction, cancellationToken: ct));

        return ResultadoDaProjecao.Somado;
    }
}
