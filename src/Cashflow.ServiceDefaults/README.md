# Cashflow.ServiceDefaults

> Convenções operacionais transversais das duas APIs .NET 10 (`Cashflow.Lancamentos.Api` e `Cashflow.Consolidado.Api`), sem regras de negócio nem acoplamento entre domínios.

## Por que existe

Os dois serviços são implantados e escalados de forma independente, mas compartilham o mesmo contrato operacional perante o balanceador, o provedor de identidade e a stack de observabilidade: autenticação JWT (OIDC/JWKS ou chave de desenvolvimento), logs estruturados em Compact JSON com correlação HTTP, métricas Prometheus (`/metrics`), sondas de liveness/readiness (`/health/live` e `/health/ready`), Problem Details (RFC 9457) e OpenAPI nativo (`/openapi/v1.json`). Centralizar apenas essa infraestrutura transversal evita duplicação técnica mantendo zero acoplamento de negócio ([ADR-0014](../../docs/arquitetura/adr/0014-dois-servicos-autonomos-e-right-sizing.md)).

## Dependências

| Pode referenciar | Não pode |
|---|---|
| `Cashflow.Contracts`, ASP.NET Core, Npgsql, Serilog, OpenTelemetry | `Cashflow.Lancamentos.Api`, `Cashflow.Consolidado.Api` |
