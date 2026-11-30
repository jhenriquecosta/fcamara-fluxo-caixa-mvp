# Arquitetura de Negócio — Fluxo de Caixa Diário do Comerciante

**Autor:** J Henrique Costa · **Papel:** Arquitetura de Soluções

Este documento posiciona a solução de **Fluxo de Caixa Diário** dentro da arquitetura corporativa de um comerciante/varejista: quais **domínios funcionais (L1)** e **capacidades de negócio (L2)** compõem o ecossistema financeiro da operação, qual fatia da **cadeia de valor** é atendida por este MVP, quais domínios permanecem na fronteira de integração e como as exigências do negócio determinam a decomposição em contextos delimitados independentes.

> **Princípio de modelagem:** capacidades de negócio descrevem **o que a organização faz para gerar ou proteger valor**, de forma **agnóstica à tecnologia**. Mecanismos de engenharia e nuvem (mensageria, autenticação OIDC, WAF, observabilidade) não são capacidades de negócio — entram ao final na **Matriz de Realização Arquitetural** como habilitadores técnicos de plataforma.

![Mapa de Domínios Funcionais e Capacidades de Negócio (L1/L2)](../arquitetura/diagramas/mapa-capacidades-negocio.drawio.png)

*(Fonte editável em Draw.io: [`docs/arquitetura/diagramas/mapa-capacidades-negocio.drawio`](../arquitetura/diagramas/mapa-capacidades-negocio.drawio))*

---

## 1. Contexto empresarial e problema de negócio

Na operação diária de varejo, o caixa do comerciante recebe continuamente entradas (vendas em balcão/PDV, liquidações de cartões/Pix) e saídas (pagamentos a fornecedores, despesas operacionais, sangrias). Dois momentos distintos do negócio convivem sob regimes operacionais opostos:

1. **A captura do fato financeiro na ponta (operação crítica e contínua):** cada venda ou pagamento precisa ser escriturado imediatamente, uma única vez, sem duplicidade em caso de instabilidade de rede e sem jamais apagar o histórico contábil quando ocorre um erro operacional (toda correção exige **estorno por contra-lançamento**). Parar a escrituração significa parar ou deixar às cegas a operação comercial.
2. **A apuração e consulta da posição consolidada (leitura intensiva em janelas de pico):** gestores de loja, tesouraria e sistemas financeiros consultam repetidamente o saldo consolidado do dia (em picos de fechamento/conferência, **50 consultas/segundo** com tolerância máxima de 5% de perda).

**Consequência estratégica para a arquitetura:** embora pertençam ao mesmo macrodomínio de **Tesouraria e Fluxo de Caixa**, a capacidade de **escriturar movimentos** e a capacidade de **apurar/expor a posição diária** possuem perfis de criticidade, disponibilidade e escala incompatíveis para residir num mesmo processo síncrono. Uma indisponibilidade ou sobrecarga no relatório consolidado **nunca pode bloquear o registro de lançamentos**.

---

## 2. Mapa de Domínios Funcionais (L1) e Capacidades de Negócio (L2)

O recorte destaca o **domínio central atendido pelo MVP (`CAP-3`)** e explicita os domínios vizinhos que atuam como **sistemas integradores a montante (`CAP-1`, `CAP-2`)** ou **consumidores a jusante (`CAP-4`)**.

| Nível 1 — Domínio Funcional | Nível 2 — Capacidade de Negócio | Papel no negócio | Escopo na solução |
|---|---|---|---|
| **CAP-1 · Vendas e Recebimentos Comerciais** | **CAP-1.1** Faturamento de vendas (PDV e canais digitais) | Origina fatos geradores de entrada de caixa a partir da operação comercial | **Fronteira (integrador externo)** — envia créditos via API |
| | **CAP-1.2** Liquidação de recebíveis e meios de pagamento | Converte transações de cartões, Pix e vouchers em entradas efetivas no caixa | **Fronteira (integrador externo)** — envia créditos via API |
| **CAP-2 · Compras e Desembolsos Operacionais** | **CAP-2.1** Liquidação de fornecedores e obrigações | Executa pagamentos de mercadorias, serviços, tributos e encargos | **Fronteira (integrador externo)** — envia débitos via API |
| | **CAP-2.2** Despesas operacionais de loja e sangrias | Registra saídas cotidianas de caixa da unidade comercial | **Fronteira / Operação manual** — registra débitos |
| **CAP-3 · Tesouraria e Fluxo de Caixa Diário** *(Core Domain)* | **CAP-3.1** Escrituração imutável de movimentos de caixa | Registra entradas (créditos) e saídas (débitos) sem duplicidade, datadas no dia oficial da operação (`America/Sao_Paulo`) | **Escopo do MVP** — *Serviço de Lançamentos* |
| | **CAP-3.2** Retificação auditável por estorno | Corrige lançamentos indevidos mediante contra-lançamento de sinal oposto, preservando intacto o registro original | **Escopo do MVP** — *Serviço de Lançamentos* |
| | **CAP-3.3** Apuração contínua da posição diária de caixa | Deriva o saldo líquido do dia e a evolução acumulada a partir dos movimentos escriturados | **Escopo do MVP** — *Serviço de Consolidado Diário* |
| | **CAP-3.4** Visibilidade de saldos (dia, abertura e acumulado) | Disponibiliza o relatório de posição diária consolidada sob alta demanda de consulta | **Escopo do MVP** — *Serviço de Consolidado Diário* |
| | **CAP-3.5** Segregação patrimonial e alçadas por comerciante | Garante isolamento estrito do livro-caixa entre comerciantes e separa quem opera de quem apenas consulta | **Escopo do MVP** — *Transversal aos dois serviços* |
| **CAP-4 · Controladoria e Governança Financeira** | **CAP-4.1** Conciliação diária de fechamento | Confronta o saldo apurado no caixa com extratos bancários, adquirentes e ERP legado | **Consumidor / Evolução** — documentado na [Arquitetura de Transição](../arquitetura/transicao.md) |
| | **CAP-4.2** Auditoria e rastreabilidade histórica | Reconstitui a trilha completa entre cada movimento original, seu eventual estorno e seu reflexo no saldo diário | **Escopo do MVP** — ledger imutável + correlação ponta a ponta |

---

## 3. Cadeia de Valor — `VS-1: Ciclo Diário de Caixa do Comerciante`

A cadeia de valor conecta o evento comercial na ponta até a tomada de decisão financeira e conferência contábil:

| Estágio | Ator / Origem | O que entrega de valor | Capacidades L2 mobilizadas | Cobertura no MVP |
|---|---|---|---|---|
| **VS-1.1 · Originar fato financeiro** | PDV, ERP, Adquirente ou Operador | Venda liquidada ou pagamento efetuado pronto para escrituração | `CAP-1.1`, `CAP-1.2`, `CAP-2.1`, `CAP-2.2` | Sistemas externos / clientes da API |
| **VS-1.2 · Escriturar movimento** | Operador / Sistema Integrador | Movimento de crédito ou débito gravado uma única vez no livro-caixa do dia | `CAP-3.1`, `CAP-3.5`, `CAP-4.2` | **Atendido** (`POST /api/v1/lancamentos`) |
| **VS-1.3 · Retificar divergência** | Operador Financeiro | Erro operacional anulado por contra-lançamento sem perda da trilha histórica | `CAP-3.2`, `CAP-3.5`, `CAP-4.2` | **Atendido** (`POST /api/v1/lancamentos/{id}/estornos`) |
| **VS-1.4 · Apurar posição do dia** | Motor de Consolidação | Posição diária recalculada de forma assíncrona e resiliente a falhas | `CAP-3.3`, `CAP-4.2` | **Atendido** (projeção orientada a eventos) |
| **VS-1.5 · Consultar posição consolidada** | Comerciante / Gestor Financeiro | Saldo de abertura, movimento líquido do dia e saldo acumulado disponíveis imediatamente | `CAP-3.4`, `CAP-3.5` | **Atendido** (`GET /api/v1/consolidado/{data}`) |
| **VS-1.6 · Conciliar fechamento** | Controladoria / ERP Contábil | Validação do fechamento diário contra extratos e sistemas corporativos | `CAP-4.1`, `CAP-4.2` | **Fronteira / Transição** |

---

## 4. Conceitos Centrais de Informação (Linguagem Ubíqua)

| Conceito | Definição de negócio | Invariantes essenciais | Dono da verdade |
|---|---|---|---|
| **Comerciante** | Unidade empresarial ou estabelecimento dono do livro-caixa | Nenhum comerciante enxerga ou altera movimentos ou saldos de outro | Identidade corporativa (escopo do token) |
| **Lançamento** | Fato financeiro imutável de entrada (**crédito**) ou saída (**débito**) com valor estritamente positivo | Nunca é editado nem excluído (`UPDATE`/`DELETE` proibidos sobre fatos contábeis); pertence ao dia do registro em `America/Sao_Paulo` | **Serviço de Lançamentos** (`CAP-3.1`) |
| **Estorno** | Contra-lançamento vinculado a um lançamento anterior, com mesmo valor e natureza oposta | Um lançamento original admite no máximo um estorno; um estorno jamais pode ser estornado | **Serviço de Lançamentos** (`CAP-3.2`) |
| **Consolidado Diário** | Posição financeira do comerciante em uma data (`saldoAnterior`, `saldoDia`, `saldoAcumulado`) | Sempre derivado dos movimentos escriturados, nunca digitado manualmente; `saldoAcumulado = saldoAnterior + saldoDia` | **Serviço de Consolidado Diário** (`CAP-3.3`, `CAP-3.4`) |

---

## 5. Matriz de Realização Arquitetural (Negócio → Solução e Plataforma)

Esta matriz mostra como as capacidades de negócio **determinam** os blocos arquiteturais e onde entram os **habilitadores técnicos de plataforma** (sem misturá-los ao domínio do comerciante):

| Capacidades de Negócio | Contexto / Unidade de Deploy | Decisão Arquitetural Decorrente | Habilitadores Técnicos de Plataforma |
|---|---|---|---|
| `CAP-3.1` Escrituração imutável<br>`CAP-3.2` Retificação por estorno | **Serviço de Lançamentos** *(Escrita / Ledger)* | Isolado em deploy próprio ([ADR-0001](../arquitetura/adr/0001-dois-servicos-outbox-projecao.md)): aceita 100% dos lançamentos mesmo com o Consolidado fora do ar (RNF-1). Idempotência transacional e bloqueio concorrente ([ADR-0004](../arquitetura/adr/0004-idempotencia-e-estorno.md)). | PostgreSQL Multi-AZ (`lancamentos`), Transactional Outbox, Kafka/MSK (`acks=all`) |
| `CAP-3.3` Apuração contínua<br>`CAP-3.4` Visibilidade de saldos | **Serviço de Consolidado Diário** *(Projeção / Leitura)* | Projeção materializada O(1) desacoplada da escrita ([ADR-0005](../arquitetura/adr/0005-projecao-consolidado.md)): sustenta ≥ 50 req/s com p95 < 200 ms (medido localmente em **2,49 ms**, 0% de perda — RNF-2). | PostgreSQL Multi-AZ (`consolidado`), Consumidor idempotente com retry + DLT ([ADR-0002](../arquitetura/adr/0002-kafka-kraft-barramento.md)) |
| `CAP-3.5` Segregação patrimonial e alçadas | **Borda e Identidade Transversal** | `comercianteId` extraído exclusivamente do token assinado; escopos `lancamentos.write` e `consolidado.read` ([Segurança de Integração](../arquitetura/seguranca-integracao.md)). | Amazon Cognito (OIDC PKCE + Client Credentials), validação JWKS ([ADR-0012](../arquitetura/adr/0012-options-validados-e-estrategias-nos-pontos-de-variacao.md)), ALB + AWS WAF, Secrets Manager + KMS |
| `CAP-4.2` Auditoria e rastreabilidade | **Observabilidade e Governança Operacional** | Correlação ponta a ponta (`request_id`/`correlation_id`/`trace_id`) e métricas dos sinais vitais do desacoplamento (idade do outbox, lag do consumidor e DLT > 0). | OpenTelemetry, logs estruturados JSON, CloudWatch (alvo AWS) / Prometheus + Grafana + ELK (stack local) |
