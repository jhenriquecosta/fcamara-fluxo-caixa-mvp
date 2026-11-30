namespace Cashflow.Lancamentos.Api.Domain;

/// <summary>Exceção de invariante disparada ao tentar estornar um lançamento que já é estorno.</summary>
public sealed class LancamentoNaoPodeSerEstornadoException()
    : InvalidOperationException("um estorno não pode ser estornado");
