namespace Cashflow.Lancamentos.Api.Domain;

/// <summary>
/// Entrada imutável do livro-caixa do comerciante. Nasce por <see cref="Registrar"/> e nunca é alterada;
/// retificações ocorrem exclusivamente por contra-lançamento criado via <see cref="Estornar"/>.
/// </summary>
public sealed class Lancamento
{
    private Lancamento()
    {
    }

    /// <summary>Identificador único do lançamento.</summary>
    public Guid Id { get; private init; }

    /// <summary>Comerciante proprietário do livro-caixa (extraído do token).</summary>
    public Guid ComercianteId { get; private init; }

    /// <summary>Direção do movimento (<c>Credito</c> ou <c>Debito</c>).</summary>
    public TipoLancamento Tipo { get; private init; }

    /// <summary>Valor estritamente positivo do movimento.</summary>
    public decimal Valor { get; private init; }

    /// <summary>Descrição livre opcional informada no registro.</summary>
    public string? Descricao { get; private init; }

    /// <summary>Data de negócio (America/Sao_Paulo) em que o movimento afeta o saldo diário.</summary>
    public DateOnly Data { get; private init; }

    /// <summary>Instante UTC de criação do registro.</summary>
    public DateTimeOffset CreatedDateTime { get; private init; }

    /// <summary>Identificador do lançamento original quando este registro é um estorno.</summary>
    public Guid? EstornoDe { get; private init; }

    /// <summary>Indica se este movimento representa um contra-lançamento de estorno.</summary>
    public bool EhEstorno => EstornoDe is not null;

    /// <summary>Cria um novo lançamento validando valor positivo.</summary>
    public static Lancamento Registrar(
        Guid comercianteId, TipoLancamento tipo, decimal valor, string? descricao,
        DateOnly data, DateTimeOffset agora)
    {
        if (valor <= 0)
            throw new ArgumentOutOfRangeException(nameof(valor), "valor deve ser maior que zero");

        return new Lancamento
        {
            Id = Guid.NewGuid(),
            ComercianteId = comercianteId,
            Tipo = tipo,
            Valor = valor,
            Descricao = descricao,
            Data = data,
            CreatedDateTime = agora
        };
    }

    /// <summary>Cria um contra-lançamento de mesmo valor e tipo oposto referenciando <paramref name="original"/>.</summary>
    public static Lancamento Estornar(Lancamento original, DateOnly data, DateTimeOffset agora)
    {
        if (original.EhEstorno)
            throw new LancamentoNaoPodeSerEstornadoException();

        return new Lancamento
        {
            Id = Guid.NewGuid(),
            ComercianteId = original.ComercianteId,
            Tipo = original.Tipo.Oposto(),
            Valor = original.Valor,
            Data = data,
            CreatedDateTime = agora,
            EstornoDe = original.Id
        };
    }

    internal static Lancamento ReconstituirDoBanco(
        Guid id, Guid comercianteId, TipoLancamento tipo, decimal valor, string? descricao,
        DateOnly data, DateTimeOffset criadoEm, Guid? estornoDe) =>
        new()
        {
            Id = id,
            ComercianteId = comercianteId,
            Tipo = tipo,
            Valor = valor,
            Descricao = descricao,
            Data = data,
            CreatedDateTime = criadoEm,
            EstornoDe = estornoDe
        };
}
