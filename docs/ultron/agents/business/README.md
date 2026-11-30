# Arquitetura de negócio — fluxo de caixa do comerciante

Mapa de negócio da solução: domínios funcionais (L1), capacidades de negócio (L2), cadeia de valor, conceitos de informação, unidades responsáveis e sistemas realizadores. A visão executiva consolidada e a matriz de realização arquitetural estão em [`docs/negocio/README.md`](../../../negocio/README.md).

## Domínios funcionais (capacidades de nível 1)

| Domínio | O que o negócio faz | Capacidades de nível 2 | Papel no recorte |
|---|---|---|---|
| CAP-1 Vendas e recebimentos comerciais | Origina entradas financeiras a partir de vendas e liquidação de meios de pagamento | CAP-1.1 e CAP-1.2 | Fronteira a montante (integradores) |
| CAP-2 Compras e desembolsos operacionais | Origina saídas financeiras de fornecedores, obrigações e despesas de loja | CAP-2.1 e CAP-2.2 | Fronteira a montante (integradores / operação) |
| CAP-3 Tesouraria e gestão de fluxo de caixa diário | Escritura movimentos, retifica por estorno, apura e disponibiliza a posição diária por comerciante | CAP-3.1 a CAP-3.5 | **Domínio central realizado pelo MVP** |
| CAP-4 Controladoria e governança financeira | Concilia o fechamento diário e preserva trilha histórica auditável | CAP-4.1 e CAP-4.2 | Consumidor a jusante / governança |

## Cadeia de valor

**VS-1 Ciclo diário de caixa do comerciante:** originar fato financeiro → escriturar movimento → retificar divergência por estorno → apurar posição diária → consultar posição consolidada → conciliar fechamento.

## Arquivos

| Arquivo | Conteúdo |
|---|---|
| `capabilities.md` | Capacidades de negócio (L1/L2) agnósticas à tecnologia, com ID estável, fonte e estado |
| `value-streams.md` | Estágios da cadeia de valor e as capacidades que os sustentam |
| `information.md` | Conceitos de informação do domínio e as capacidades que os criam ou consomem |
| `organization.md` | Unidade de negócio responsável por cada capacidade confirmada |
| `systems.md` | Sistemas que realizam as capacidades de negócio |
