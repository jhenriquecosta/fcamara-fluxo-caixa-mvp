using System.Reflection;
using NetArchTest.Rules;

namespace Cashflow.ArchTests;

/// <summary>
/// A organização interna de cada serviço, sem as camadas artificiais da versão anterior: o domínio é
/// puro, o broker fica confinado ao worker e a borda HTTP chega ao SQL só pelos casos de uso.
/// </summary>
public sealed class Camadas
{
    public static TheoryData<string> Servicos => new()
    {
        Fronteiras.Lancamentos.GetName().Name!,
        Fronteiras.Consolidado.GetName().Name!
    };

    private static PredicateList Em(string assembly, string pasta) =>
        Types.InAssembly(Assembly.Load(assembly)).That().ResideInNamespaceEndingWith("." + pasta);

    [Theory]
    [MemberData(nameof(Servicos))]
    public void Dominio_nao_conhece_banco_broker_HTTP_nem_as_outras_pastas(string servico) =>
        Fronteiras.SemDependencia(Em(servico, "Domain"),
            "Npgsql", "Dapper", "Confluent.Kafka", "Microsoft.AspNetCore",
            $"{servico}.Data", $"{servico}.Endpoints", $"{servico}.UseCases",
            $"{servico}.Outbox", $"{servico}.Messaging");

    [Theory]
    [MemberData(nameof(Servicos))]
    public void Endpoints_nao_acessam_o_banco_diretamente(string servico) =>
        Fronteiras.SemDependencia(Em(servico, "Endpoints"), "Npgsql", "Dapper", $"{servico}.Data");

    [Theory]
    [MemberData(nameof(Servicos))]
    public void Casos_de_uso_nao_falam_com_o_broker_nem_com_HTTP(string servico) =>
        Fronteiras.SemDependencia(Em(servico, "UseCases"), "Confluent.Kafka", "Microsoft.AspNetCore.Http");

    [Theory]
    [MemberData(nameof(Servicos))]
    public void So_o_worker_fala_com_o_Kafka(string servico)
    {
        var resultado = Types.InAssembly(Assembly.Load(servico))
            .That().DoNotResideInNamespaceEndingWith(".Outbox")
            .And().DoNotResideInNamespaceEndingWith(".Messaging")
            .ShouldNot().HaveDependencyOn("Confluent.Kafka")
            .GetResult();

        Fronteiras.Verificar(resultado);
    }
}
