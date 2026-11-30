# Revisão — task #0023 dois-servicos-enxutos

**Data:** 2026-11-30 · **Branch:** refactor/0023-dois-servicos-enxutos · **Base:** develop
**Perfil de modelo:** review · **Revisor distinto do codificador:** não — AVISO: o mesmo agente implementou e revisou. A conferência foi feita contra artefatos externos (critérios da task, ADRs, `logging.md`), mas não substitui uma leitura humana do PR.

---

## Veredito

[x] ✅ Conforme — sem achados críticos; o único achado médio foi corrigido na própria task
[ ] 🟡 Conforme com ressalvas
[ ] 🔴 Bloqueado — 0 achado(s) crítico(s)

---

## Achados

### 🔴 Críticos

Nenhum.

### 🟡 Médios

| # | Achado | Artefato | Arquivo/linha |
|---|--------|----------|---------------|
| 1 | O publicador do outbox não registra em log cada evento publicado (`event_id`, `comerciante_hash`, resultado); só há log de início, de falha e a métrica `cashflow_outbox_published`. A lacuna já existia na versão anterior (`LancamentoOutBoxEventPublisher` também não logava) e foi preservada, não introduzida. **Resolvido:** `OutboxPublisherWorker.RegistrarPublicado` registra `EventId`, `ComercianteHash` (pseudônimo), resultado, partição e offset, sem payload; coberto por `RegistroDePublicacaoTests`. | `docs/ultron/agents/logging.md` — "Eventos que sempre devem ser logados: Evento publicado pelo outbox e evento consumido: `event_id`, `comerciante_hash`, resultado" | `src/Cashflow.Lancamentos.Api/Outbox/OutboxPublisherWorker.cs:90` |

---

## Dimensões conferidas

| # | Dimensão | Status | Nota |
|---|----------|--------|------|
| 1 | Escopo (PRD/slices) | — sem artefato | Sem PRD/slices (refactor). Conferido contra os 6 critérios da task: nada fora do escopo; portas configuráveis e demo em `curl` são parte de "start.sh atualizado". |
| 2 | Arquitetura (ADRs) | ✓ | ADR-0001 (nenhuma chamada síncrona entre serviços; ArchTests `Fronteiras`), ADR-0002 (`acks=all`, chave `comercianteId`, DLT), ADR-0003 (usuário e banco por serviço no compose), ADR-0004 (idempotência inalterada; `Repetir_a_requisicao...` verde), ADR-0005 (1+3 tentativas, DLT, propagação a dias posteriores), ADR-0012 (JWT OIDC/JWKS × chave local; `AutenticacaoOidcTests` verde), ADR-0013 (`/openapi/v1.json` por serviço; `OpenApiTests` dos dois serviços verdes), ADR-0014 (registrado nesta task). |
| 3 | Risco de domínio (checklist) | — não aplicável | Nenhum checklist de integração declarado. |
| 4 | Observabilidade (logging.md) | ✓ | Achado médio #1 corrigido. Demais eventos obrigatórios presentes: consumo aplicado/repetido com `EventId` e `ComercianteHash` (pseudônimo, nunca o id cru), tentativas e envio à DLT sem payload, 403 via `OnForbidden`, log de requisição HTTP com `request_id`/`correlation_id`/`trace_id`. Nenhum token, chave ou corpo cru em log. |
| 5 | Escopo em legado (refactor_policy) | — não é legado | `solution.md` não declara `codebase_origin: legacy`. |
| 6 | Critérios de aceitação | ✓ | Os 6 critérios atendidos, com evidência: solução com 4 projetos em `src/` (`Cashflow.slnx`); garantias de Lançamentos (`Cashflow.Lancamentos.IntegrationTests`, 37); garantias de Consolidado (`Cashflow.Consolidado.IntegrationTests`, 9, e `TentativasDeConsumoTests`); segurança/saúde/contratos (`AutenticacaoOidcTests`, `HealthTests`, `OpenApiTests`); compose com 4 essenciais (guarda no `ci.yml`, smoke real em `cashflow-smoke`); ADR-0014, C4 e suíte de 102 testes verde. Texto do critério de idempotência corrigido para o contrato da ADR-0004 (replay devolve `201`). |
| 7 | A saída, não só o cálculo | ✓ | As saídas HTTP têm teste sobre o corpo (`saldoDia`, `saldoAnterior`, `saldoAcumulado`, Problem Details) e a demo em `curl` foi executada contra a stack real. |

---

## Exceções registradas

Nenhuma (não há achado crítico).

---

## Resumo para o corpo do PR

```
Revisão ULTRON: ✅ conforme
- médio corrigido na task: log por evento publicado no outbox (logging.md), com teste
- aviso: revisor não distinto do codificador
```

---

*Gerado por `/ultron-review` entre o verify verde e a abertura do PR.
Não aprova e não faz merge — o ULTRON prepara, o humano decide.*
