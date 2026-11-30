# Task 0022-vitrine-arquiteto-solucoes — Reestruturação para vitrine de Arquitetura de Soluções: L1/L2 de negócio, C4 visual, governança de ADRs e curadoria editorial

tipo: docs
branch: docs/0022-vitrine-arquiteto-solucoes
estado: em andamento
worktree: .claude/worktrees/docs-0022-vitrine-arquiteto-solucoes
responsavel: jhenriquecosta@hotmail.com
next_skill: ultron-coder
issue: #53

## Critérios de aceitação

- [ ] Domínios funcionais e capacidades de negócio (L1/L2) do contexto do comerciante/varejista modelados de forma agnóstica à tecnologia em `docs/negocio/` (e alinhados no blueprint, passando em `business_lint.py`), com mapa visual em Draw.io
- [ ] Diagramas C4 (Nível 1 Contexto, Nível 2 Containers e Nível 3 Componentes) e Arquitetura-Alvo AWS gerados em Draw.io (`.drawio` editáveis + `.drawio.png` reparados e verificados visualmente) em `docs/arquitetura/diagramas/`, removendo `Arquietura-solucao-v2.png` com menção incorreta a `JDBC`
- [ ] ADRs reorganizados em `docs/arquitetura/adr/` com índice de governança e todos os links cruzados atualizados
- [ ] Higienização editorial completa: remoção de carimbos `Autor: ULTRON` / `Gerado por ULTRON` e de resíduos de estágios intermediários em `docs/requisitos/requisitos.md`, `docs/arquitetura/`, `CLAUDE.md` e ADRs
- [ ] `README.md` reestruturado com Síntese Executiva, Visão de Negócio L1/L2, Matriz de Adequação de Escopo (Núcleo MVP vs. Extensões de Demonstração), Diagramas C4/AWS embutidos e Governança de Arquitetura
