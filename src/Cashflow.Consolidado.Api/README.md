# Cashflow.Consolidado.Api

> Serviço autônomo de leitura do fluxo de caixa: projeta os eventos de lançamento no saldo diário e responde o consolidado sem depender do serviço de Lançamentos.

## Responsabilidades

- **`GET /api/v1/consolidado/{data}`**: devolve `saldoAnterior`, `saldoDia` e `saldoAcumulado` do comerciante autenticado (escopo `consolidado.read`). Dia sem movimento responde saldo zero com o acumulado do último dia anterior, nunca `404`.
- **`LancamentoEventConsumerWorker`**: `BackgroundService` embutido que consome `cashflow.lancamentos.v1` com commit manual; quatro tentativas (1 s, 2 s, 4 s) e, esgotadas, envio à DLT `cashflow.lancamentos.v1.dlt`.
- **Projeção O(1) idempotente**: `evento_processado` deduplica pelo `eventId`; o upsert soma no dia e propaga o efeito aos dias posteriores já abertos (chegada tardia).

## Isolamento

Não referencia `Cashflow.Lancamentos.Api` e nunca o chama: a leitura usa apenas a projeção local em `cashflow_consolidado` ([ADR-0001](../../docs/arquitetura/adr/0001-dois-servicos-outbox-projecao.md), [ADR-0005](../../docs/arquitetura/adr/0005-projecao-consolidado.md), [ADR-0014](../../docs/arquitetura/adr/0014-dois-servicos-autonomos-e-right-sizing.md)).
