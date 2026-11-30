# Cashflow.Lancamentos.Api

> Serviço autônomo de escrita crítica do fluxo de caixa: registro de créditos/débitos, estorno por contra-lançamento imutável, idempotência estrita e *Transactional Outbox* para o Kafka.

## Responsabilidades

- **`POST /api/v1/lancamentos`**: valida o movimento, reserva `Idempotency-Key` e grava lançamento + evento de outbox + resposta idempotente na mesma transação PostgreSQL.
- **`POST /api/v1/lancamentos/{id}/estornos`**: serializa concorrentes com `SELECT ... FOR UPDATE` + índice único parcial e cria contra-lançamento de tipo oposto sem alterar o original.
- **`GET /api/v1/lancamentos`**: lista movimentos do dia do comerciante autenticado.
- **`OutboxPublisherWorker`**: `BackgroundService` embutido que drena pendentes com `FOR UPDATE SKIP LOCKED` e publica em `cashflow.lancamentos.v1` (`acks=all`, chave `comercianteId`).

## Isolamento

Não referencia `Cashflow.Consolidado.Api` nem depende da disponibilidade do serviço de Consolidado ([ADR-0001](../../docs/arquitetura/adr/0001-dois-servicos-outbox-projecao.md), [ADR-0014](../../docs/arquitetura/adr/0014-dois-servicos-autonomos-e-right-sizing.md)).
