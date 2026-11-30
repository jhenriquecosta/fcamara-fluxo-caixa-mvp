using Cashflow.Lancamentos.Api.Domain;

namespace Cashflow.Lancamentos.UnitTests;

public sealed class DiaDeNegocioTests
{
    private static readonly TimeZoneInfo SaoPaulo = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    [Fact]
    public void Venda_as_23h30_em_Sao_Paulo_conta_no_mesmo_dia_mesmo_ja_sendo_o_dia_seguinte_em_UTC()
    {
        var instanteUtc = new DateTimeOffset(2026, 11, 18, 2, 30, 0, TimeSpan.Zero);

        var dia = DiaDeNegocio.De(instanteUtc, SaoPaulo);

        Assert.Equal(new DateOnly(2026, 11, 17), dia);
    }

    [Fact]
    public void Venda_a_meia_noite_em_Sao_Paulo_ja_conta_no_dia_novo()
    {
        var instanteUtc = new DateTimeOffset(2026, 11, 18, 3, 0, 0, TimeSpan.Zero);

        var dia = DiaDeNegocio.De(instanteUtc, SaoPaulo);

        Assert.Equal(new DateOnly(2026, 11, 18), dia);
    }
}
