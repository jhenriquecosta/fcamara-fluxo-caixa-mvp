# ADR-0014 — Dois serviços autônomos enxutos e right-sizing do MVP

**Status:** accepted
**Data:** 2026-11-30
**Autor:** J Henrique Costa
**Versão do documento:** 1.0
**Substitui (na linha principal):** ADR-0009 (monólito modular), ADR-0010 (frontend Blazor BFF), ADR-0011 (superfície de demonstração com Terminal)
**Relacionados:** ADR-0001 (dois serviços, outbox, projeção), ADR-0002 (Kafka), ADR-0003 (bancos por serviço), ADR-0004 (idempotência e estorno), ADR-0005 (projeção), ADR-0006 (stack, Dapper), ADR-0012 (estratégias de JWT), ADR-0013 (OpenAPI) · Issue #54

## Contexto

O enunciado pede dois serviços — controle de lançamentos e consolidado diário — com um requisito central: **o serviço de lançamentos não pode ficar indisponível se o consolidado cair**, e o consolidado deve sustentar 50 req/s com no máximo 5% de perda.

A linha principal tinha crescido além disso. O ADR-0009 adotou o ModularMonolith de referência como estrutura **e** como mecanismo: um host HTTP único ligado por configuração (`Modules:<X>:Enabled`), um `BackgroundServer` compartilhado para o outbox e o consumidor, um `Migrator` separado, `Domain`/`Application`/`Infrastructure`/`CrossCuttingConcerns` genéricos, `Dispatcher` com decorators e `IMessageBus`. Os ADRs 0010 e 0011 somaram um frontend Blazor Server (BFF) e uma UI de terminal. O compose padrão subia 11 containers.

Três problemas apareceram ao avaliar essa forma contra o enunciado:

1. **O isolamento de falha dependia de configuração, não de topologia.** O mesmo binário rodava como `lancamentos-api` e `consolidado-api`; o publicador do outbox e o consumidor dividiam um processo. Uma queda do `BackgroundServer` parava as duas metades do fluxo assíncrono ao mesmo tempo.
2. **Indireção sem variação.** Um lançamento atravessava sete saltos internos (endpoint → `Dispatcher` → decorator → handler → evento de domínio → handler de evento → outbox → worker → comando de publicação → `IMessageBus` → publisher) para fazer o que um caso de uso e um worker fazem. Nenhum dos pontos de extensão tinha uma segunda implementação.
3. **Custo de leitura para quem avalia.** Blazor, Terminal, ELK e Prometheus/Grafana no caminho padrão aumentavam o tempo de subida, a memória exigida (> 4 GB) e a superfície a revisar, sem relação com os requisitos funcionais.

## Decisão

**Dois serviços autônomos e diretos.** A solução passa a ter quatro projetos em `src/`:

| Projeto | Papel | Depende de |
|---|---|---|
| `Cashflow.Contracts` | envelope `CashflowEvent<T>`, `LancamentoEventPayload`, tipos e tópicos — o único contrato entre os serviços | nada |
| `Cashflow.ServiceDefaults` | Serilog, relógio e fuso de negócio, `DbSession` (Npgsql + Dapper), JWT com as duas estratégias (ADR-0012), escopos, Problem Details, OpenAPI/Scalar, OpenTelemetry/Prometheus, `/health/live` e `/health/ready` | Contracts |
| `Cashflow.Lancamentos.Api` | registro, estorno por contra-lançamento, idempotência, outbox na mesma transação e o **`OutboxPublisherWorker` embutido** | Contracts, ServiceDefaults |
| `Cashflow.Consolidado.Api` | leitura do saldo diário e o **`LancamentoEventConsumerWorker` embutido** (4 tentativas, DLT, projeção O(1) idempotente) | Contracts, ServiceDefaults |

Cada serviço organiza o código em pastas com papel único — `Domain` (regras puras), `UseCases` (um caso de uso por classe, chamado diretamente pelo endpoint ou pelo worker), `Data` (SQL explícito e `Schema.sql` embutido), `Endpoints`, `Outbox`/`Messaging` e `Observability` — sem interfaces que tenham uma só implementação.

**Cada serviço é dono do próprio ciclo de vida.** O esquema é aplicado pelo próprio serviço na subida (`Database:AutoMigrate`, `CREATE ... IF NOT EXISTS`) no seu banco lógico (ADR-0003). O worker assíncrono vive no mesmo processo que a API do mesmo serviço: a queda do Consolidado inteiro — API e consumidor — não toca o processo de Lançamentos, que segue aceitando e acumulando no outbox; quando o Consolidado volta, o consumidor alcança pelo offset commitado.

**As fronteiras são provadas no binário.** `Cashflow.ArchTests` falha o build se um serviço referenciar o outro (tipo ou assembly), se `Contracts` ou `ServiceDefaults` conhecerem um serviço, se o `Domain` depender de banco, broker ou HTTP, se um endpoint chegar ao SQL sem caso de uso, ou se o Kafka aparecer fora de `Outbox`/`Messaging`.

**Observabilidade pesada é opcional.** O `compose.yaml` padrão sobe só `postgres`, `kafka`, `lancamentos-api` e `consolidado-api`. ELK (Elasticsearch, Kibana) e Prometheus/Grafana ficam em `--profile observability` (`./start.sh up --observability`); o sink do Elasticsearch só liga quando esse perfil fornece `CASHFLOW_ELASTICSEARCH_URL`. Métricas (`/metrics`), logs JSON estruturados e as sondas de saúde continuam sempre ativos em cada serviço.

**A demonstração é feita contra a API pública.** `./start.sh demo` narra o fluxo em `curl` — lançar, repetir com a mesma chave, divergir o corpo, consolidar, estornar, estornar de novo — usando o `/dev/token` de desenvolvimento. Não há cliente dedicado a manter.

**A versão completa é preservada.** A branch `showcase/completa` guarda o ModularMonolith (ADR-0009), o frontend Blazor BFF (ADR-0010) e o Terminal (ADR-0011) intactos, para quem quiser ver o padrão corporativo de referência aplicado. Na linha principal, os três ADRs passam a `superseded` por este.

## Alternativas consideradas

| Alternativa | Por que não |
|---|---|
| **Manter o ModularMonolith na linha principal** | Atende aos requisitos, mas o isolamento de falha depende de flags de configuração e de um `BackgroundServer` compartilhado; a indireção não tem variação que a justifique no escopo do MVP. Fica preservado em `showcase/completa`. |
| **Um worker por serviço em processo separado** (`lancamentos-outbox`, `consolidado-consumer`) | Isolamento ainda maior, mas dobra containers, imagens e pontos de configuração sem ganho no requisito: o que precisa ficar de pé com o Consolidado fora é Lançamentos, e o worker de Lançamentos já está com ele. É o gatilho de evolução quando a escala de escrita e a de publicação divergirem (ECS permite escalar tarefas separadas do mesmo serviço). |
| **Biblioteca comum mínima ou nenhuma** (copiar auth/logging nos dois) | Duplicaria a validação de JWT e a correlação de logs — os pontos em que divergência vira incidente de segurança ou de suporte. `ServiceDefaults` concentra só o transversal e não conhece serviço (provado pelos ArchTests). |
| **Migrator dedicado** | Um container a mais com ordem de subida (`service_completed_successfully`) para aplicar dois scripts idempotentes. Na AWS, o equivalente é uma tarefa de migração no pipeline; localmente, `Database:AutoMigrate` basta. |

## Consequências

**Positivas**
- O requisito de falha isolada passa a ser topológico: processo, banco e worker separados por serviço. Provado no E2E (`Lancamentos_segue_aceitando_com_o_consolidado_fora...`) e na stack real.
- O caminho de um lançamento cabe numa leitura: endpoint → `RegistrarLancamentoUseCase` → transação (lançamento + outbox + resposta idempotente) → `OutboxPublisherWorker` → Kafka → `LancamentoEventConsumerWorker` → `ProjetarMovimentoUseCase`.
- Subida padrão com 4 containers em vez de 11; a suíte completa (101 testes) roda em ~35 s com Testcontainers.
- O mapeamento para a AWS fica direto: dois serviços ECS Fargate, um MSK, um RDS com dois bancos lógicos.

**Negativas / trade-offs assumidos**
- O `AutoMigrate` na subida não serve para mudanças destrutivas de esquema; elas exigirão uma etapa de migração no pipeline (registrado em `transicao.md`).
- Escalar a API de Lançamentos também escala o publicador do outbox. É seguro (`FOR UPDATE SKIP LOCKED` divide o trabalho), mas não independente — ver a segunda alternativa acima.
- Perde-se o frontend e o Terminal na linha principal; a avaliação visual fica no Scalar (`/scalar`), na demo em `curl` e, com o perfil de observabilidade, em Grafana e Kibana.

## Verificação

- `Cashflow.ArchTests` (`Fronteiras`, `Camadas`) — fronteiras entre serviços e dentro de cada um.
- `Cashflow.EndToEndTests` — fluxo ponta a ponta, mensagem envenenada para a DLT e consolidado fora do ar.
- `.github/workflows/ci.yml` — falha se o perfil padrão do compose deixar de ser exatamente os 4 essenciais.
