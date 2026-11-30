# Task 0023-dois-servicos-enxutos — Refatoração para dois serviços autônomos enxutos e right-sizing do MVP

tipo: refactor
branch: refactor/0023-dois-servicos-enxutos
publicacao: https://github.com/jhenriquecosta/fcamara-fluxo-caixa-mvp/pull/56
estado: concluído
worktree: .claude/worktrees/refactor-0023-dois-servicos-enxutos
responsavel: jhenriquecosta@hotmail.com
next_skill: 
issue: #54

## Contexto e Objetivo

Com a versão completa do `ModularMonolith` (`Practical.CleanArchitecture`, Blazor Server BFF e CLI Terminal) preservada na branch `showcase/completa`, refatorar a linha principal para atacar diretamente o overengineering e maximizar a aderência ao enunciado de Arquitetura de Soluções: dois serviços independentes e diretos (`Cashflow.Lancamentos.Api` e `Cashflow.Consolidado.Api`), sem interfaces gráficas periféricas, sem os 7 saltos de indireção interna e com observabilidade pesada sob profile opcional no Docker Compose.

## Critérios de Aceitação

- [x] Solução enxuta em `Cashflow.slnx` contendo apenas `Cashflow.Contracts`, `Cashflow.ServiceDefaults`, `Cashflow.Lancamentos.Api` e `Cashflow.Consolidado.Api` em `src/` (remoção de Blazor, Terminal, Dispatcher/Decorators, Domain/Application artificiais, BackgroundServer compartilhado e Migrator separado)
- [x] Garantias funcionais de Lançamentos intactas: registro, validação, idempotência (`201` com replay da resposta original, `422` e `409` — ADR-0004), estorno por contra-lançamento imutável (`201`/`404`/`409`/`422`), Transactional Outbox na mesma transação SQL e worker próprio publicando no Kafka
- [x] Garantias funcionais de Consolidado intactas: consumo idempotente (`evento_processado`), retry com envio para DLT, cálculo O(1) (`saldoAnterior`, `saldoDia`, `saldoAcumulado`) com propagação para dias posteriores e leitura isolada sem acionar Lançamentos
- [x] Segurança, saúde e contratos intactos: estratégia dupla de JWT (`Auth:Authority` OIDC/JWKS e chave local + `/dev/token`), escopos `lancamentos.write` e `consolidado.read`, `/health/live`, `/health/ready`, `/metrics` e `/openapi/v1.json`
- [x] `compose.yaml` padrão subindo apenas os 4 containers essenciais (`postgres`, `kafka`, `lancamentos-api`, `consolidado-api`), com ELK e Prometheus/Grafana isolados em `--profile observability`, além de `start.sh` e `ci.yml` atualizados
- [x] Governança documental atualizada: `ADR-0014` registrando o right-sizing (superando `0009`, `0010` e `0011` na linha principal com referência para `showcase/completa`), diagramas C4/README/arquitetura-alvo coerentes com a topologia enxuta e suíte completa de testes verde (unidade, integração com Testcontainers, E2E de falha isolada e ArchTests de fronteira)
