# Cashflow.ArchTests

> As fronteiras da arquitetura provadas no binário, não só na documentação.

## Por que existe

Uma referência acidental de `Cashflow.Consolidado.Api` em `Cashflow.Lancamentos.Api` desfaria o requisito central — o serviço de lançamentos não cai quando o consolidado cai — sem que nenhum teste funcional percebesse. Estas regras quebram o build antes.

## O que cobre

| Classe | Regra |
|---|---|
| `Fronteiras` | os dois serviços não se conhecem (tipo nem assembly); `Contracts` não depende de ninguém; `ServiceDefaults` não conhece serviço nem broker |
| `Camadas` | em cada serviço: `Domain` puro (sem Npgsql, Dapper, Kafka, ASP.NET); `Endpoints` não chegam ao SQL; `UseCases` sem broker; Kafka só em `Outbox`/`Messaging` |

Referências: [ADR-0001](../../docs/arquitetura/adr/0001-dois-servicos-outbox-projecao.md), [ADR-0014](../../docs/arquitetura/adr/0014-dois-servicos-autonomos-e-right-sizing.md).
