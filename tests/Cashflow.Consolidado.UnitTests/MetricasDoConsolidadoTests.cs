using System.Diagnostics.Metrics;
using Cashflow.Consolidado.Api.Observability;
using Microsoft.Extensions.DependencyInjection;

namespace Cashflow.Consolidado.UnitTests;

/// <summary>
/// O alerta da DLT é <c>increase(cashflow_dlt_events_total[5m]) &gt; 0</c>. O <c>increase</c> precisa de uma amostra
/// anterior: se a série só nasce no primeiro desvio, já valendo 1, o aumento medido é zero e a primeira
/// mensagem envenenada nunca alerta.
/// </summary>
public sealed class MetricasDoConsolidadoTests
{
    [Fact]
    [Trait("Criterio", "AC7")]
    public void Contador_da_DLT_existe_com_zero_desde_a_subida_para_o_primeiro_desvio_alertar()
    {
        // Arrange
        using var provedor = new ServiceCollection().AddMetrics().BuildServiceProvider();
        var medicoes = new List<long>();
        using var ouvinte = new MeterListener();
        ouvinte.InstrumentPublished = (instrumento, l) =>
        {
            if (instrumento.Meter.Name == ConsolidadoMetrics.MeterName && instrumento.Name == "cashflow.dlt.events")
                l.EnableMeasurementEvents(instrumento);
        };
        ouvinte.SetMeasurementEventCallback<long>((_, valor, _, _) => medicoes.Add(valor));
        ouvinte.Start();

        // Act: o serviço sobe, nenhum evento foi desviado
        _ = new ConsolidadoMetrics(provedor.GetRequiredService<IMeterFactory>());

        // Assert
        Assert.Equal([0L], medicoes);
    }
}
