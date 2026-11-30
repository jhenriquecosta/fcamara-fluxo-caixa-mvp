using Cashflow.Contracts;

namespace Cashflow.Lancamentos.Api.Domain;

/// <summary>Direção do movimento financeiro no livro-caixa.</summary>
public enum TipoLancamento
{
    /// <summary>Saída de caixa (subtrai do saldo).</summary>
    Debito,

    /// <summary>Entrada de caixa (soma ao saldo).</summary>
    Credito
}

/// <summary>Conversões explícitas entre <see cref="TipoLancamento"/> e os literais do contrato publicado.</summary>
public static class TipoLancamentoExtensions
{
    /// <summary>Texto canônico no contrato HTTP, SQL e Kafka (<c>credito</c> ou <c>debito</c>).</summary>
    public static string NoContrato(this TipoLancamento tipo) =>
        tipo == TipoLancamento.Credito ? TiposDeLancamento.Credito : TiposDeLancamento.Debito;

    /// <summary>Tipo oposto utilizado para gerar contra-lançamentos de estorno.</summary>
    public static TipoLancamento Oposto(this TipoLancamento tipo) =>
        tipo == TipoLancamento.Credito ? TipoLancamento.Debito : TipoLancamento.Credito;

    /// <summary>Valida estritamente <c>credito</c> ou <c>debito</c> (case-insensitive), recusando valores numéricos.</summary>
    public static bool TryLerDoContrato(string? texto, out TipoLancamento tipo)
    {
        if (string.Equals(texto, TiposDeLancamento.Credito, StringComparison.OrdinalIgnoreCase))
        {
            tipo = TipoLancamento.Credito;
            return true;
        }

        tipo = TipoLancamento.Debito;
        return string.Equals(texto, TiposDeLancamento.Debito, StringComparison.OrdinalIgnoreCase);
    }
}
