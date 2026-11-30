using System.Net.Sockets;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace Cashflow.ServiceDefaults.Web;

/// <summary>Verificação de readiness da dependência PostgreSQL do serviço (<c>GET /health/ready</c>).</summary>
public static class SaudeDoBanco
{
    private static readonly TimeSpan Prazo = TimeSpan.FromSeconds(2);

    /// <summary>Executa <c>SELECT 1</c> com prazo curto; devolve o problema genérico quando o banco não responde.</summary>
    public static async Task<string?> VerificarAsync(IConfiguration configuration, CancellationToken cancellationToken = default)
    {
        var connectionString = configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString))
            return "sem connection string";

        using var prazo = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        prazo.CancelAfter(Prazo);
        try
        {
            await using var conexao = new NpgsqlConnection(connectionString);
            await conexao.OpenAsync(prazo.Token);
            await using var comando = new NpgsqlCommand("SELECT 1", conexao);
            await comando.ExecuteScalarAsync(prazo.Token);
            return null;
        }
        catch (Exception ex) when (ex is NpgsqlException or SocketException or TimeoutException or OperationCanceledException)
        {
            return "banco indisponível";
        }
    }
}
