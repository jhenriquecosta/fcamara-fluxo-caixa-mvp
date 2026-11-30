# Arquitetura de Solução — Fluxo de Caixa Diário (MVP)

**Autor:** J Henrique Costa · **Papel:** Arquitetura de Soluções

---

## Síntese Executiva

Na operação diária de varejo, o livro-caixa do comerciante sofre duas pressões operacionais de natureza oposta: **a escrituração de entradas e saídas na ponta comercial não pode parar sob nenhuma hipótese**, enquanto **a consulta ao relatório consolidado do dia concentra picos de leitura** em janelas de conferência e fechamento (**50 requisições/s com tolerância máxima de 5% de perda**). Acoplar esses dois fluxos num mesmo serviço síncrono faria picos de leitura ou falhas no relatório interromperem o registro de vendas e pagamentos.

Esta solução resolve essa tensão segregando o domínio central de **Tesouraria e Fluxo de Caixa Diário (`CAP-3`)** em dois contextos independentes conectados por eventos assíncronos:

1. **Serviço de Lançamentos (Escrita Crítica / Ledger Imutável):** registra créditos e débitos com idempotência estrita (`Idempotency-Key`), retifica erros operacionais exclusivamente por **contra-lançamento de estorno** (preservando 100% da trilha auditável) e grava o evento em *Transactional Outbox* na mesma transação SQL.
2. **Serviço de Consolidado Diário (Projeção Materializada O(1)):** consome eventos do Kafka de forma idempotente (com *retry* e desvio para *Dead Letter Topic*) e mantém a posição diária pré-calculada (`saldoAnterior`, `saldoDia`, `saldoAcumulado`), respondendo consultas sem jamais acionar o serviço de escrita.

| Indicador Arquitetural | Meta do Desafio | Resultado Verificado / Projetado |
|---|---|---|
| **Isolamento de falha (RNF-1)** | Escrita ativa com Consolidado fora do ar | **100% dos lançamentos aceitos** com `consolidado-api` desligado (provado em teste E2E) |
| **Vazão e perda sob pico (RNF-2)** | 50 req/s com perda ≤ 5% | **100% de sucesso (0% de perda)** e **p95 = 2,49 ms** em ensaio k6 (`3.000` requisições) |
| **Integridade financeira** | Zero duplicidade e trilha auditável | Dupla barreira de idempotência (HTTP + consumidor) e estorno por contra-lançamento |
| **Custo estimado na AWS (`us-east-1`)** | Ordem de grandeza + alavancas FinOps | **≈ US$ 890/mês** com Amazon MSK · **≈ US$ 434/mês** na alternativa pragmática com SQS FIFO |
| **Verificação automatizada** | Testes cobrindo fluxos críticos | **154 testes aprovados** (Domínio, Integração com PostgreSQL/Kafka reais, E2E e ArchTests) |

---

## Governança e Mapa da Documentação

Toda a documentação estratégica, tática e operacional está organizada fora do código-fonte em diretórios dedicados de governança:

### Requisitos Obrigatórios

| Pilar de Arquitetura | Artefato Principal | Conteúdo |
|---|---|---|
| **1. Domínios funcionais e capacidades de negócio (L1/L2)** | [`docs/negocio/README.md`](docs/negocio/README.md) | Mapa L1/L2 agnóstico à tecnologia (`CAP-1` a `CAP-4`), cadeia de valor (`VS-1`), linguagem ubíqua e matriz de realização arquitetural |
| **2. Refinamento de requisitos funcionais e não funcionais** | [`docs/requisitos/requisitos.md`](docs/requisitos/requisitos.md) | PRD completo (`RF-1` a `RF-12`, `RNF-1` a `RNF-8`), contrato do evento, governança SCA e critérios `AC1`–`AC13` |
| **3. Desenho completo da solução (C4 + Arquitetura-Alvo AWS)** | [`docs/arquitetura/arquitetura-alvo.md`](docs/arquitetura/arquitetura-alvo.md) | Diagramas **C4 (Níveis 1, 2 e 3)** e **Arquitetura-Alvo AWS** com fontes editáveis em [`docs/arquitetura/diagramas/`](docs/arquitetura/diagramas/) |
| **4. Justificativas de arquitetura e tecnologias (ADRs)** | [`docs/arquitetura/adr/README.md`](docs/arquitetura/adr/README.md) | Índice executivo e **ADRs 0001 a 0013** com alternativas avaliadas e trade-offs explícitos |

### Diferenciais Estratégicos

- **Arquitetura de Transição (Migração de Legado):** [`docs/arquitetura/transicao.md`](docs/arquitetura/transicao.md) — *Strangler Fig* com leitura/escrita em sombra, CDC/Outbox, reconciliação diária e corte reversível por comerciante.
- **Estimativa de Custos e Alavancas FinOps (AWS):** [`docs/arquitetura/custos.md`](docs/arquitetura/custos.md) — memória de cálculo em `us-east-1` e análise comparativa MSK Provisionado vs. MSK Serverless vs. SQS FIFO e RDS compartilhado vs. dedicado.
- **Monitoramento, SLOs e Observabilidade:** [`docs/arquitetura/observabilidade.md`](docs/arquitetura/observabilidade.md) — *Golden Signals*, *error budget* / *burn rate* ([`observability/slos/cashflow.yml`](observability/slos/cashflow.yml)) e regras de alerta.
- **Segurança de Integração e Modelo de Ameaças:** [`docs/arquitetura/seguranca-integracao.md`](docs/arquitetura/seguranca-integracao.md) — fluxos OIDC PKCE e OAuth 2.0 Client Credentials, validação JWKS, WAF, KMS e pseudonimização de logs.
- **Avaliação Pragmática de Padrões e Dívida Técnica:** [`docs/arquitetura/avaliacao-de-padroes.md`](docs/arquitetura/avaliacao-de-padroes.md) — onde *Options* e *Strategy* reduzem dívida real e onde padrões extras gerariam complexidade desnecessária.

---

## 1. Visão de Negócio — Domínios Funcionais e Capacidades (L1/L2)

O ecossistema financeiro do comerciante compreende quatro domínios de negócio (L1). O MVP realiza integralmente o domínio central de **Tesouraria e Gestão de Fluxo de Caixa Diário (`CAP-3`)** e a capacidade de **Auditoria e Rastreabilidade (`CAP-4.2`)**, integrando-se por contratos explícitos aos domínios vizinhos de originação comercial/operacional (`CAP-1`, `CAP-2`) e conciliação contábil (`CAP-4.1`).

![Mapa de Domínios Funcionais e Capacidades de Negócio (L1/L2)](docs/arquitetura/diagramas/mapa-capacidades-negocio.drawio.png)

👉 Detalhamento completo da cadeia de valor `VS-1` e da matriz de realização em [`docs/negocio/README.md`](docs/negocio/README.md).

---

## 2. Adequação de Escopo e Pragmatismo no MVP

Para conciliar **rigor de prova arquitetural** com **pragmatismo de escopo**, a entrega separa explicitamente o **núcleo mínimo obrigatório do MVP** das **superfícies opcionais de demonstração e operação local**:

| Camada da Entrega | O que contém | Papel e justificativa pragmática |
|---|---|---|
| **Núcleo do MVP** *(Obrigatório)* | `Modules.Lancamentos`, `Modules.Consolidado`, `WebAPI` (2 deploys isolados), `BackgroundServer` (Outbox + Consumer + DLT), `Migrator`, PostgreSQL e Kafka KRaft | Mínimo indispensável para comprovar isolamento real de falha (RNF-1), consistência eventual sem perda/duplicação e leitura O(1) a 50 req/s (RNF-2). |
| **Economias deliberadas de escopo** *(Evitando overengineering)* | Sem Event Sourcing completo ([ADR-0008](docs/arquitetura/adr/0008-event-sourcing-vs-ledger.md)), sem MediatR comercial, sem EF Core onde SQL explícito é mais simples ([ADR-0006](docs/arquitetura/adr/0006-stack-dotnet-10.md)) e instância única de banco com isolamento lógico ([ADR-0003](docs/arquitetura/adr/0003-postgresql-bancos-logicos.md)) | Rejeita complexidade acidental onde não há *driver* de negócio ativo, deixando gatilhos objetivos para evolução futura. |
| **Superfícies complementares de inspeção** *(Opcionais)* | Frontend Blazor Server BFF ([ADR-0010](docs/arquitetura/adr/0010-frontend-blazor-bff.md)), cliente CLI `Cashflow.Terminal`, `./start.sh` ([ADR-0011](docs/arquitetura/adr/0011-superficie-de-demonstracao.md)) e stack local ELK + Prometheus + Grafana | Não fazem parte do requisito funcional mínimo; foram incluídos como clientes externos desacoplados (consomem apenas HTTP) para permitir experimentar perfis de acesso, estorno e observabilidade em um único comando. |

---

## 3. Desenho da Solução — Modelo C4 e Arquitetura-Alvo AWS

### C4 Nível 1 — Contexto do Sistema

![C4 Nível 1 — Contexto do Sistema](docs/arquitetura/diagramas/c4-contexto.drawio.png)

### C4 Nível 2 — Containers (Unidades Implantáveis e Dados)

![C4 Nível 2 — Containers](docs/arquitetura/diagramas/c4-containers.drawio.png)

*(O **C4 Nível 3 — Diagrama de Componentes** dos módulos internos está disponível em [`docs/arquitetura/arquitetura-alvo.md`](docs/arquitetura/arquitetura-alvo.md#3-c4-nível-3--componentes-arquitetura-interna-dos-módulos) e [`docs/arquitetura/diagramas/c4-componentes.drawio.png`](docs/arquitetura/diagramas/c4-componentes.drawio.png).)*

### Arquitetura-Alvo na AWS

![Arquitetura-Alvo na AWS](docs/arquitetura/diagramas/arquitetura-alvo-aws.drawio.png)

### Destaques técnicos da implementação (.NET 10 LTS)

- **Monólito Modular com deploy fisicamente isolado ([ADR-0009](docs/arquitetura/adr/0009-monolito-modular.md)):** um código coeso verificado por `ArchTests`, onde o binário `Cashflow.WebAPI` sobe **duas vezes em containers independentes** (`Modules:Lancamentos:Enabled` vs `Modules:Consolidado:Enabled`), garantindo isolamento real de processo e rede sem duplicar pipeline transversal.
- **Validação JWT pronta para nuvem e para ambiente local ([ADR-0012](docs/arquitetura/adr/0012-options-validados-e-estrategias-nos-pontos-de-variacao.md)):** com `Auth:Authority` configurado, as APIs validam tokens via **OIDC Discovery / JWKS** (padrão do Amazon Cognito, provado em teste automatizado contra emissor OIDC simulado); sem `Auth:Authority`, opera com chave local de desenvolvimento e habilita `/dev/token`.

---

## 4. Como Rodar Localmente

Pré-requisitos: **Docker com Compose**, **.NET 10 SDK** (para testes/CLI) e `jq` (apenas para o roteiro manual via `curl`).

### Caminho rápido: `./start.sh`

```bash
./start.sh               # pré-requisitos → suíte de testes → stack completa → health checks → ELK → painel (--sem-testes pula a suíte)
./start.sh demo          # roteiro ponta a ponta narrado: lançar → outbox → Kafka → consolidado → estorno → idempotência
./start.sh terminal      # cliente interativo de terminal por perfil (sobe a stack automaticamente se necessário)
./start.sh load          # prova de carga do RNF-2 com k6 na rede do Compose (compatível com Linux, macOS e Windows)
./start.sh test          # compila e executa toda a suíte exibindo cada teste aprovado
./start.sh status        # estado dos containers e saúde individual dos serviços
./start.sh down          # encerra a stack (--volumes remove dados persistidos)
```

### Subida manual via Docker Compose

```bash
docker compose up -d --build
observability/scripts/apply-elk.sh   # aplica política ILM, template de índice e data view no Kibana
```

> Caso reutilize volumes de uma execução anterior, execute `docker compose down -v` antes para que `infra/postgres/init.sql` recrie os bancos lógicos e usuários segregados.

| Serviço | URL Local | Credenciais / Observação |
|---|---|---|
| **API de Lançamentos** (`lancamentos-api`) | http://localhost:8080 | OpenAPI: `/openapi/v1.json` · Scalar UI: `/scalar` |
| **API de Consolidado** (`consolidado-api`) | http://localhost:8081 | OpenAPI: `/openapi/v1.json` · Scalar UI: `/scalar` |
| **Workers Assíncronos** (`background-server`) | http://localhost:8082 | `/health` e `/metrics` (Outbox e Consumidor Kafka) |
| **Frontend BFF Opcional** (`web`) | http://localhost:8090 | `operador` / `Operador@123` · `consulta` / `Consulta@123` · `loja2` / `Loja2@123` |
| **Grafana** (*Golden Signals*) | http://localhost:3000 | `admin` / `admin` |
| **Kibana** (`cashflow-logs-*`) | http://localhost:5601 | Logs estruturados JSON correlacionados |
| **Prometheus** | http://localhost:9090 | Scraping e regras de alerta em `observability/prometheus/rules/` |

### Prova de carga reproduzível (RNF-2)

`./start.sh load` executa `load/k6-consolidado.js` no container oficial `grafana/k6:2.4.0` contra `consolidado-api`:

```text
cenário: 50 iterações/s constantes por 60 s · 3.000 requisições
resultado medido: 100% de sucesso (0 falhas) · p95 = 2,49 ms · limites p95 < 200 ms e falha < 5% ✓
```

### Roteiro rápido pela API (`curl`)

```bash
# 1. Emitir token local de desenvolvimento
TOKEN=$(curl -s -X POST localhost:8080/dev/token -H 'Content-Type: application/json' \
  -d '{"comercianteId":"11111111-1111-1111-1111-111111111111","scopes":["lancamentos.write","consolidado.read"]}' \
  | jq -r .token)

# 2. Registrar um crédito de R$ 100,00
LANCAMENTO=$(curl -s -X POST localhost:8080/api/v1/lancamentos \
  -H "Authorization: Bearer $TOKEN" -H 'Idempotency-Key: demo-1' -H 'Content-Type: application/json' \
  -d '{"valor":100.00,"tipo":"credito","descricao":"venda balcao"}')
echo "$LANCAMENTO"

# 3. Reenviar a mesma chave de idempotência (retorna o registro original sem duplicar)
curl -s -X POST localhost:8080/api/v1/lancamentos \
  -H "Authorization: Bearer $TOKEN" -H 'Idempotency-Key: demo-1' -H 'Content-Type: application/json' \
  -d '{"valor":100.00,"tipo":"credito","descricao":"venda balcao"}'

# 4. Consultar a posição consolidada do dia (fuso America/Sao_Paulo)
DIA=$(TZ=America/Sao_Paulo date +%F)
curl -s "localhost:8081/api/v1/consolidado/$DIA" -H "Authorization: Bearer $TOKEN"

# 5. Estornar o lançamento (gera contra-lançamento imutável) e conferir retorno do saldo a zero
ID=$(echo "$LANCAMENTO" | jq -r .id)
curl -s -X POST "localhost:8080/api/v1/lancamentos/$ID/estornos" \
  -H "Authorization: Bearer $TOKEN" -H 'Idempotency-Key: demo-estorno-1'
curl -s "localhost:8081/api/v1/consolidado/$DIA" -H "Authorization: Bearer $TOKEN"
```

---

## 5. Suíte de Testes e Estrutura da Solução

```bash
DOTNET_HOSTBUILDER__RELOADCONFIGONCHANGE=false dotnet test --solution Cashflow.slnx
```

A suíte conta com **154 testes automatizados** (os testes de integração e ponta a ponta provisionam instâncias reais de PostgreSQL e Kafka via *Testcontainers*). É possível filtrar diretamente por critério de aceite do PRD: `dotnet test --solution Cashflow.slnx --filter-trait "Criterio=AC4"`.

| Projeto de Teste | Testes | Cobertura de Comportamento e Arquitetura |
|---|---:|---|
| `Modules.Lancamentos.UnitTests` | 24 | Invariantes de lançamento e estorno, cálculo de dia de negócio (`America/Sao_Paulo`), contrato de tipos e hash de idempotência |
| `Modules.Lancamentos.IntegrationTests` | 37 | Idempotência (`201`, replay, `422`, `409`), estorno e isolamento multi-comerciante, OIDC/JWKS simulado, métricas, OpenAPI por escopo e `/health` |
| `Modules.Consolidado.UnitTests` | 8 | Sinal contábil, rejeição estrita de tipos fora do contrato, anulação por estorno, saldo de abertura e dias sem movimento |
| `Modules.Consolidado.IntegrationTests` | 7 | Consulta O(1), propagação de chegadas tardias para dias subsequentes, validação de data, isolamento de rotas, carga de 50 req/s e OpenAPI |
| `EndToEndTests` | 5 | Topologia completa com PostgreSQL + Kafka reais: fluxo até o consolidado, estorno, deduplicação de entrega repetida, desvio para DLT (`1+3` tentativas) e escrita disponível com Consolidado parado |
| `ArchTests` | 21 | Regras estruturais (NetArchTest): direção de dependências, isolamento entre módulos, obrigatoriedade de passagem pelo `Dispatcher` e desacoplamento HTTP dos clientes |
| `BlazorServerSide.IntegrationTests` | 33 | Autenticação por cookie `HttpOnly`, proteção antiforgery, ausência de JWT no navegador, segregação por perfil e integração das telas |
| `Terminal.Tests` | 19 | Fluxos operacionais e de demonstração da CLI validados com `TestConsole` |

### Organização dos projetos (`src/` e `tests/`)

Cada projeto possui um `README.md` próprio detalhando responsabilidades e fronteiras arquiteturais, e todos os membros públicos de `src/` contam com documentação XML verificada em tempo de compilação (`src/Directory.Build.props`).

| Projeto | Papel Arquitetural | Documentação |
|---|---|---|
| `Cashflow.CrossCuttingConcerns` | Provedor de tempo, pseudonimização de logs, exceções e utilitários base sem dependências externas | [README](src/Cashflow.CrossCuttingConcerns/README.md) |
| `Cashflow.Domain` | Abstrações de entidade, raiz de agregação, eventos de domínio, `IRepository`/`IUnitOfWork` e portas de mensageria | [README](src/Cashflow.Domain/README.md) |
| `Cashflow.Application` | Contratos `ICommand`/`IQuery`, `Dispatcher` e decorators transversais `[AuditLog]` e `[DatabaseRetry]` | [README](src/Cashflow.Application/README.md) |
| `Cashflow.Contracts` | Envelope versionado `CashflowEvent<T>`, payload, constantes de contrato e nomes de tópicos | [README](src/Cashflow.Contracts/README.md) |
| `Cashflow.Infrastructure` | Adaptadores Kafka (retry + DLT + lag), Dapper/Npgsql, Serilog, OpenTelemetry, OpenAPI e autenticação JWT/JWKS | [README](src/Cashflow.Infrastructure/README.md) |
| `Cashflow.Modules.Lancamentos` | Contexto de escrita: comandos, domínio, outbox transacional, repositórios SQL e endpoints Minimal API | [README](src/Cashflow.Modules.Lancamentos/README.md) |
| `Cashflow.Modules.Consolidado` | Contexto de leitura: projeção idempotente, consumidor de eventos, consultas O(1) e endpoints Minimal API | [README](src/Cashflow.Modules.Consolidado/README.md) |
| `Cashflow.WebAPI` | Host HTTP parametrizado por módulo (`Modules:<X>:Enabled`) para deploy independente | [README](src/Cashflow.WebAPI/README.md) |
| `Cashflow.BackgroundServer` | Host dos workers assíncronos (publicador de outbox e consumidor Kafka) | [README](src/Cashflow.BackgroundServer/README.md) |
| `Cashflow.Migrator` | Executor idempotente de migrações SQL por módulo na inicialização | [README](src/Cashflow.Migrator/README.md) |
| `Cashflow.Blazor.Modules` / `BlazorServerSide` | Cliente web opcional em arquitetura BFF | [Modules](src/Cashflow.Blazor.Modules/README.md) · [Host](src/Cashflow.BlazorServerSide/README.md) |
| `Cashflow.Terminal` | Cliente CLI opcional para demonstração guiada e inspeção operacional | [README](src/Cashflow.Terminal/README.md) |
