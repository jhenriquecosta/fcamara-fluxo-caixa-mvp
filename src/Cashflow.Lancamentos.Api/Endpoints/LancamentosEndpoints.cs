using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Cashflow.Lancamentos.Api.Domain;
using Cashflow.Lancamentos.Api.Models;
using Cashflow.Lancamentos.Api.Observability;
using Cashflow.Lancamentos.Api.UseCases;
using Cashflow.ServiceDefaults.Security;
using Cashflow.ServiceDefaults.Web;
using Cashflow.ServiceDefaults.Web.OpenApi;

namespace Cashflow.Lancamentos.Api.Endpoints;

/// <summary>Rotas HTTP do serviço de Lançamentos.</summary>
public static class LancamentosEndpoints
{
    /// <summary>Mapeia criação, estorno e listagem diária de lançamentos protegidos por escopo OAuth 2.0.</summary>
    public static IEndpointRouteBuilder MapLancamentosEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/lancamentos", RegistrarAsync)
            .RequireAuthorization(Scopes.LancamentosWrite)
            .WithMetadata(new IdempotencyKeyMetadata())
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        app.MapPost("/api/v1/lancamentos/{id:guid}/estornos", EstornarAsync)
            .RequireAuthorization(Scopes.LancamentosWrite)
            .WithMetadata(new IdempotencyKeyMetadata())
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        app.MapGet("/api/v1/lancamentos", ListarAsync)
            .RequireAuthorization(Scopes.LancamentosRead)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        return app;
    }

    private static async Task<IResult> ListarAsync(
        string? data, ClaimsPrincipal user, ListarLancamentosDoDiaUseCase useCase, CancellationToken ct)
    {
        DateOnly? dia = null;
        if (data is not null)
        {
            if (!DateOnly.TryParseExact(data, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                return CashflowProblems.DataInvalida();
            dia = parsed;
        }

        if (CashflowAuth.ComercianteId(user) is not { } comercianteId)
            return CashflowProblems.TokenSemComerciante();

        return Results.Ok(await useCase.ExecutarAsync(comercianteId, dia, ct));
    }

    private static async Task<IResult> RegistrarAsync(
        HttpRequest request, ClaimsPrincipal user, RegistrarLancamentoUseCase useCase,
        LancamentosMetrics metrics, CancellationToken ct)
    {
        var chave = request.Headers["Idempotency-Key"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(chave))
            return CashflowProblems.IdempotencyKeyObrigatoria();

        LancamentoRequest? body;
        try
        {
            body = await request.ReadFromJsonAsync<LancamentoRequest>(ct);
        }
        catch (JsonException)
        {
            return CashflowProblems.CorpoInvalido();
        }

        if (body is null || body.Valor <= 0 || !TipoLancamentoExtensions.TryLerDoContrato(body.Tipo, out var tipo))
            return CashflowProblems.LancamentoInvalido();

        if (CashflowAuth.ComercianteId(user) is not { } comercianteId)
            return CashflowProblems.TokenSemComerciante();

        var resultado = await useCase.ExecutarAsync(comercianteId, tipo, body.Valor, body.Descricao, chave, ct);
        return ParaRespostaHttp(resultado, metrics, estorno: false);
    }

    private static async Task<IResult> EstornarAsync(
        Guid id, HttpRequest request, ClaimsPrincipal user, EstornarLancamentoUseCase useCase,
        LancamentosMetrics metrics, CancellationToken ct)
    {
        var chave = request.Headers["Idempotency-Key"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(chave))
            return CashflowProblems.IdempotencyKeyObrigatoria();

        if (CashflowAuth.ComercianteId(user) is not { } comercianteId)
            return CashflowProblems.TokenSemComerciante();

        var resultado = await useCase.ExecutarAsync(comercianteId, id, chave, ct);
        return ParaRespostaHttp(resultado, metrics, estorno: true);
    }

    private static IResult ParaRespostaHttp(ResultadoDoLancamento resultado, LancamentosMetrics metrics, bool estorno)
    {
        switch (resultado)
        {
            case ResultadoDoLancamento.Criado criado:
                if (estorno) metrics.Estornado();
                else metrics.Registrado();
                return Results.Json(criado.Lancamento, statusCode: StatusCodes.Status201Created);
            case ResultadoDoLancamento.RespostaRepetida repetida:
                metrics.Idempotente();
                return Results.Content(repetida.RespostaGravada, "application/json", statusCode: StatusCodes.Status201Created);
            case ResultadoDoLancamento.ChaveUsadaComOutroPedido:
                metrics.ConflitoPayload();
                return CashflowProblems.PayloadDivergente(estorno);
            case ResultadoDoLancamento.ChaveEmProcessamento:
                metrics.ConflitoConcorrente();
                return CashflowProblems.EmProcessamento();
            case ResultadoDoLancamento.LancamentoNaoEncontrado:
                return CashflowProblems.NaoEncontrado();
            case ResultadoDoLancamento.EstornoDeEstorno:
                return CashflowProblems.RegraInvalida();
            case ResultadoDoLancamento.JaEstornado:
                return CashflowProblems.JaEstornado();
            default:
                return CashflowProblems.Inesperado();
        }
    }
}
