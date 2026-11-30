# Arquitetura da Solução — Modelo C4 e Arquitetura-Alvo AWS

**Autor:** J Henrique Costa · **Governança relacionada:** [Arquitetura de Negócio (L1/L2)](../negocio/README.md) · [Requisitos (PRD)](../requisitos/requisitos.md) · [ADRs 0001–0013](adr/README.md)

Este documento apresenta o desenho completo da solução de **Fluxo de Caixa Diário** em múltiplos níveis de abstração (**Modelo C4 — Níveis 1, 2 e 3**) e a **Arquitetura-Alvo na AWS**, demonstrando como o desacoplamento orientado a eventos atende simultaneamente ao isolamento de falhas na escrita (**RNF-1**) e à escala de leitura no consolidado diário (**RNF-2: 50 req/s com perda ≤ 5%**).

> Todos os diagramas abaixo possuem arquivos-fonte editáveis em **Draw.io** versionados em [`docs/arquitetura/diagramas/`](diagramas/) (`c4-modelo-completo.drawio` e `arquitetura-alvo-aws.drawio`), além de imagens `.drawio.png` com XML embutido.

---

## 1. C4 Nível 1 — Contexto do Sistema

Posiciona o **Sistema de Fluxo de Caixa Diário** (`CAP-3`) perante seus atores humanos (Operador Financeiro e Gestor/Analista), os sistemas emissores de entradas e saídas na fronteira (`CAP-1` PDV/Adquirência e `CAP-2` Contas a Pagar/ERP), o consumidor contábil a jusante (`CAP-4.1` ERP Contábil/Conciliação) e os serviços corporativos transversais de identidade e observabilidade.

![C4 Nível 1 — Diagrama de Contexto do Sistema](diagramas/c4-contexto.drawio.png)

**Decisões visíveis no nível de contexto:**
- **Autenticação delegada ao IdP corporativo (OIDC/OAuth 2.0):** pessoas autenticam via *Authorization Code + PKCE* e integradores via *Client Credentials*; nenhum sistema externo envia `comercianteId` no corpo — o isolamento patrimonial vem exclusivamente do token assinado.
- **Fronteira clara de domínio:** faturamento comercial, adquirência e conciliação contábil permanecem nos sistemas especialistas; o sistema centraliza com autoridade a escrituração imutável do caixa e a posição diária consolidada.

---

## 2. C4 Nível 2 — Containers (Unidades de Execução e Dados)

Detalha as unidades implantáveis independentes, os bancos de dados lógicos e o barramento de eventos que materializam o isolamento de falhas entre escrita e leitura.

![C4 Nível 2 — Diagrama de Containers](diagramas/c4-containers.drawio.png)

**Por que esta topologia resolve as forças em tensão do negócio:**
- **Falha isolada por construção ([ADR-0001](adr/0001-dois-servicos-outbox-projecao.md)):** a **API de Lançamentos** nunca realiza chamada síncrona à **API de Consolidado Diário**. Se o Consolidado cair ou reiniciar, os lançamentos seguem sendo gravados com confirmação transacional imediata (`201 Created`).
- **Escala assimétrica ([ADR-0005](adr/0005-projecao-consolidado.md)):** a **API de Consolidado** responde consultas de pico (50 req/s) com um único `SELECT` indexado por `(comerciante_id, data)` sobre `consolidado_diario` — complexidade **O(1)**, sem *joins* nem somatórios em tempo de leitura.
- **Cliente Web BFF opcional ([ADR-0010](adr/0010-frontend-blazor-bff.md)):** demarcado com linha tracejada por ser uma superfície complementar de demonstração construída estritamente sobre o contrato HTTP público das APIs.

---

## 3. C4 Nível 3 — Componentes (Arquitetura Interna dos Módulos)

Expõe a estrutura interna dos módulos `Cashflow.Modules.Lancamentos` e `Cashflow.Modules.Consolidado` sob Clean/Hexagonal Architecture ([ADR-0009](adr/0009-monolito-modular.md)), cujas regras de dependência são verificadas automaticamente por **21 testes de arquitetura (`Cashflow.ArchTests`)**.

![C4 Nível 3 — Diagrama de Componentes](diagramas/c4-componentes.drawio.png)

**Invariantes estruturais garantidos pelos componentes:**
- **Mediação uniforme via `Dispatcher`:** endpoints HTTP, workers de fundo e consumidores Kafka nunca dependem de handlers concretos; despacham comandos/consultas (`ICommand`/`IQuery`) atravessando os decorators transversais `[AuditLog]` e `[DatabaseRetry]`.
- **Contrato desacoplado (`Cashflow.Contracts`):** os dois módulos compartilham apenas o schema imutável do evento (`CashflowEvent<LancamentoEventPayload>` e `TiposDeLancamento`), sem qualquer referência cruzada entre os assemblies de domínio/repositório.
- **Proteção contra eventos inválidos:** `MovimentoDoDia` rejeita qualquer tipo fora do contrato na construção, forçando o `KafkaReceiver` a desviar mensagens corrompidas para a `.DLT` após `1 + 3` tentativas em vez de contaminar o saldo em silêncio.

---

## 4. Arquitetura-Alvo na AWS

Mapeia os containers da solução na infraestrutura gerenciada da AWS (`us-east-1`), distribuída em múltiplas zonas de disponibilidade (**Multi-AZ**).

![Arquitetura-Alvo na AWS](diagramas/arquitetura-alvo-aws.drawio.png)

| Camada | Serviço AWS | Papel arquitetural |
|---|---|---|
| **Borda e DNS** | Amazon Route 53 + AWS WAF + ALB | Resolução DNS, terminação TLS 1.3 (ACM), regras gerenciadas OWASP, *rate limiting* por cliente (`429`) e *health checks* (`/health/ready`). |
| **Identidade** | Amazon Cognito | User Pool OIDC (*Auth Code + PKCE* para humanos e *Client Credentials* para ERPs/PDVs); validação stateless nas APIs via **JWKS** (`Auth:Authority`). |
| **Computação** | Amazon ECS on Fargate | Tasks em sub-redes privadas em ≥ 2 AZs (mínimo 2 tasks por serviço), escaláveis horizontalmente sem estado local, com pools Npgsql dedicados. |
| **Mensageria** | Amazon MSK (Kafka 4 · KRaft) | Cluster em 3 AZs (`RF=3`, `min.insync.replicas=2`), tópico `cashflow.lancamentos.v1` particionado por `comercianteId` + `.DLT` com retenção de 30 dias ([ADR-0002](adr/0002-kafka-kraft-barramento.md)). |
| **Persistência** | Amazon RDS for PostgreSQL Multi-AZ | Instância Multi-AZ com dois bancos lógicos (`cashflow` e `cashflow_consolidado`) e credenciais segregadas por serviço ([ADR-0003](adr/0003-postgresql-bancos-logicos.md)). |
| **Segurança e Rede** | Secrets Manager + KMS + NAT/Endpoints | Rotação e leitura de credenciais via *IAM Task Role* (zero segredo em imagem/código), criptografia em repouso e saída privada controlada. |
| **Observabilidade** | Amazon CloudWatch | Ingestão de logs JSON correlacionados, métricas OpenTelemetry e alarmes acionáveis para *Outbox Age*, *Consumer Lag*, *DLT > 0* e *HTTP 5xx* ([Observabilidade](observabilidade.md)). |

> **Trade-off explícito de banco de dados ([ADR-0003](adr/0003-postgresql-bancos-logicos.md)):** no estágio inicial de MVP, os dois bancos lógicos residem na mesma instância RDS Multi-AZ (~US$ 269/mês), atendendo ao RNF-1 na camada de aplicação sem dobrar o custo fixo de banco. Caso o apetite de risco passe a exigir isolamento físico também contra falha catastrófica da instância gerenciada, a promoção para duas instâncias RDS exige apenas reconfiguração de *connection string* (+US$ 269/mês documentados em [`custos.md`](custos.md)).

---

## 5. Modelo de consistência ponta a ponta

1. **Escrita atômica:** lançamento, chave de idempotência e registro em `outbox_event` são comitados em uma única transação Npgsql; qualquer falha reverte os três.
2. **Publicação resiliente (*at-least-once*):** o publicador drena `outbox_event` com `FOR UPDATE SKIP LOCKED` (seguro para múltiplas réplicas), publica no Kafka com `acks=all` e registra `publicado_em`.
3. **Consumo idempotente e chegada tardia:** o consumidor insere `event_id` em `evento_processado` (`ON CONFLICT DO NOTHING`), atualiza `consolidado_diario` e propaga o efeito ao `saldo_acumulado` de dias posteriores eventualmente já abertos (ex.: virada de meia-noite ou reprocessamento de DLT), tudo na mesma transação SQL ([ADR-0005](adr/0005-projecao-consolidado.md)).
4. **Leitura O(1):** `saldoAnterior` é derivado algebricamente de `saldoAcumulado - saldoDia`, eliminando varreduras históricas.

---

## 6. Mapeamento Alvo AWS ↔ Execução Local (`compose.yaml`)

| Capacidade de Plataforma | Ambiente Alvo (AWS — Desenho) | Ambiente Local (`compose.yaml` — Executável) |
|---|---|---|
| Computação dos serviços | ECS Fargate (tasks isoladas por serviço) | Containers `lancamentos-api`, `consolidado-api` e `background-server` |
| Banco de dados | RDS PostgreSQL Multi-AZ (2 DBs lógicos) | PostgreSQL 17 (`infra/postgres/init.sql` criando os 2 DBs e usuários) |
| Streaming de eventos | Amazon MSK (Kafka 4 KRaft) | Apache Kafka 4.0 em modo KRaft nativo (sem ZooKeeper) |
| Identidade OIDC / JWT | Amazon Cognito + validação JWKS | Estratégia JWKS pronta (provada em teste com IdP OIDC simulado) + emissor local de desenvolvimento |
| Logs, Métricas e Alarmes | CloudWatch Logs, Metrics, Alarms & Dashboards | Elasticsearch + Kibana + Prometheus (regras de alerta ativas) + Grafana (*Golden Signals*) |
