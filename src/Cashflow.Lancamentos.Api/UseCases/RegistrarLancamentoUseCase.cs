using System.Globalization;
using System.Text.Json;
using Cashflow.Contracts;
using Cashflow.Lancamentos.Api.Data;
using Cashflow.Lancamentos.Api.Domain;
using Cashflow.Lancamentos.Api.Models;
using Cashflow.ServiceDefaults.Logging;
using Cashflow.ServiceDefaults.Persistence;

namespace Cashflow.Lancamentos.Api.UseCases;

/// <summary>
/// Caso de uso de registro de crédito/débito com idempotência e Transactional Outbox na mesma transação SQL.
/// </summary>
public sealed class RegistrarLancamentoUseCase(
    DbSession session,
    LancamentosRepository lancamentosRepository,
    IdempotenciaRepository idempotenciaRepository,
    OutboxRepository outboxRepository,
    TimeProvider timeProvider,
    TimeZoneInfo fusoDoNegocio,
    ILogger<RegistrarLancamentoUseCase> logger)
{
    /// <summary>Impressão digital normalizada do pedido protegida pela chave de idempotência.</summary>
    public static string ImpressaoDigitalDoCorpo(TipoLancamento tipo, decimal valor, string? descricao) =>
        PseudonimoDeLog.ImpressaoDigital(
            $"{valor.ToString("0.00", CultureInfo.InvariantCulture)}|{tipo.NoContrato()}|{descricao ?? string.Empty}");

    /// <summary>Reserva a chave, grava lançamento + outbox + resposta na mesma transação e libera em caso de falha.</summary>
    public async Task<ResultadoDoLancamento> ExecutarAsync(
        Guid comercianteId, TipoLancamento tipo, decimal valor, string? descricao, string idempotencyKey,
        CancellationToken ct = default)
    {
        var comercianteNoLog = PseudonimoDeLog.DoComerciante(comercianteId);
        var reserva = await idempotenciaRepository.ReservarAsync(
            comercianteId, idempotencyKey, ImpressaoDigitalDoCorpo(tipo, valor, descricao), ct);

        if (ChaveDeIdempotencia.RespostaSeJaUsada(reserva, logger, comercianteNoLog, idempotencyKey) is { } jaRespondido)
            return jaRespondido;

        var agora = timeProvider.GetUtcNow();
        var lancamento = Lancamento.Registrar(
            comercianteId, tipo, valor, descricao, DiaDeNegocio.De(agora, fusoDoNegocio), agora);
        var resposta = LancamentoModel.De(lancamento);

        try
        {
            using (await session.BeginTransactionAsync(cancellationToken: ct))
            {
                await lancamentosRepository.AddAsync(lancamento, ct);
                await outboxRepository.AddLancamentoEventAsync(lancamento, agora, ct);
                await idempotenciaRepository.ConcluirAsync(
                    comercianteId, idempotencyKey, lancamento.Id,
                    JsonSerializer.Serialize(resposta, CashflowJson.Options), ct);
                await session.CommitTransactionAsync(ct);
            }
        }
        catch (Exception ex)
        {
            await idempotenciaRepository.MarcarFalhaAsync(comercianteId, idempotencyKey, CancellationToken.None);
            logger.LogError(ex, "falha ao registrar lançamento {ComercianteHash}", comercianteNoLog);
            throw;
        }

        logger.LogInformation("lançamento registrado {LancamentoId} {ComercianteHash} {Tipo} {Valor}",
            lancamento.Id, comercianteNoLog, lancamento.Tipo.NoContrato(), lancamento.Valor);
        return new ResultadoDoLancamento.Criado(resposta);
    }
}
