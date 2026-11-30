using Cashflow.ServiceDefaults.Persistence;
using Npgsql;

namespace Cashflow.Consolidado.Api.Data;

/// <summary>Aplica o esquema SQL idempotente do serviço de Consolidado.</summary>
public static class ConsolidadoDatabaseMigration
{
    private const string ResourceName = "Cashflow.Consolidado.Api.Data.Schema.sql";

    /// <summary>Garante a criação das tabelas <c>consolidado_diario</c> e <c>evento_processado</c>.</summary>
    public static Task ApplySchemaAsync(NpgsqlDataSource dataSource, CancellationToken ct = default) =>
        SqlSchema.ApplyAsync(dataSource, typeof(ConsolidadoDatabaseMigration).Assembly, ResourceName, ct);
}
