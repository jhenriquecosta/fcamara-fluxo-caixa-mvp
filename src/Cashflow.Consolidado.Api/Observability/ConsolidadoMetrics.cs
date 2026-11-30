using System.Diagnostics.Metrics;

namespace Cashflow.Consolidado.Api.Observability;

/// <summary>
/// Métricas do consumo, que alimentam os alertas de SLO (<c>observability/prometheus/rules</c>): o lag diz se o
/// consolidado está ficando para trás; a DLT diz se há evento que não consegue ser processado.
/// </summary>
public sealed class ConsolidadoMetrics
{
    /// <summary>Nome do medidor registrado no OpenTelemetry.</summary>
    public const string MeterName = "Cashflow.Consolidado";

    private readonly Gauge<double> _consumerLag;
    private readonly Counter<long> _deadLetterEvents;
    private readonly Counter<long> _eventosProjetados;

    /// <summary>Cria os instrumentos no medidor <see cref="MeterName"/>.</summary>
    public ConsolidadoMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(MeterName);
        _consumerLag = meter.CreateGauge<double>("cashflow.consumer.lag",
            unit: "{message}", description: "Lag do consumidor");
        _deadLetterEvents = meter.CreateCounter<long>("cashflow.dlt.events",
            description: "Eventos enviados à DLT");
        // A série nasce em zero: o alerta usa increase(), que precisa de uma amostra anterior ao primeiro
        // desvio. Sem isto, a série surge já valendo 1, o aumento medido é zero e o primeiro evento na DLT
        // passa sem alerta.
        _deadLetterEvents.Add(0);
        _eventosProjetados = meter.CreateCounter<long>("cashflow.consolidado.eventos",
            description: "Eventos consumidos por resultado da projeção");
    }

    /// <summary>Quantas mensagens da partição ainda faltam consumir (<c>cashflow_consumer_lag</c>).</summary>
    public void RegistrarLag(double pendentes) => _consumerLag.Record(pendentes);

    /// <summary>Conta um evento desviado para a DLT (<c>cashflow_dlt_events_total</c>).</summary>
    public void ContarDeadLetter() => _deadLetterEvents.Add(1);

    /// <summary>Conta um evento consumido com o resultado da projeção (<c>somado</c> ou <c>repetido</c>).</summary>
    public void ContarProjetado(bool repetido) =>
        _eventosProjetados.Add(1, new KeyValuePair<string, object?>("resultado", repetido ? "repetido" : "somado"));
}
