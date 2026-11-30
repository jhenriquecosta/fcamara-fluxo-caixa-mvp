using System.Reflection;
using Cashflow.Consolidado.Api;
using Cashflow.Contracts;
using Cashflow.Lancamentos.Api;
using Cashflow.ServiceDefaults;
using NetArchTest.Rules;

namespace Cashflow.ArchTests;

/// <summary>
/// As fronteiras da topologia enxuta (ADR-0014), provadas no binário: dois serviços que não se
/// conhecem, um contrato que não depende de ninguém e uma biblioteca transversal que não conhece serviço.
/// </summary>
public sealed class Fronteiras
{
    internal static readonly Assembly Lancamentos = typeof(LancamentosApiEntryPoint).Assembly;
    internal static readonly Assembly Consolidado = typeof(ConsolidadoApiEntryPoint).Assembly;
    private static readonly Assembly Contratos = typeof(CashflowEvent<>).Assembly;
    private static readonly Assembly Transversal = typeof(CashflowServiceDefaultsExtensions).Assembly;

    internal static void SemDependencia(Types tipos, params string[] proibidos) =>
        Verificar(tipos.ShouldNot().HaveDependencyOnAny(proibidos).GetResult());

    internal static void SemDependencia(PredicateList tipos, params string[] proibidos) =>
        Verificar(tipos.ShouldNot().HaveDependencyOnAny(proibidos).GetResult());

    internal static void Verificar(NetArchTest.Rules.TestResult resultado)
    {
        Assert.True(resultado.IsSuccessful,
            string.Join(", ", resultado.FailingTypeNames ?? Array.Empty<string>()));
    }

    [Fact]
    [Trait("Criterio", "AC8")]
    public void Lancamentos_nao_conhece_o_servico_de_Consolidado() =>
        SemDependencia(Types.InAssembly(Lancamentos), "Cashflow.Consolidado");

    [Fact]
    [Trait("Criterio", "AC8")]
    public void Consolidado_nao_conhece_o_servico_de_Lancamentos() =>
        SemDependencia(Types.InAssembly(Consolidado), "Cashflow.Lancamentos");

    [Fact]
    public void Os_servicos_nao_se_referenciam_nem_por_assembly()
    {
        Assert.DoesNotContain(Lancamentos.GetReferencedAssemblies(), a => a.Name == Consolidado.GetName().Name);
        Assert.DoesNotContain(Consolidado.GetReferencedAssemblies(), a => a.Name == Lancamentos.GetName().Name);
    }

    [Fact]
    public void Contracts_nao_depende_de_nenhum_outro_projeto_nem_de_infraestrutura() =>
        SemDependencia(Types.InAssembly(Contratos),
            "Cashflow.Lancamentos", "Cashflow.Consolidado", "Cashflow.ServiceDefaults",
            "Npgsql", "Dapper", "Confluent.Kafka", "Microsoft.AspNetCore");

    [Fact]
    public void ServiceDefaults_nao_conhece_nenhum_dos_servicos() =>
        SemDependencia(Types.InAssembly(Transversal), "Cashflow.Lancamentos", "Cashflow.Consolidado");

    [Fact]
    public void ServiceDefaults_nao_fala_com_o_broker() =>
        SemDependencia(Types.InAssembly(Transversal), "Confluent.Kafka");
}
