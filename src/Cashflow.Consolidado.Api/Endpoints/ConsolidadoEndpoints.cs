using System.Globalization;
using System.Security.Claims;
using Cashflow.Consolidado.Api.Models;
using Cashflow.Consolidado.Api.UseCases;
using Cashflow.ServiceDefaults.Security;
using Cashflow.ServiceDefaults.Web;

namespace Cashflow.Consolidado.Api.Endpoints;

/// <summary>Rotas HTTP do serviço de Consolidado.</summary>
public static class ConsolidadoEndpoints
{
    /// <summary>Mapeia a leitura do consolidado diário, exigindo o escopo <c>consolidado.read</c>.</summary>
    public static IEndpointRouteBuilder MapConsolidadoEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/consolidado/{data}", ConsultarDoDiaAsync)
            .RequireAuthorization(Scopes.ConsolidadoRead)
            .Produces<ConsolidadoDiarioModel>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden);
        return app;
    }

    /// <summary><c>GET /api/v1/consolidado/{data}</c>: o saldo do dia <c>yyyy-MM-dd</c> do comerciante do token.</summary>
    private static async Task<IResult> ConsultarDoDiaAsync(
        string data, ClaimsPrincipal user, ConsultarConsolidadoDoDiaUseCase useCase, CancellationToken ct)
    {
        if (!DateOnly.TryParseExact(data, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dia))
            return CashflowProblems.DataInvalida();

        if (CashflowAuth.ComercianteId(user) is not { } comercianteId)
            return CashflowProblems.TokenSemComerciante();

        return Results.Ok(await useCase.ExecutarAsync(comercianteId, dia, ct));
    }
}
