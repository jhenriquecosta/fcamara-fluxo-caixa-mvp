using Cashflow.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Memory;

namespace Cashflow.ServiceDefaults.Configuration;

/// <summary>
/// Valores padrão de menor precedência compartilhados pelas duas APIs: emissor/audiência de desenvolvimento,
/// fuso horário do negócio, níveis de log e nomes padrão de tópicos Kafka.
/// </summary>
public static class CashflowDefaults
{
    /// <summary>Mapa imutável dos padrões locais; variáveis de ambiente e <c>appsettings</c> têm precedência.</summary>
    public static readonly IReadOnlyDictionary<string, string?> Values =
        new Dictionary<string, string?>
        {
            ["Auth:Issuer"] = "cashflow-local",
            ["Auth:Audience"] = "cashflow-api",
            ["Auth:SigningKey"] = "dev-only-signing-key-change-me-32-chars-min",
            ["TimeZone:Business"] = "America/Sao_Paulo",
            ["Serilog:MinimumLevel:Default"] = "Information",
            ["Serilog:MinimumLevel:Override:Microsoft"] = "Warning",
            ["Serilog:MinimumLevel:Override:Microsoft.AspNetCore"] = "Warning",
            ["Kafka:Topic"] = Topics.Lancamentos,
            ["Kafka:DeadLetterTopic"] = Topics.LancamentosDlt,
            ["Kafka:GroupId"] = Topics.GrupoConsolidado
        };

    /// <summary>Insere os padrões na base da pilha de configuração para que qualquer outra fonte os sobrescreva.</summary>
    public static void RegisterAsLowestPrioritySource(IConfigurationBuilder builder)
    {
        var source = new MemoryConfigurationSource { InitialData = Values };

        if (builder is ConfigurationManager manager)
            manager.Sources.Insert(0, source);
        else
            builder.AddInMemoryCollection(Values);
    }
}
