# Capacidades de negócio — fluxo de caixa do comerciante

O negócio modelado é a operação financeira diária do comerciante/varejista. Todas as capacidades abaixo descrevem **o que o negócio realiza**, sem acoplamento a protocolos, provedores de nuvem ou mecanismos de infraestrutura.

- **Domínio central do MVP:** `CAP-3` (Tesouraria e gestão de fluxo de caixa diário) e `CAP-4.2` (Auditoria e rastreabilidade histórica).
- **Domínios de fronteira:** `CAP-1` (Vendas e recebimentos), `CAP-2` (Compras e desembolsos) e `CAP-4.1` (Conciliação de fechamento).

| ID | Capacidade | Fonte | Estado |
|---|---|---|---|
| CAP-1 | Vendas e recebimentos comerciais | contexto varejista do enunciado (originação de créditos no caixa); confirmado por J Henrique Costa | confirmada |
| CAP-1.1 | Faturamento de vendas em loja e canais digitais | contexto varejista — sistemas PDV/ERP integradores de entrada | confirmada |
| CAP-1.2 | Liquidação de recebíveis e meios de pagamento | contexto varejista — liquidação de adquirentes, Pix e vouchers no caixa | confirmada |
| CAP-2 | Compras e desembolsos operacionais | contexto varejista do enunciado (originação de débitos no caixa); confirmado por J Henrique Costa | confirmada |
| CAP-2.1 | Liquidação de fornecedores e obrigações operacionais | contexto varejista — contas a pagar e obrigações recorrentes | confirmada |
| CAP-2.2 | Gestão de despesas operacionais de loja e sangrias | contexto varejista — saídas cotidianas da operação comercial | confirmada |
| CAP-3 | Tesouraria e gestão de fluxo de caixa diário | enunciado do desafio — Descritivo da Solução e Requisitos de negócio | confirmada |
| CAP-3.1 | Escrituração imutável de movimentos de caixa (débito e crédito) | enunciado do desafio — Serviço de controle de lançamentos; PRD RF-1 e RF-2 | confirmada |
| CAP-3.2 | Retificação auditável de movimentos por estorno | PRD RF-3 e ADR-0004 (correção financeira sem edição do lançamento original) | confirmada |
| CAP-3.3 | Apuração contínua da posição diária de caixa | enunciado do desafio — Serviço do consolidado diário; PRD RF-5 e ADR-0005 | confirmada |
| CAP-3.4 | Visibilidade executiva e operacional de saldos (dia, abertura e acumulado) | enunciado do desafio — Relatório de saldo diário consolidado (RNF-2); PRD RF-6 | confirmada |
| CAP-3.5 | Segregação patrimonial e alçadas operacionais por comerciante | PRD RF-1, RF-6 e RF-7 (isolamento de caixa por comerciante e perfis de operação vs consulta) | confirmada |
| CAP-4 | Controladoria e governança financeira | contexto corporativo do comerciante e Arquitetura de Transição | confirmada |
| CAP-4.1 | Conciliação diária de fechamento de caixa | Arquitetura de Transição (confronto entre livro-caixa, extratos e ERP legado) | confirmada |
| CAP-4.2 | Auditoria e rastreabilidade histórica de movimentações | PRD RF-3, RF-4 e RF-9 (trilha imutável entre fato gerador, estorno e saldo apurado) | confirmada |
