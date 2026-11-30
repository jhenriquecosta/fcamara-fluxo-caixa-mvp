namespace Cashflow.Testing;

/// <summary>
/// A configuração entra por variável de ambiente porque o <c>Program</c> a lê antes do <c>Build</c>.
/// Cada fábrica escreve todas as chaves que usa ao montar o host: as fábricas sobem uma de cada
/// vez, e uma não herda o que a anterior deixou.
/// </summary>
internal static class HostSettings
{
    /// <summary>Escreve banco, Kafka (vazio desliga o worker), autenticação, nível de log e os <paramref name="extras"/>.</summary>
    public static void Aplicar(string connectionString, string? kafkaBootstrap, string? authority,
        IReadOnlyDictionary<string, string?>? extras = null)
    {
        Environment.SetEnvironmentVariable("ConnectionStrings__Default", connectionString);
        Environment.SetEnvironmentVariable("Database__AutoMigrate", "false");
        Environment.SetEnvironmentVariable("Kafka__BootstrapServers", kafkaBootstrap ?? string.Empty);
        Environment.SetEnvironmentVariable("Kafka__RetryDelaysMs", null);
        Environment.SetEnvironmentVariable("Auth__Issuer", TestTokens.Issuer);
        Environment.SetEnvironmentVariable("Auth__Audience", TestTokens.Audience);
        Environment.SetEnvironmentVariable("Auth__SigningKey", TestTokens.SigningKey);
        // Com Authority, o host valida pelo JWKS do emissor; sem ela, pela chave de desenvolvimento.
        Environment.SetEnvironmentVariable("Auth__Authority", authority);
        Environment.SetEnvironmentVariable("Serilog__MinimumLevel__Default", "Warning");

        foreach (var (chave, valor) in extras ?? new Dictionary<string, string?>())
            Environment.SetEnvironmentVariable(chave, valor);
    }
}
