using Cashflow.Consolidado.Api.Messaging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cashflow.Consolidado.UnitTests;

/// <summary>A política que decide entre seguir tentando e desviar para a DLT (ADR-0005).</summary>
public sealed class TentativasDeConsumoTests
{
    private static readonly TimeSpan[] EsperasCurtas = [TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero];

    private static TentativasDeConsumo Politica() => new(EsperasCurtas, NullLogger.Instance);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Falha_transitoria_e_absorvida_pelas_tentativas()
    {
        var chamadas = 0;

        var processou = await Politica().ExecutarAsync(_ =>
            ++chamadas < 3 ? throw new TimeoutException("banco lento") : Task.CompletedTask, Ct);

        Assert.True(processou);
        Assert.Equal(3, chamadas);
    }

    [Fact]
    [Trait("Criterio", "AC7")]
    public async Task Falha_persistente_esgota_quatro_tentativas_e_devolve_falso_para_ir_a_DLT()
    {
        var chamadas = 0;

        var processou = await Politica().ExecutarAsync(_ =>
        {
            chamadas++;
            throw new InvalidOperationException("mensagem envenenada");
        }, Ct);

        Assert.False(processou);
        Assert.Equal(4, chamadas);
    }

    [Fact]
    public async Task Parada_do_host_propaga_o_cancelamento_em_vez_de_mandar_para_a_DLT()
    {
        using var parada = new CancellationTokenSource();
        await parada.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Politica().ExecutarAsync(ct => Task.FromCanceled(ct), parada.Token));
    }

    [Fact]
    public void A_politica_padrao_espera_1_2_e_4_segundos()
    {
        Assert.Equal([TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4)],
            TentativasDeConsumo.Padrao);
    }
}
