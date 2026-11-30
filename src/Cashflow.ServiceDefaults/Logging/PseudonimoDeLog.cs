using System.Security.Cryptography;
using System.Text;

namespace Cashflow.ServiceDefaults.Logging;

/// <summary>
/// Pseudonimização determinística (SHA-256) para logs e impressões digitais de idempotência: permite correlacionar
/// eventos do mesmo comerciante ou chave sem expor identificadores sensíveis nem payloads crus em texto claro.
/// </summary>
public static class PseudonimoDeLog
{
    /// <summary>Prefixo hexadecimal de 16 caracteres do SHA-256 do <paramref name="comercianteId"/>.</summary>
    public static string DoComerciante(Guid comercianteId) =>
        Sha256Hex(comercianteId.ToByteArray())[..16];

    /// <summary>Prefixo hexadecimal de 16 caracteres do SHA-256 da <paramref name="chave"/> de idempotência.</summary>
    public static string DaChaveDeIdempotencia(string chave) =>
        Sha256Hex(Encoding.UTF8.GetBytes(chave))[..16];

    /// <summary>SHA-256 completo em minúsculas usado para comparar o corpo protegido pela chave de idempotência.</summary>
    public static string ImpressaoDigital(string texto) =>
        Sha256Hex(Encoding.UTF8.GetBytes(texto));

    private static string Sha256Hex(byte[] bytes) =>
        Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}
