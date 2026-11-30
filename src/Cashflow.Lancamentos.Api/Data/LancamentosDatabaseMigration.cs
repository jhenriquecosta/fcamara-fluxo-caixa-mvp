using Cashflow.ServiceDefaults.Persistence;
using Npgsql;

namespace Cashflow.Lancamentos.Api.Data;

/// <summary>Aplica o esquema SQL idempotente do serviço de Lançamentos.</summary>
public static class LancamentosDatabaseMigration
{
    private const string ResourceName = "Cashflow.Lancamentos.Api.Data.Schema.sql";

    /// <summary>Garante a criação das tabelas <c>lancamento</c>, <c>idempotencia</c> e <c>outbox_event</c>.</summary>
    public static Task ApplySchemaAsync(NpgsqlDataSource dataSource, CancellationToken ct = default) =>
        SqlSchema.ApplyAsync(dataSource, typeof(LancamentosDatabaseMigration).Assembly, ResourceName, ct);
}
