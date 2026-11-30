using Cashflow.Consolidado.Api.Messaging;

namespace Cashflow.Consolidado.UnitTests;

/// <summary>
/// O lag que alimenta o alerta <c>max(cashflow_consumer_lag) &gt; 1000</c>. Um valor inflado aqui é falso alarme
/// de consumidor atrasado; um valor zerado esconde atraso real.
/// </summary>
public sealed class LagDoConsumidorTests
{
    /// <summary>Sem offset commitado, o Kafka devolve <c>Offset.Unset</c> (−1001), não <c>null</c>.</summary>
    private const long SemOffsetCommitado = -1001;

    [Fact]
    public void Sem_offset_commitado_o_lag_conta_a_partir_do_inicio_da_particao_e_nao_do_valor_especial()
    {
        Assert.Equal(3, LancamentoEventConsumerWorker.CalcularLag(high: 3, low: 0, commitado: SemOffsetCommitado));
    }

    [Fact]
    public void Sem_offset_commitado_numa_particao_com_retencao_o_lag_parte_do_low_watermark()
    {
        Assert.Equal(3, LancamentoEventConsumerWorker.CalcularLag(high: 5, low: 2, commitado: SemOffsetCommitado));
    }

    [Fact]
    public void Com_offset_commitado_o_lag_e_o_que_falta_ate_o_high_watermark()
    {
        Assert.Equal(1, LancamentoEventConsumerWorker.CalcularLag(high: 3, low: 0, commitado: 2));
    }

    [Fact]
    public void Lag_nunca_e_negativo()
    {
        Assert.Equal(0, LancamentoEventConsumerWorker.CalcularLag(high: 2, low: 0, commitado: 5));
    }
}
