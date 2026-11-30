using Cashflow.Lancamentos.Api.Data;
using Cashflow.Lancamentos.Api.Domain;
using Cashflow.Lancamentos.Api.Models;

namespace Cashflow.Lancamentos.Api.UseCases;

/// <summary>Consulta dos movimentos de um dia do comerciante autenticado.</summary>
public sealed class ListarLancamentosDoDiaUseCase(
    LancamentosRepository lancamentosRepository,
    TimeProvider timeProvider,
    TimeZoneInfo fusoDoNegocio)
{
    /// <summary>Lista os movimentos de <paramref name="data"/> (ou do dia atual em São Paulo quando omitida).</summary>
    public Task<IReadOnlyList<LancamentoDoDiaModel>> ExecutarAsync(
        Guid comercianteId, DateOnly? data, CancellationToken ct = default)
    {
        var dia = data ?? DiaDeNegocio.De(timeProvider.GetUtcNow(), fusoDoNegocio);
        return lancamentosRepository.ListarDoDiaAsync(comercianteId, dia, ct);
    }
}
