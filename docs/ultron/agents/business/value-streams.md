# Cadeias de valor

A cadeia de valor descreve o percurso de ponta a ponta na operação do comerciante: da originação comercial/operacional do movimento financeiro até a consulta de posição e conciliação do fechamento diário.

## VS-1 — Ciclo diário de caixa do comerciante

| ID | Estágio | Capacidades | Fonte | Estado |
|---|---|---|---|---|
| VS-1.1 | Originar fato financeiro comercial ou operacional | CAP-1.1, CAP-1.2, CAP-2.1, CAP-2.2 | contexto varejista do comerciante | confirmada |
| VS-1.2 | Escriturar movimento no livro-caixa | CAP-3.1, CAP-3.5, CAP-4.2 | enunciado do desafio; PRD RF-1 e RF-2 | confirmada |
| VS-1.3 | Retificar divergência por estorno | CAP-3.2, CAP-3.5, CAP-4.2 | PRD RF-3; ADR-0004 | confirmada |
| VS-1.4 | Apurar posição diária de caixa | CAP-3.3, CAP-4.2 | enunciado do desafio; PRD RF-5; ADR-0005 | confirmada |
| VS-1.5 | Consultar posição consolidada para decisão | CAP-3.4, CAP-3.5 | enunciado do desafio (RNF-2); PRD RF-6 | confirmada |
| VS-1.6 | Conciliar fechamento diário | CAP-4.1, CAP-4.2 | Arquitetura de Transição | confirmada |
