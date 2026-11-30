namespace Cashflow.Consolidado.Api.Messaging;

/// <summary>
/// A política de tentativas do consumidor (ADR-0005): uma tentativa inicial mais uma por espera de
/// <see cref="Esperas"/>. Esgotadas, quem chama desvia a mensagem para a DLT. Isolada do Kafka para ser testada.
/// </summary>
public sealed class TentativasDeConsumo(IReadOnlyList<TimeSpan> esperas, ILogger logger)
{
    /// <summary>As esperas padrão: 1 s, 2 s e 4 s — quatro tentativas no total.</summary>
    public static readonly IReadOnlyList<TimeSpan> Padrao =
        [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4)];

    /// <summary>As esperas entre tentativas.</summary>
    public IReadOnlyList<TimeSpan> Esperas => esperas;

    /// <summary>Executa <paramref name="acao"/> até ela concluir ou as tentativas acabarem. Falso quando a falha persiste.</summary>
    /// <exception cref="OperationCanceledException">O host está parando; a mensagem não é commitada e volta depois.</exception>
    public async Task<bool> ExecutarAsync(Func<CancellationToken, Task> acao, CancellationToken ct)
    {
        for (var tentativa = 0; ; tentativa++)
        {
            try
            {
                await acao(ct);
                return true;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex) when (tentativa < esperas.Count)
            {
                logger.LogWarning(ex, "tentativa {Tentativa} de {Total} falhou; tentando de novo",
                    tentativa + 1, esperas.Count + 1);
                await Task.Delay(esperas[tentativa], ct);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "falha persistente após {Total} tentativas", esperas.Count + 1);
                return false;
            }
        }
    }
}
