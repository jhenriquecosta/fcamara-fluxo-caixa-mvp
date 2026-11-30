using Cashflow.Consolidado.Api.Data;
using Cashflow.Lancamentos.Api.Data;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace Cashflow.Testing;

/// <summary>Um PostgreSQL por assembly de teste, com o esquema de cada serviço aplicado como o <c>Database:AutoMigrate</c> faria.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    /// <summary>O banco do container. Os dois serviços usam o mesmo nos testes; no compose cada um tem o seu.</summary>
    public string ConnectionString => _container.GetConnectionString();

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();

        await using var dataSource = new NpgsqlDataSourceBuilder(ConnectionString).Build();
        await LancamentosDatabaseMigration.ApplySchemaAsync(dataSource);
        await ConsolidadoDatabaseMigration.ApplySchemaAsync(dataSource);
    }

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();
}
