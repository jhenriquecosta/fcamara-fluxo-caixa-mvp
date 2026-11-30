using Cashflow.Lancamentos.Api.Data;
using Cashflow.Lancamentos.Api.Outbox;
using Cashflow.ServiceDefaults.Logging;
using Microsoft.Extensions.Logging;

namespace Cashflow.Lancamentos.UnitTests;

/// <summary>O log de cada evento publicado pelo outbox (logging.md, "Eventos que sempre devem ser logados").</summary>
public sealed class RegistroDePublicacaoTests
{
    [Fact]
    public void Evento_publicado_registra_eventId_pseudonimo_do_comerciante_e_resultado_sem_o_id_cru_nem_o_payload()
    {
        // Arrange
        var comerciante = Guid.NewGuid();
        var item = new OutboxPendingMessage(Guid.NewGuid(), comerciante.ToString(), "{\"payload\":\"segredo-do-corpo\"}");
        var logger = new LoggerQueGrava();

        // Act
        OutboxPublisherWorker.RegistrarPublicado(logger, item, "Persisted", particao: 2, offset: 41);

        // Assert
        var registro = Assert.Single(logger.Registros);
        Assert.Equal(LogLevel.Information, registro.Nivel);
        Assert.Equal(item.Id, registro.Valor("EventId"));
        Assert.Equal(PseudonimoDeLog.DoComerciante(comerciante), registro.Valor("ComercianteHash"));
        Assert.Equal("Persisted", registro.Valor("Resultado"));
        Assert.DoesNotContain(comerciante.ToString(), registro.Texto);
        Assert.DoesNotContain("segredo-do-corpo", registro.Texto);
    }

    private sealed record Registro(LogLevel Nivel, string Texto, IReadOnlyList<KeyValuePair<string, object?>> Campos)
    {
        public object? Valor(string nome) => Campos.Single(c => c.Key == nome).Value;
    }

    private sealed class LoggerQueGrava : ILogger
    {
        public List<Registro> Registros { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Registros.Add(new Registro(logLevel, formatter(state, exception),
                state as IReadOnlyList<KeyValuePair<string, object?>> ?? []));
    }
}
