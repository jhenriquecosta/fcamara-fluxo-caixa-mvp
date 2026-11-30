using System.Data;
using Npgsql;

namespace Cashflow.ServiceDefaults.Persistence;

/// <summary>
/// Sessão de banco por escopo de DI sobre Npgsql + Dapper: compartilha uma única conexão aberta sob demanda
/// e a transação ativa entre os repositórios que participam do mesmo caso de uso.
/// </summary>
public sealed class DbSession(NpgsqlDataSource dataSource) : IAsyncDisposable, IDisposable
{
    private NpgsqlConnection? _connection;

    /// <summary>Transação atualmente aberta neste escopo, ou <c>null</c> fora de transação explícita.</summary>
    public NpgsqlTransaction? CurrentTransaction { get; private set; }

    /// <summary>Obtém a conexão do escopo, abrindo-a na primeira chamada.</summary>
    public async Task<NpgsqlConnection> GetConnectionAsync(CancellationToken cancellationToken = default) =>
        _connection ??= await dataSource.OpenConnectionAsync(cancellationToken);

    /// <summary>Inicia uma transação na conexão do escopo; sair do <c>using</c> sem confirmar desfaz a transação.</summary>
    public async Task<IDisposable> BeginTransactionAsync(
        IsolationLevel isolationLevel = IsolationLevel.ReadCommitted,
        CancellationToken cancellationToken = default)
    {
        if (CurrentTransaction is not null)
            throw new InvalidOperationException("já existe uma transação aberta neste escopo");

        var connection = await GetConnectionAsync(cancellationToken);
        CurrentTransaction = await connection.BeginTransactionAsync(isolationLevel, cancellationToken);
        return new RollbackUnlessCommitted(this);
    }

    /// <summary>Confirma a transação ativa e encerra seu ciclo no escopo.</summary>
    public async Task CommitTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (CurrentTransaction is null)
            throw new InvalidOperationException("nenhuma transação aberta para confirmar");

        await CurrentTransaction.CommitAsync(cancellationToken);
        await EndTransactionAsync();
    }

    private async ValueTask EndTransactionAsync()
    {
        if (CurrentTransaction is null)
            return;

        await CurrentTransaction.DisposeAsync();
        CurrentTransaction = null;
    }

    /// <summary>Desfaz qualquer transação pendente e devolve a conexão ao pool.</summary>
    public async ValueTask DisposeAsync()
    {
        await EndTransactionAsync();
        if (_connection is not null)
            await _connection.DisposeAsync();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        CurrentTransaction?.Dispose();
        CurrentTransaction = null;
        _connection?.Dispose();
    }

    private sealed class RollbackUnlessCommitted(DbSession session) : IDisposable
    {
        public void Dispose() => session.EndTransactionAsync().AsTask().GetAwaiter().GetResult();
    }
}
