using System.Diagnostics.Metrics;

namespace Cashflow.Lancamentos.Api.Observability;

/// <summary>Métricas de domínio e de outbox exportadas em <c>/metrics</c> pelo serviço de Lançamentos.</summary>
public sealed class LancamentosMetrics
{
    /// <summary>Nome do medidor registrado no OpenTelemetry.</summary>
    public const string MeterName = "Cashflow.Lancamentos";

    private readonly Counter<long> _lancamentosPorDesfecho;
    private readonly Counter<long> _outboxPublicados;
    private readonly Gauge<double> _idadeDoPendenteMaisAntigo;

    /// <summary>Inicializa os contadores e medidores em <see cref="MeterName"/>.</summary>
    public LancamentosMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(MeterName);

        _lancamentosPorDesfecho = meter.CreateCounter<long>(
            "cashflow.lancamentos",
            description: "Lançamentos registrados por resultado");

        _outboxPublicados = meter.CreateCounter<long>(
            "cashflow.outbox.published",
            description: "Eventos publicados pelo outbox");

        _idadeDoPendenteMaisAntigo = meter.CreateGauge<double>(
            "cashflow.outbox.pending_age_seconds",
            unit: "s",
            description: "Idade do evento mais antigo ainda não publicado");
    }

    /// <summary>Incrementa lançamentos novos registrados.</summary>
    public void Registrado() => Contar("registrado");

    /// <summary>Incrementa respostas idempotentes repetidas.</summary>
    public void Idempotente() => Contar("idempotente");

    /// <summary>Incrementa conflitos 422 de payload divergente.</summary>
    public void ConflitoPayload() => Contar("conflito_payload");

    /// <summary>Incrementa conflitos 409 de requisição concorrente.</summary>
    public void ConflitoConcorrente() => Contar("conflito_concorrente");

    /// <summary>Incrementa contra-lançamentos de estorno gravados.</summary>
    public void Estornado() => Contar("estornado");

    /// <summary>Soma a quantidade de eventos publicados no tópico Kafka.</summary>
    public void RegistrarPublicados(int quantidade)
    {
        if (quantidade > 0)
            _outboxPublicados.Add(quantidade);
    }

    /// <summary>Atualiza a idade em segundos do item mais antigo pendente no outbox.</summary>
    public void RegistrarIdadeDoPendenteMaisAntigo(double segundos) => _idadeDoPendenteMaisAntigo.Record(segundos);

    private void Contar(string desfecho) =>
        _lancamentosPorDesfecho.Add(1, new KeyValuePair<string, object?>("resultado", desfecho));
}
