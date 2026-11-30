using System.Reflection;
using Npgsql;

namespace Cashflow.ServiceDefaults.Persistence;

/// <summary>Aplica scripts SQL idempotentes (<c>CREATE TABLE IF NOT EXISTS</c>) embutidos no assembly do serviço.</summary>
public static class SqlSchema
{
    /// <summary>Executa o recurso SQL embutido <paramref name="resourceName"/> contra o <paramref name="dataSource"/>.</summary>
    public static async Task ApplyAsync(
        NpgsqlDataSource dataSource, Assembly assembly, string resourceName, CancellationToken ct = default)
    {
        await using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"recurso SQL embutido não encontrado: {resourceName}");
        using var reader = new StreamReader(stream);
        var sql = await reader.ReadToEndAsync(ct);

        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync(ct);
    }
}
