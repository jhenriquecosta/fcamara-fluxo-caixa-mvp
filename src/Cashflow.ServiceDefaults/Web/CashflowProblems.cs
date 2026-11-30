using Microsoft.AspNetCore.Http;

namespace Cashflow.ServiceDefaults.Web;

/// <summary>Respostas padronizadas de erro em Problem Details (RFC 9457).</summary>
public static class CashflowProblems
{
    /// <summary>400: escrita sem o cabeçalho obrigatório <c>Idempotency-Key</c>.</summary>
    public static IResult IdempotencyKeyObrigatoria() =>
        Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Idempotency-Key é obrigatório");

    /// <summary>400: corpo JSON malformado.</summary>
    public static IResult CorpoInvalido() =>
        Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "corpo inválido");

    /// <summary>422: valor não positivo ou tipo fora de <c>debito</c>/<c>credito</c>.</summary>
    public static IResult LancamentoInvalido() =>
        Results.Problem(statusCode: StatusCodes.Status422UnprocessableEntity, title: "lançamento inválido",
            detail: "valor deve ser maior que zero e tipo deve ser debito ou credito");

    /// <summary>400: data fora do formato <c>yyyy-MM-dd</c>.</summary>
    public static IResult DataInvalida() =>
        Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "data inválida; use yyyy-MM-dd");

    /// <summary>403: token válido sem a claim <c>comercianteId</c>.</summary>
    public static IResult TokenSemComerciante() =>
        Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: "token sem comercianteId");

    /// <summary>422: chave de idempotência reutilizada com payload divergente.</summary>
    public static IResult PayloadDivergente(bool estorno) =>
        Results.Problem(statusCode: StatusCodes.Status422UnprocessableEntity, title: estorno
            ? "mesma idempotency key com outro lançamento"
            : "mesma idempotency key com corpo diferente");

    /// <summary>409: requisição concorrente em processamento para a mesma chave.</summary>
    public static IResult EmProcessamento() =>
        Results.Problem(statusCode: StatusCodes.Status409Conflict,
            title: "requisição em processamento para esta idempotency key");

    /// <summary>404: lançamento inexistente ou pertencente a outro comerciante.</summary>
    public static IResult NaoEncontrado() =>
        Results.Problem(statusCode: StatusCodes.Status404NotFound,
            title: "lançamento não encontrado para este comerciante");

    /// <summary>422: tentativa de estornar um lançamento que já é estorno.</summary>
    public static IResult RegraInvalida() =>
        Results.Problem(statusCode: StatusCodes.Status422UnprocessableEntity,
            title: "um estorno não pode ser estornado");

    /// <summary>409: lançamento já possui estorno registrado.</summary>
    public static IResult JaEstornado() =>
        Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "lançamento já estornado");

    /// <summary>500: resultado inesperado.</summary>
    public static IResult Inesperado() =>
        Results.Problem(statusCode: StatusCodes.Status500InternalServerError);
}
