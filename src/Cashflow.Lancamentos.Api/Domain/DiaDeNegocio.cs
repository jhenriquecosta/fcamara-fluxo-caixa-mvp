namespace Cashflow.Lancamentos.Api.Domain;

/// <summary>Calcula a data contábil do movimento no fuso de negócio (America/Sao_Paulo).</summary>
public static class DiaDeNegocio
{
    /// <summary>Converte <paramref name="agora"/> para <paramref name="fuso"/> e extrai a data local.</summary>
    public static DateOnly De(DateTimeOffset agora, TimeZoneInfo fuso) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(agora.UtcDateTime, fuso));
}
