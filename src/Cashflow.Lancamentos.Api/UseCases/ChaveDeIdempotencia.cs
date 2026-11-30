using Cashflow.Lancamentos.Api.Data;
using Cashflow.Lancamentos.Api.Models;
using Cashflow.ServiceDefaults.Logging;

namespace Cashflow.Lancamentos.Api.UseCases;

internal static class ChaveDeIdempotencia
{
    public static ResultadoDoLancamento? RespostaSeJaUsada(
        ReservaDaChave reserva, ILogger logger, string comercianteNoLog, string chave)
    {
        var chaveNoLog = PseudonimoDeLog.DaChaveDeIdempotencia(chave);
        switch (reserva.Situacao)
        {
            case SituacaoDaChave.UsadaComOutroPedido:
                logger.LogWarning("idempotência com payload divergente {ComercianteHash} {ChaveHash}",
                    comercianteNoLog, chaveNoLog);
                return new ResultadoDoLancamento.ChaveUsadaComOutroPedido();
            case SituacaoDaChave.EmProcessamento:
                logger.LogWarning("requisição em processamento para a chave {ComercianteHash} {ChaveHash}",
                    comercianteNoLog, chaveNoLog);
                return new ResultadoDoLancamento.ChaveEmProcessamento();
            case SituacaoDaChave.JaConcluida:
                logger.LogInformation("resposta idempotente devolvida {ComercianteHash} {ChaveHash}",
                    comercianteNoLog, chaveNoLog);
                return new ResultadoDoLancamento.RespostaRepetida(reserva.RespostaGravada!);
            default:
                return null;
        }
    }
}
