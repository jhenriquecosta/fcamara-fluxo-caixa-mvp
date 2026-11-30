# Task 0024-observabilidade-lag-e-grafana — Lag do consumidor falso (offset Unset) e provisionamento do Grafana ignorado

tipo: chore
branch: chore/0024-observabilidade-lag-e-grafana
estado: em andamento
worktree: .claude/worktrees/chore-0024-observabilidade-lag-e-grafana
responsavel: jhenriquecosta@hotmail.com
next_skill: ultron-coder
issue: #57

## Contexto

O teste ponta a ponta da stack com --profile observability (2026-11-30) revelou dois defeitos anteriores à task 0023:

1. cashflow_consumer_lag reporta 1003 com 3 eventos: sem offset commitado, o Kafka devolve Offset.Unset (-1001) e o cálculo faz high - (-1001). Dispara falso alarme na regra max(cashflow_consumer_lag) > 1000.
2. O Grafana não carrega datasource nem dashboard: datasources.yaml e dashboards.yaml estão na raiz de provisioning/, e o Grafana só lê provisioning/datasources/ e provisioning/dashboards/.

## Critérios de Aceitação

- [ ] Lag calculado a partir do low watermark quando não há offset commitado (Unset/especial), coberto por teste de unidade
- [ ] Grafana provisiona o datasource Prometheus e o dashboard Golden Signals na subida
- [ ] Verificado na stack real com --profile observability: lag coerente com o número de eventos e dashboard respondendo com dados
