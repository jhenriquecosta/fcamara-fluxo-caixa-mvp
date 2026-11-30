using Cashflow.Consolidado.Api.Data;
using Cashflow.Consolidado.Api.Domain;
using Cashflow.ServiceDefaults.Logging;
using Cashflow.ServiceDefaults.Persistence;

namespace Cashflow.Consolidado.Api.UseCases;

/// <summary>
/// Soma no consolidado do dia um movimento que chegou do barramento, numa transação. É idempotente pelo
/// <c>eventId</c>: o consumidor pode repetir em falha transitória e o Kafka pode entregar o mesmo evento
/// duas vezes sem que o saldo some em dobro.
/// </summary>
public sealed class ProjetarMovimentoUseCase(
    DbSession session,
    ConsolidadoRepository consolidadoRepository,
    ILogger<ProjetarMovimentoUseCase> logger)
{
    /// <summary>Projeta <paramref name="movimento"/> e confirma a transação.</summary>
    public async Task<ResultadoDaProjecao> ExecutarAsync(MovimentoDoDia movimento, CancellationToken ct = default)
    {
        ResultadoDaProjecao resultado;
        using (await session.BeginTransactionAsync(cancellationToken: ct))
        {
            resultado = await consolidadoRepository.ProjetarAsync(movimento, ct);
            await session.CommitTransactionAsync(ct);
        }

        var comercianteNoLog = PseudonimoDeLog.DoComerciante(movimento.ComercianteId);
        if (resultado == ResultadoDaProjecao.EventoJaProcessado)
            logger.LogInformation("evento repetido ignorado {EventId} {ComercianteHash}",
                movimento.EventId, comercianteNoLog);
        else
            logger.LogInformation("evento aplicado {EventId} {ComercianteHash} {Data} {Delta}",
                movimento.EventId, comercianteNoLog, movimento.Data, movimento.EfeitoNoSaldo);

        return resultado;
    }
}
