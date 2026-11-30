using Cashflow.Consolidado.Api.Data;
using Cashflow.Consolidado.Api.Domain;
using Cashflow.Consolidado.Api.Models;

namespace Cashflow.Consolidado.Api.UseCases;

/// <summary>
/// Responde o consolidado de um dia (RF-03) lendo só a projeção local — nunca chama Lançamentos.
/// Um dia sem movimento responde saldo zero com o acumulado do último dia anterior, nunca 404.
/// </summary>
public sealed class ConsultarConsolidadoDoDiaUseCase(ConsolidadoRepository consolidadoRepository)
{
    /// <summary>O consolidado de <paramref name="data"/> do comerciante.</summary>
    public async Task<ConsolidadoDiarioModel> ExecutarAsync(Guid comercianteId, DateOnly data, CancellationToken ct = default)
    {
        var consolidado = await consolidadoRepository.ObterDoDiaAsync(comercianteId, data, ct)
                          ?? ConsolidadoDiario.SemMovimento(comercianteId, data,
                              await consolidadoRepository.SaldoDeAberturaAsync(comercianteId, data, ct));

        return ConsolidadoDiarioModel.De(consolidado);
    }
}
