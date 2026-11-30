# Cashflow.Testing

> Infraestrutura compartilhada dos testes de integração e E2E — não é projeto de teste.

- **`LancamentosApiFactory` / `ConsolidadoApiFactory`**: sobem cada serviço autônomo em processo (`WebApplicationFactory`). Com `kafkaBootstrap`, o worker embutido (publicador do outbox ou consumidor) roda junto.
- **`PostgresFixture` / `KafkaFixture`**: PostgreSQL 17 e Kafka 4 (KRaft) em Testcontainers, um por assembly.
- **`TestTokens` / `EmissorOidcFalso`**: as duas estratégias de JWT (ADR-0012) — chave local e OIDC/JWKS.
- **`ClienteHttp`**: atalhos para autenticar e esperar a projeção eventual do consolidado.
