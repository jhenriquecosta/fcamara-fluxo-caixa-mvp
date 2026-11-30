using Cashflow.Consolidado.Api.Domain;

namespace Cashflow.Consolidado.UnitTests;

/// <summary>Como um movimento mexe no saldo e como se lê o saldo de um dia.</summary>
public sealed class ConsolidadoTests
{
    private static readonly DateOnly Dia = new(2026, 11, 17);

    [Theory]
    [InlineData("credito", 70, 70)]
    [InlineData("debito", 70, -70)]
    public void Credito_soma_ao_saldo_e_debito_subtrai(string tipo, decimal valor, decimal efeitoEsperado)
    {
        var movimento = new MovimentoDoDia(Guid.NewGuid(), Guid.NewGuid(), tipo, valor, Dia);

        Assert.Equal(efeitoEsperado, movimento.EfeitoNoSaldo);
    }

    [Theory]
    [InlineData("estorno")]
    [InlineData("Credito")]
    [InlineData("")]
    public void Tipo_fora_do_contrato_e_recusado_em_vez_de_virar_debito(string tipo)
    {
        Assert.Throws<ArgumentException>(() => new MovimentoDoDia(Guid.NewGuid(), Guid.NewGuid(), tipo, 10m, Dia));
    }

    [Fact]
    [Trait("Criterio", "AC4")]
    public void Um_estorno_anula_o_original_no_saldo_porque_chega_com_o_tipo_oposto()
    {
        var credito = new MovimentoDoDia(Guid.NewGuid(), Guid.NewGuid(), "credito", 50m, Dia);
        var estorno = new MovimentoDoDia(Guid.NewGuid(), credito.ComercianteId, "debito", 50m, Dia);

        Assert.Equal(0m, credito.EfeitoNoSaldo + estorno.EfeitoNoSaldo);
    }

    [Fact]
    public void O_saldo_de_abertura_e_o_acumulado_menos_o_movimento_do_dia()
    {
        var consolidado = new ConsolidadoDiario(Guid.NewGuid(), Dia, SaldoDia: 20m, SaldoAcumulado: 50m);

        Assert.Equal(30m, consolidado.SaldoAnterior);
    }

    [Fact]
    public void Dia_sem_movimento_tem_saldo_do_dia_zero_e_carrega_o_acumulado_de_abertura()
    {
        var consolidado = ConsolidadoDiario.SemMovimento(Guid.NewGuid(), Dia, saldoDeAbertura: 120m);

        Assert.Equal(0m, consolidado.SaldoDia);
        Assert.Equal(120m, consolidado.SaldoAnterior);
        Assert.Equal(120m, consolidado.SaldoAcumulado);
    }
}
