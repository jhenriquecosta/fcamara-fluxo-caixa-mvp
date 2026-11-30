using Cashflow.Lancamentos.Api.Domain;
using Cashflow.Lancamentos.Api.Models;
using Cashflow.ServiceDefaults.Persistence;
using Dapper;

namespace Cashflow.Lancamentos.Api.Data;

/// <summary>Persistência explícita (Dapper) da tabela <c>lancamento</c>, compartilhando a transação de <see cref="DbSession"/>.</summary>
public sealed class LancamentosRepository(DbSession session)
{
    private const string Colunas = """
        id AS Id, comerciante_id AS ComercianteId, tipo AS Tipo, valor AS Valor, descricao AS Descricao,
        data AS Data, criado_em AS CriadoEm, estorno_de AS EstornoDe
        """;

    private sealed record LancamentoRow(
        Guid Id, Guid ComercianteId, string Tipo, decimal Valor, string? Descricao,
        DateOnly Data, DateTime CriadoEm, Guid? EstornoDe);

    private sealed record LancamentoDoDiaRow(
        Guid Id, DateOnly Data, decimal Valor, string Tipo, string? Descricao,
        Guid? EstornoDe, bool Estornado, DateTime CriadoEm);

    /// <summary>Insere um lançamento (ou estorno) na transação corrente.</summary>
    public async Task AddAsync(Lancamento entity, CancellationToken ct = default)
    {
        var conn = await session.GetConnectionAsync(ct);
        await conn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO lancamento (id, comerciante_id, tipo, valor, descricao, data, criado_em, estorno_de)
            VALUES (@Id, @ComercianteId, @Tipo, @Valor, @Descricao, @Data, @CriadoEm, @EstornoDe)
            """, new
        {
            entity.Id,
            entity.ComercianteId,
            Tipo = entity.Tipo.NoContrato(),
            entity.Valor,
            entity.Descricao,
            entity.Data,
            CriadoEm = entity.CreatedDateTime,
            entity.EstornoDe
        }, session.CurrentTransaction, cancellationToken: ct));
    }

    /// <summary>Lê o lançamento do comerciante com bloqueio pessimista (<c>FOR UPDATE</c>) para serializar estornos simultâneos.</summary>
    public async Task<Lancamento?> GetForUpdateAsync(Guid comercianteId, Guid id, CancellationToken ct = default)
    {
        var conn = await session.GetConnectionAsync(ct);
        var row = await conn.QuerySingleOrDefaultAsync<LancamentoRow>(new CommandDefinition($"""
            SELECT {Colunas} FROM lancamento
            WHERE id = @id AND comerciante_id = @comercianteId
            FOR UPDATE
            """, new { id, comercianteId }, session.CurrentTransaction, cancellationToken: ct));

        if (row is null)
            return null;

        if (!TipoLancamentoExtensions.TryLerDoContrato(row.Tipo, out var tipo))
            throw new InvalidOperationException($"tipo de lançamento inválido no banco: {row.Tipo}");

        return Lancamento.ReconstituirDoBanco(row.Id, row.ComercianteId, tipo, row.Valor, row.Descricao,
            row.Data, new DateTimeOffset(DateTime.SpecifyKind(row.CriadoEm, DateTimeKind.Utc)), row.EstornoDe);
    }

    /// <summary>Verifica se já existe contra-lançamento apontando para <paramref name="lancamentoId"/>.</summary>
    public async Task<bool> ExisteEstornoDeAsync(Guid lancamentoId, CancellationToken ct = default)
    {
        var conn = await session.GetConnectionAsync(ct);
        return await conn.ExecuteScalarAsync<bool>(new CommandDefinition(
            "SELECT EXISTS (SELECT 1 FROM lancamento WHERE estorno_de = @lancamentoId)",
            new { lancamentoId }, session.CurrentTransaction, cancellationToken: ct));
    }

    /// <summary>Lista os movimentos de um dia do comerciante indicando quais já sofreram estorno.</summary>
    public async Task<IReadOnlyList<LancamentoDoDiaModel>> ListarDoDiaAsync(
        Guid comercianteId, DateOnly data, CancellationToken ct = default)
    {
        var conn = await session.GetConnectionAsync(ct);
        var rows = await conn.QueryAsync<LancamentoDoDiaRow>(new CommandDefinition("""
            SELECT l.id AS Id, l.data AS Data, l.valor AS Valor, l.tipo AS Tipo, l.descricao AS Descricao,
                   l.estorno_de AS EstornoDe, (e.id IS NOT NULL) AS Estornado, l.criado_em AS CriadoEm
            FROM lancamento l
            LEFT JOIN lancamento e ON e.estorno_de = l.id
            WHERE l.comerciante_id = @comercianteId AND l.data = @data
            ORDER BY l.criado_em, l.id
            """, new { comercianteId, data }, session.CurrentTransaction, cancellationToken: ct));

        return rows
            .Select(r => new LancamentoDoDiaModel(r.Id, r.Data, r.Valor, r.Tipo, r.Descricao, r.EstornoDe,
                r.Estornado, new DateTimeOffset(DateTime.SpecifyKind(r.CriadoEm, DateTimeKind.Utc))))
            .ToList();
    }
}
