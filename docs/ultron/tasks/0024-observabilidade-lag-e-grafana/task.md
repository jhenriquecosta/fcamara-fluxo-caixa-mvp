# Task 0024-observabilidade-lag-e-grafana — Lag do consumidor falso (offset Unset) e provisionamento do Grafana ignorado

tipo: chore
branch: chore/0024-observabilidade-lag-e-grafana
publicacao: https://github.com/jhenriquecosta/fcamara-fluxo-caixa-mvp/pull/58
estado: concluído
worktree: .claude/worktrees/chore-0024-observabilidade-lag-e-grafana
responsavel: jhenriquecosta@hotmail.com
next_skill: 
issue: #57

## Contexto

O teste ponta a ponta da stack com --profile observability (2026-11-30) revelou dois defeitos anteriores à task 0023:

1. cashflow_consumer_lag reporta 1003 com 3 eventos: sem offset commitado, o Kafka devolve Offset.Unset (-1001) e o cálculo faz high - (-1001). Dispara falso alarme na regra max(cashflow_consumer_lag) > 1000.
2. O Grafana não carrega datasource nem dashboard: datasources.yaml e dashboards.yaml estão na raiz de provisioning/, e o Grafana só lê provisioning/datasources/ e provisioning/dashboards/.

3. O alerta CashflowDltEvents nunca dispara no primeiro desvio: o contador cashflow_dlt_events_total só nasce no primeiro incremento, já valendo 1, e increase() mede zero. Encontrado na mesma verificação, ao injetar uma mensagem envenenada.

## Critérios de Aceitação

- [x] Lag calculado a partir do low watermark quando não há offset commitado (Unset/especial), coberto por teste de unidade — `LagDoConsumidorTests`
- [x] Grafana provisiona o datasource Prometheus e o dashboard Golden Signals na subida — `provisioning/datasources/` e `provisioning/dashboards/`; os 8 painéis respondem (5xx e DLT mostram 0 em vez de "No data")
- [x] O primeiro evento desviado à DLT dispara o alerta CashflowDltEvents — `MetricasDoConsolidadoTests`; verificado na stack: pending → firing
- [x] Verificado na stack real com --profile observability: lag coerente com o número de eventos (3 com 3 pendentes e grupo sem offset) e dashboard respondendo com dados
