using Cashflow.Lancamentos.Api.Domain;

namespace Cashflow.Lancamentos.Api.Models;

/// <summary>Corpo JSON recebido em <c>POST /api/v1/lancamentos</c>.</summary>
public sealed record LancamentoRequest(decimal Valor, string? Tipo, string? Descricao);

/// <summary>Representação HTTP de um lançamento registrado ou estornado.</summary>
public sealed record LancamentoModel(
    Guid Id, Guid ComercianteId, DateOnly Data, decimal Valor,
    string Tipo, string? Descricao, Guid? EstornoDe)
{
    /// <summary>Converte a entidade de domínio para o modelo da API.</summary>
    public static LancamentoModel De(Lancamento lancamento) =>
        new(lancamento.Id, lancamento.ComercianteId, lancamento.Data, lancamento.Valor,
            lancamento.Tipo.NoContrato(), lancamento.Descricao, lancamento.EstornoDe);
}

/// <summary>Item retornado na listagem diária de lançamentos.</summary>
public sealed record LancamentoDoDiaModel(
    Guid Id, DateOnly Data, decimal Valor, string Tipo, string? Descricao,
    Guid? EstornoDe, bool Estornado, DateTimeOffset CriadoEm);

/// <summary>Desfechos tipados do registro ou estorno, traduzidos pelo endpoint em códigos HTTP.</summary>
public abstract record ResultadoDoLancamento
{
    /// <summary>Novo registro persistido (201 Created).</summary>
    public sealed record Criado(LancamentoModel Lancamento) : ResultadoDoLancamento;

    /// <summary>Repetição idempotente devolvendo a resposta original gravada (201 Created).</summary>
    public sealed record RespostaRepetida(string RespostaGravada) : ResultadoDoLancamento;

    /// <summary>Mesma chave reutilizada com outro payload/lançamento (422 Unprocessable Entity).</summary>
    public sealed record ChaveUsadaComOutroPedido : ResultadoDoLancamento;

    /// <summary>Requisição concorrente em andamento para a mesma chave (409 Conflict).</summary>
    public sealed record ChaveEmProcessamento : ResultadoDoLancamento;

    /// <summary>Lançamento inexistente ou de outro comerciante (404 Not Found).</summary>
    public sealed record LancamentoNaoEncontrado : ResultadoDoLancamento;

    /// <summary>Tentativa de estornar um lançamento que já é estorno (422 Unprocessable Entity).</summary>
    public sealed record EstornoDeEstorno : ResultadoDoLancamento;

    /// <summary>Lançamento já possui estorno registrado (409 Conflict).</summary>
    public sealed record JaEstornado : ResultadoDoLancamento;
}
