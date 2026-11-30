using System.Text.Json;
using Cashflow.Contracts;
using Cashflow.Lancamentos.Api.Data;
using Cashflow.Lancamentos.Api.Domain;
using Cashflow.Lancamentos.Api.Models;
using Cashflow.ServiceDefaults.Logging;
using Cashflow.ServiceDefaults.Persistence;
using Npgsql;

namespace Cashflow.Lancamentos.Api.UseCases;

/// <summary>
/// Caso de uso de estorno por contra-lançamento imutável, protegido por idempotência, bloqueio <c>FOR UPDATE</c>
/// e índice único parcial em <c>estorno_de</c>.
/// </summary>
public sealed class EstornarLancamentoUseCase(
    DbSession session,
    LancamentosRepository lancamentosRepository,
    IdempotenciaRepository idempotenciaRepository,
    OutboxRepository outboxRepository,
    TimeProvider timeProvider,
    TimeZoneInfo fusoDoNegocio,
    ILogger<EstornarLancamentoUseCase> logger)
{
    private const string PostgresViolacaoDeUnicidade = "23505";

    /// <summary>Executa o estorno de <paramref name="lancamentoId"/> para o comerciante autenticado.</summary>
    public async Task<ResultadoDoLancamento> ExecutarAsync(
        Guid comercianteId, Guid lancamentoId, string idempotencyKey, CancellationToken ct = default)
    {
        var comercianteNoLog = PseudonimoDeLog.DoComerciante(comercianteId);
        var reserva = await idempotenciaRepository.ReservarAsync(
            comercianteId, idempotencyKey, lancamentoId.ToString(), ct);

        if (ChaveDeIdempotencia.RespostaSeJaUsada(reserva, logger, comercianteNoLog, idempotencyKey) is { } jaRespondido)
            return jaRespondido;

        ResultadoDoLancamento resultado;
        try
        {
            resultado = await EstornarNaTransacaoAsync(comercianteId, lancamentoId, idempotencyKey, ct);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresViolacaoDeUnicidade)
        {
            resultado = new ResultadoDoLancamento.JaEstornado();
        }
        catch (Exception ex)
        {
            await idempotenciaRepository.MarcarFalhaAsync(comercianteId, idempotencyKey, CancellationToken.None);
            logger.LogError(ex, "falha ao estornar lançamento {EstornoDe} {ComercianteHash}",
                lancamentoId, comercianteNoLog);
            throw;
        }

        if (resultado is ResultadoDoLancamento.Criado criado)
        {
            logger.LogInformation("estorno registrado {LancamentoId} {EstornoDe} {ComercianteHash}",
                criado.Lancamento.Id, lancamentoId, comercianteNoLog);
        }
        else
        {
            await idempotenciaRepository.MarcarFalhaAsync(comercianteId, idempotencyKey, ct);
        }

        return resultado;
    }

    private async Task<ResultadoDoLancamento> EstornarNaTransacaoAsync(
        Guid comercianteId, Guid lancamentoId, string idempotencyKey, CancellationToken ct)
    {
        using var transacao = await session.BeginTransactionAsync(cancellationToken: ct);

        var original = await lancamentosRepository.GetForUpdateAsync(comercianteId, lancamentoId, ct);
        if (original is null)
            return new ResultadoDoLancamento.LancamentoNaoEncontrado();

        if (original.EhEstorno)
            return new ResultadoDoLancamento.EstornoDeEstorno();

        if (await lancamentosRepository.ExisteEstornoDeAsync(original.Id, ct))
            return new ResultadoDoLancamento.JaEstornado();

        var agora = timeProvider.GetUtcNow();
        var estorno = Lancamento.Estornar(original, DiaDeNegocio.De(agora, fusoDoNegocio), agora);
        var resposta = LancamentoModel.De(estorno);

        await lancamentosRepository.AddAsync(estorno, ct);
        await outboxRepository.AddLancamentoEventAsync(estorno, agora, ct);
        await idempotenciaRepository.ConcluirAsync(
            comercianteId, idempotencyKey, estorno.Id,
            JsonSerializer.Serialize(resposta, CashflowJson.Options), ct);
        await session.CommitTransactionAsync(ct);

        return new ResultadoDoLancamento.Criado(resposta);
    }
}
