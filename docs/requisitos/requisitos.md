# PRD — Fluxo de Caixa Diário (MVP)

| Campo | Conteúdo |
|---|---|
| **Documento** | PRD-0001 · Refinamento de Requisitos Funcionais e Não Funcionais |
| **Projeto** | fcamara-fluxo-caixa-mvp |
| **Autor** | J Henrique Costa |
| **Data** | 2026-11-18 |
| **Versão do documento** | 1.4 |
| **Status** | accepted |
| **Rastreabilidade** | [Arquitetura de Negócio (L1/L2)](../negocio/README.md) · [Arquitetura-Alvo e C4](../arquitetura/arquitetura-alvo.md) · [ADRs 0001–0013](../arquitetura/adr/README.md) |

> **Síntese:** Dois serviços independentes — **Lançamentos** e **Consolidado Diário** — realizam o domínio central de Tesouraria e Fluxo de Caixa (`CAP-3`), permitindo escriturar débitos e créditos sem duplicidade, retificar divergências por contra-lançamento imutável e consultar a posição diária consolidada em alta vazão, garantindo que o registro de movimentos continue disponível mesmo durante queda ou sobrecarga do consolidado.

## 1. Problema de negócio

Na operação diária do comerciante, movimentos de entrada (`CAP-1` Vendas e Recebimentos) e de saída (`CAP-2` Compras e Desembolsos) convergem para o livro-caixa (`CAP-3`). A solução precisa sustentar três invariantes operacionais e contábeis:

- **Escriturar uma única vez (`CAP-3.1`).** Retentativas de rede ou reenvios de sistemas integradores (PDV, ERP, adquirência) jamais podem duplicar um lançamento financeiro.
- **Retificar sem apagar histórico (`CAP-3.2`, `CAP-4.2`).** Erros operacionais são corrigidos exclusivamente por **estorno (contra-lançamento)** de natureza oposta; o registro original permanece imutável para auditoria.
- **Isolar domínios de falha e de escala (`CAP-3.1` vs `CAP-3.4`).** O serviço de controle de lançamentos não pode ficar indisponível se o sistema de consolidado diário cair (**RNF-1**), e o relatório consolidado precisa sustentar **50 requisições por segundo** em janelas de pico com **no máximo 5% de perda** (**RNF-2**).

## 2. Visão da solução

Uma arquitetura orientada a eventos composta por dois contextos delimitados com deploy independente:

- **Serviço de Lançamentos** valida regras de negócio, reserva a chave de idempotência e grava na mesma transação atômica o lançamento, o comprovante de idempotência e o evento na tabela de *Transactional Outbox*, publicando-o assincronamente no Kafka. O estorno nasce como um novo lançamento vinculado ao original.
- **Serviço de Consolidado Diário** consome os eventos de forma idempotente, descarta entregas duplicadas e mantém uma projeção materializada por comerciante e data (`saldoDia`, `saldoAnterior` e `saldoAcumulado`). A consulta HTTP lê exclusivamente a projeção em tempo constante O(1), sem acionar o Serviço de Lançamentos.

A arquitetura-alvo é desenhada para **AWS** (`Route 53`, `ALB + WAF`, `Cognito`, `ECS Fargate`, `RDS PostgreSQL Multi-AZ`, `Amazon MSK`, `CloudWatch`, `Secrets Manager + KMS`). O MVP executa integralmente em ambiente local via `docker compose` em **.NET 10 LTS**, comprovando em código e testes automatizados todos os mecanismos críticos.

## 3. Histórias de usuário

1. Como comerciante, quero registrar um lançamento de débito ou crédito, para que o fluxo de caixa reflita cada movimento do dia.
2. Como integrador ou operador, quero informar uma chave de idempotência ao registrar, para que uma repetição de envio não duplique o movimento.
3. Como comerciante, quero estornar um lançamento indevido, para corrigir o saldo sem apagar o registro original.
4. Como auditor financeiro, quero que o estorno seja um contra-lançamento explícito, para preservar a trilha contábil completa.
5. Como gestor financeiro, quero consultar o saldo consolidado do dia, para acompanhar a posição de caixa sem apuração manual.
6. Como gestor financeiro, quero visualizar `saldoAnterior` e `saldoAcumulado` junto ao `saldoDia`, para compreender a evolução diária do caixa.
7. Como controladoria, quero que o consolidado seja derivado exclusivamente dos eventos escriturados, eliminando divergências de digitação manual.
8. Como sistema integrador (PDV/ERP), quero autenticar via OAuth 2.0 `client_credentials`, para automatizar o envio de movimentos com segurança.
9. Como usuário humano, quero autenticar via OIDC `authorization_code + PKCE`, para operar respeitando minha alçada (`operador` ou `consulta`).
10. Como operação de loja, quero que o registro de lançamentos continue disponível quando o consolidado cair, para nunca interromper as vendas e pagamentos.
11. Como engenharia de operações, quero retentativas automáticas e envio para *Dead Letter Topic* (DLT) em falhas persistentes de consumo, para que nenhum evento se perca em silêncio.
12. Como engenharia de operações, quero monitorar idade do outbox, lag do consumidor, volume em DLT e erros HTTP 5xx, para agir preventivamente antes de impacto ao negócio.
13. Como auditoria, quero `request_id`, `correlation_id` e `trace_id` em todos os logs estruturados, sem exposição de dados sensíveis.

## 4. Requisitos funcionais

| ID | Requisito | Comportamento observável |
|---|---|---|
| **RF-1** | Registrar lançamento | `POST /api/v1/lancamentos` com header obrigatório `Idempotency-Key`. Corpo: `{ "valor": 100.00, "tipo": "debito" \| "credito", "descricao": "opcional" }`. `comercianteId` extraído exclusivamente do JWT; **dia do lançamento** atribuído pelo servidor no fuso `America/Sao_Paulo`. Resposta `201` com os dados gravados; `valor <= 0` ou `tipo` inválido retorna `422`. |
| **RF-2** | Idempotência estrita | Mesma `Idempotency-Key` + mesmo payload → retorna a resposta original sem duplicar lançamento. Mesma chave + payload divergente → `422 Unprocessable Content`. Requisição concorrente com chave ainda em processamento → `409 Conflict` (reserva em duas fases com janela de expiração de 30 s para falhas abruptas). |
| **RF-3** | Estornar lançamento | `POST /api/v1/lancamentos/{id}/estornos` com `Idempotency-Key`. Cria **novo lançamento** de tipo oposto e mesmo valor, datado no dia do estorno, referenciando `estornoDe`. O original permanece inalterado. Segundo estorno do mesmo original → `409`; tentativa de estornar um estorno → `422`. |
| **RF-4** | Publicação via Outbox | Na mesma transação SQL do lançamento/estorno, grava o evento em `outbox_event`. Worker lê pendentes em lotes com `FOR UPDATE SKIP LOCKED`, publica em `cashflow.lancamentos.v1` (`acks=all`, chave `comercianteId`) e marca `publicado_em` (entrega *at-least-once*). |
| **RF-5** | Consumo idempotente e DLT | Consumidor valida contrato (`credito`/`debito`), deduplica `eventId` em `evento_processado` e atualiza `consolidado_diario` na mesma transação (incluindo propagação de chegadas tardias para dias subsequentes já abertos). Falha persistente: 1 + 3 tentativas (1 s, 2 s, 4 s) e envio para `cashflow.lancamentos.v1.DLT`. |
| **RF-6** | Consultar consolidado | `GET /api/v1/consolidado/{data}` retorna `{ "comercianteId", "data", "saldoDia", "saldoAnterior", "saldoAcumulado" }` a partir da projeção O(1), sem comunicação com Lançamentos. Dia sem movimento retorna `saldoDia = 0` carregando o acumulado do último dia anterior consolidado. |
| **RF-7** | Autenticação e autorização | Suporte configurável a OIDC/JWKS (`Auth:Authority`, padrão do Cognito no alvo) e chave simétrica local em desenvolvimento. Escopos por operação: `lancamentos.write`, `lancamentos.read` e `consolidado.read`. Sem token válido → `401`; sem escopo → `403`. |
| **RF-8** | Saúde do serviço | Endpoints `/health/live` (processo ativo) e `/health/ready` (conectividade verificada com o banco do módulo ativo no deploy, sem vazar detalhes internos de infraestrutura). |
| **RF-9** | Observabilidade | Logs estruturados em JSON com `request_id`, `correlation_id` e `trace_id`; métricas Prometheus/OpenTelemetry para tráfego HTTP, idade do outbox, lag por partição, DLT e resultado de negócio. |
| **RF-10** | Execução local autônoma | `./start.sh` ou `docker compose up -d --build` sobe toda a infraestrutura local, aplica migrações SQL e disponibiliza as APIs sem depender de conta AWS. |
| **RF-11** | Testes automatizados | Suíte cobrindo regras de domínio, integração real (PostgreSQL + Kafka via Testcontainers), isolamento de queda, carga de 50 req/s e conformidade arquitetural (`ArchTests`), rastreada aos critérios de aceite por `[Trait("Criterio", "ACx")]`. |
| **RF-12** | Governança documental | Repositório contendo arquitetura de negócio (`docs/negocio/`), arquitetura-alvo e diagramas C4/AWS (`docs/arquitetura/`), ADRs (`docs/arquitetura/adr/`) e diferenciais. |

## 5. Requisitos não funcionais

Os requisitos marcados **`(enunciado)`** são mandatórios do desafio; os marcados **`(proposta)`** são metas de arquitetura propostas para validação produtiva no ambiente AWS.

| ID | Requisito | Métrica | Meta | Verificação |
|---|---|---|---|---|
| **RNF-1** | Isolamento de falha entre serviços `(enunciado)` | Lançamentos aceitos com o Consolidado fora do ar | 100% dos lançamentos válidos aceitos | Teste E2E derrubando o Consolidado e validando escrita + convergência posterior |
| **RNF-2** | Vazão de pico no Consolidado `(enunciado)` | Requisições/s e perda máxima | 50 req/s com ≥ 95% de sucesso (perda ≤ 5%) | Teste de integração de carga e ensaio k6 (`./start.sh load`: 100% sucesso, p95 = 2,49 ms) |
| **RNF-3** | Latência HTTP `(proposta)` | p95 por endpoint | `POST /lancamentos` ≤ 300 ms; `GET /consolidado` ≤ 200 ms | Threshold automatizado no script k6 e alarmes Prometheus |
| **RNF-4** | Disponibilidade mensal `(proposta)` | SLO de uptime | 99,9% Lançamentos; 99,5% Consolidado | Desenho Multi-AZ em ECS Fargate, RDS e MSK + políticas de burn rate em `observability/slos/` |
| **RNF-5** | Recuperação de desastre `(proposta)` | RPO e RTO | RPO ≤ 5 min; RTO ≤ 30 min | RDS Multi-AZ com backups contínuos e retenção de 30 dias no MSK |
| **RNF-6** | Consistência financeira | Movimentos perdidos / duplicados | 0 perdidos e 0 somados em duplicidade | Testes de idempotência HTTP, outbox atômico e deduplicação no consumidor |
| **RNF-7** | Segurança e privacidade | Controles verificáveis | TLS, WAF com rate limit, validação JWKS, segredos em Secrets Manager/KMS e pseudonimização (`comerciante_hash`) nos logs | Revisão de segurança ([`seguranca-integracao.md`](../arquitetura/seguranca-integracao.md)) e testes de autenticação/escopo |
| **RNF-8** | Escalabilidade horizontal `(proposta)` | Escala sem alteração de contrato | Múltiplas tasks Fargate concorrentes | `FOR UPDATE SKIP LOCKED` no outbox e particionamento Kafka por `comercianteId` |

## 6. Decisões-chave de arquitetura e implementação

- **Decomposição orientada a eventos ([ADR-0001](../arquitetura/adr/0001-dois-servicos-outbox-projecao.md)):** Transactional Outbox na escrita + projeção materializada na leitura isolam falhas e permitem escalar leitura e escrita de forma independente.
- **Kafka em modo KRaft vs. SQS FIFO ([ADR-0002](../arquitetura/adr/0002-kafka-kraft-barramento.md) e [Custos](../arquitetura/custos.md)):** Kafka preserva ordenação por `comercianteId`, retenção para reconstrução (replay) da projeção e lag observável; o custo adicional do MSK (~US$ 457/mês) e a alternativa pragmática via SQS FIFO (−US$ 456/mês caso se abra mão de replay nativo) estão explicitamente quantificados.
- **PostgreSQL com isolamento lógico ([ADR-0003](../arquitetura/adr/0003-postgresql-bancos-logicos.md)):** Dois bancos lógicos (`cashflow` e `cashflow_consolidado`) com credenciais independentes na mesma instância RDS Multi-AZ equilibram governança de dados e custo inicial, mantendo a separação física de instâncias como evolução mapeada.
- **Stack .NET 10 LTS ([ADR-0006](../arquitetura/adr/0006-stack-dotnet-10.md)):** ASP.NET Core 10, `Npgsql 10.0.3`, `Dapper 2.1.89` (SQL explícito para `SKIP LOCKED` e upserts atômicos) e `Confluent.Kafka 2.16.0`, evitando dependências com licenciamento comercial restritivo (como MassTransit v9).
- **Contrato canônico do evento:** Envelope JSON versionado publicado em `cashflow.lancamentos.v1` (chave `comercianteId`):

```json
{
  "eventId": "uuid",
  "eventType": "lancamento.registrado",
  "occurredAt": "2026-11-18T12:00:00Z",
  "version": 1,
  "payload": {
    "lancamentoId": "uuid",
    "comercianteId": "uuid",
    "tipo": "debito",
    "valor": 100.00,
    "data": "2026-11-18",
    "estornoDe": "uuid-opcional"
  }
}
```

## 7. Estratégia de testes

Os testes validam **comportamento observável nas fronteiras** (respostas HTTP, estado transacional no PostgreSQL real, mensagens publicadas/desviadas no Kafka real via Testcontainers e regras estruturais via NetArchTest):

- **Lançamentos:** criação, validações de domínio, idempotência (`201`, replay idêntico, `422` payload divergente, `409` concorrência), estorno único, bloqueio entre comerciantes e validação OIDC/JWKS.
- **Consumidor e Consolidado:** deduplicação de entrega repetida, propagação de chegadas tardias para dias subsequentes, envio à DLT após esgotar retentativas e consulta em dias sem movimento.
- **Resiliência e Carga:** disponibilidade de escrita com o Consolidado desligado (`AC8`) e sustentação de 50 req/s com ≥ 95% de sucesso (`AC9`).

## 8. Governança de dependências (SCA)

Todas as dependências de produção utilizam licenças permissivas de código aberto (MIT / Apache-2.0 / BSD), sem componentes comerciais ou runtimes fora de janela de suporte LTS:

| Pacote | Versão | Licença | Papel |
|---|---|---|---|
| `Microsoft.AspNetCore.OpenApi` / Runtime `.NET` | `10.0.x` (LTS) | MIT | Host HTTP, autenticação JWT/OIDC e geração nativa de OpenAPI |
| `Npgsql` + `Dapper` | `10.0.3` / `2.1.89` | PostgreSQL / Apache-2.0 | Driver PostgreSQL com pools dedicados e mapeamento SQL explícito |
| `Confluent.Kafka` | `2.16.0` | Apache-2.0 | Producer (`acks=all`) e Consumer com controle manual de offset |
| `OpenTelemetry.*` + `Serilog.*` | `1.11+` / `8.x` | Apache-2.0 | Métricas Prometheus/OTel e logs estruturados JSON |
| `Scalar.AspNetCore` / `Spectre.Console` | `2.16.16` / `0.50+` | MIT | Explorador OpenAPI em desenvolvimento e cliente CLI opcional de demonstração |

## 9. Escopo e fronteiras declaradas

- **Núcleo obrigatório do MVP:** APIs REST dos dois serviços, persistência isolada, Outbox + Kafka + DLT, autenticação/escopos, testes automatizados e documentação completa de arquitetura.
- **Extensões opcionais de demonstração (incluídas para inspeção executiva/técnica, sem alterar o núcleo):** cliente web BFF em Blazor Server ([ADR-0010](../arquitetura/adr/0010-frontend-blazor-bff.md)), cliente de terminal interativo e orquestrador `./start.sh` ([ADR-0011](../arquitetura/adr/0011-superficie-de-demonstracao.md)).
- **Fora de escopo do MVP:** provisionamento real na AWS (entregue como arquitetura-alvo e estimativa de custos); ERP contábil/fiscal completo (impostos, notas fiscais, conciliação bancária automática); lançamentos retroativos escolhidos pelo cliente ([ADR-0005](../arquitetura/adr/0005-projecao-consolidado.md)); operação multi-região ativa-ativa.

## 10. Critérios de aceitação verificáveis

- **[AC1]** Lançamento válido com `Idempotency-Key` retorna `201` e reflete no consolidado do dia.
- **[AC2]** Reenvio com mesma `Idempotency-Key` e mesmo corpo retorna a resposta original sem duplicar registro.
- **[AC3]** Reuso de `Idempotency-Key` com corpo diferente retorna `422`.
- **[AC4]** Estorno cria contra-lançamento de tipo oposto mantendo o lançamento original inalterado.
- **[AC5]** Segundo estorno do mesmo original retorna `409`; estornar um estorno retorna `422`.
- **[AC6]** Entrega duplicada do mesmo evento no broker soma o valor uma única vez no consolidado.
- **[AC7]** Falha persistente no consumo percorre as retentativas configuradas e encaminha o evento à DLT.
- **[AC8]** Com o Serviço de Consolidado parado, o Serviço de Lançamentos continua aceitando requisições normalmente.
- **[AC9]** Sob carga de 50 req/s no Consolidado, a taxa de sucesso é ≥ 95%.
- **[AC10]** Consulta do consolidado retorna `saldoDia`, `saldoAnterior` e `saldoAcumulado` corretos por comerciante e data.
- **[AC11]** Requisição sem JWT válido retorna `401`; sem o escopo exigido pela rota retorna `403`.
- **[AC12]** Ambiente local sobe de forma reprodutível a partir do README e executa o fluxo ponta a ponta.
- **[AC13]** Requisição concorrente com mesma `Idempotency-Key` ainda em processamento retorna `409`.

---

**Histórico de versões**

| Versão | Data | Autor | Mudança |
|---|---|---|---|
| 1.0 | 2026-11-18 | J Henrique Costa | Estruturação inicial dos requisitos funcionais, não funcionais e critérios de aceite |
| 1.1 | 2026-11-18 | J Henrique Costa | Alinhamento a .NET 10 LTS e semântica HTTP `422`/`409` de idempotência ([ADR-0004](../arquitetura/adr/0004-idempotencia-e-estorno.md)) |
| 1.2 | 2026-11-18 | J Henrique Costa | Fixação do dia de negócio no servidor em `America/Sao_Paulo` ([ADR-0005](../arquitetura/adr/0005-projecao-consolidado.md)) |
| 1.3 | 2026-11-18 | J Henrique Costa | Detalhamento da reserva de chave de idempotência em duas fases |
| 1.4 | 2026-11-30 | J Henrique Costa | Alinhamento explícito às capacidades de negócio L1/L2 (`CAP-1` a `CAP-4`), inventário SCA real e separação entre núcleo MVP e clientes opcionais |
