# Governança de Arquitetura — Architecture Decision Records (ADRs)

**Autor:** J Henrique Costa

Este diretório centraliza o registro formal de decisões arquiteturais (**ADRs**) da solução de **Fluxo de Caixa Diário**. Cada registro documenta o contexto de negócio e técnico, a decisão adotada, as alternativas avaliadas com seus motivos de descarte e os trade-offs assumidos conscientemente.

---

## Índice Executivo por Dimensão Arquitetural

### 1. Decomposição, Consistência e Modelo de Dados

| ADR | Título | Status | Decisão central e trade-off assumido |
|---|---|---|---|
| [ADR-0001](0001-dois-servicos-outbox-projecao.md) | Dois serviços com Outbox Transacional e Projeção de Leitura | `accepted` | Separa escrita (**Lançamentos**) e leitura (**Consolidado**) via eventos assíncronos; garante disponibilidade de lançamentos com o Consolidado fora do ar (RNF-1) ao custo de consistência eventual na leitura. |
| [ADR-0002](0002-kafka-kraft-barramento.md) | Kafka 4 em modo KRaft como barramento de eventos | `accepted` | Adota Amazon MSK (Kafka 4 KRaft) particionado por `comercianteId` para assegurar ordenação, retenção para replay e visibilidade de lag; documenta SQS FIFO como alternativa de metade do custo quando replay não for exigido. |
| [ADR-0003](0003-postgresql-bancos-logicos.md) | PostgreSQL com dois bancos lógicos na mesma instância | `accepted` | Isola propriedade de dados e credenciais (`cashflow` vs `cashflow_consolidado`) contendo custo inicial de RDS Multi-AZ; explicita separação física de instâncias como gatilho de evolução. |
| [ADR-0004](0004-idempotencia-e-estorno.md) | Idempotência por chave e estorno como contra-lançamento | `accepted` | Reserva em duas fases do `Idempotency-Key` (`201`/replay, `422` payload divergente, `409` concorrência) e imutabilidade contábil absoluta (correção exclusivamente por contra-lançamento). |
| [ADR-0005](0005-projecao-consolidado.md) | Projeção do consolidado com saldo acumulado e dia do registro | `accepted` | Materializa `saldo_dia` e `saldo_acumulado` para leitura O(1) (RNF-2: ≥ 50 req/s), fixa o dia de negócio no servidor (`America/Sao_Paulo`) e propaga chegadas tardias de eventos aos dias subsequentes já abertos. |
| [ADR-0008](0008-event-sourcing-vs-ledger.md) | Event Sourcing versus Ledger Append-Only com Outbox | `accepted` | Rejeita Event Sourcing completo no MVP por ausência de máquina de estados complexa no agregado, mantendo CQRS + Ledger imutável + Outbox com gatilhos objetivos de evolução futura. |

### 2. Stack Tecnológica, Estrutura Modular e Padrões

| ADR | Título | Status | Decisão central e trade-off assumido |
|---|---|---|---|
| [ADR-0006](0006-stack-dotnet-10.md) | Stack .NET 10 LTS, Npgsql/Dapper e Outbox explícito | `accepted` | Adota .NET 10 LTS (vigente após fim de suporte do .NET 8/9 em nov/2026), SQL explícito via Dapper e Outbox sem dependência de frameworks com licença comercial (MassTransit v9). |
| [ADR-0007](0007-estrutura-camadas-lib-comum.md) | Separação em camadas e biblioteca comum | `superseded` | Primeira iteração estrutural por camadas técnicas; **substituída pelo [ADR-0009](0009-monolito-modular.md)**. |
| [ADR-0009](0009-monolito-modular.md) | Monólito Modular com isolamento físico no deploy | `accepted` | Organiza o código em módulos independentes verificados por `ArchTests` (`Lancamentos` e `Consolidado`) e implanta o mesmo host HTTP em processos isolados por configuração (`Modules:<X>:Enabled`). |
| [ADR-0012](0012-options-validados-e-estrategias-nos-pontos-de-variacao.md) | Options validados na subida e Strategy nos pontos de variação | `proposed` *(parcial)* | Aplica padrões apenas onde há variação real: **Strategy de validação JWT (OIDC/JWKS × chave local)** e **tipagem do contrato de lançamento** já implementados; Options na subida e Polly catalogados para evolução. |

### 3. Contratos de Integração e Clientes de Referência (Opcionais ao MVP)

| ADR | Título | Status | Decisão central e trade-off assumido |
|---|---|---|---|
| [ADR-0013](0013-superficie-openapi.md) | Superfície OpenAPI nativa com escopos formais por rota | `accepted` | Publica `/openapi/v1.json` por unidade de deploy com escopos OAuth2 derivados diretamente das políticas de autorização dos endpoints e UI Scalar restrita a desenvolvimento. |
| [ADR-0010](0010-frontend-blazor-bff.md) | Frontend Blazor Server como BFF (cliente de demonstração) | `accepted` | Implementa cliente web opcional sobre a API pública mantendo o JWT exclusivamente no servidor (cookie `HttpOnly`), demonstrando segregação de perfis (`operador` vs `consulta`). |
| [ADR-0011](0011-superficie-de-demonstracao.md) | Superfície de demonstração unificada (`start.sh` e Terminal) | `accepted` | Provê automação executável em um comando (`./start.sh`) e cliente CLI para inspeção ao vivo do fluxo ponta a ponta, resiliência e métricas durante avaliações técnicas. |
