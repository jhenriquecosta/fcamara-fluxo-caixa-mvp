# Task 0022-vitrine-arquiteto-solucoes — Reestruturação para vitrine de Arquitetura de Soluções: L1/L2 de negócio, C4 visual, governança de ADRs e curadoria editorial

tipo: docs
branch: docs/0022-vitrine-arquiteto-solucoes
publicacao: https://github.com/jhenriquecosta/fcamara-fluxo-caixa-mvp/pull/55
estado: concluído
worktree: .claude/worktrees/docs-0022-vitrine-arquiteto-solucoes
responsavel: jhenriquecosta@hotmail.com
next_skill: 
issue: #53

Origem: pós-mortem da avaliação externa de banca (FCamara) — transformação do repositório em vitrine exemplar de Arquitetura de Soluções.

## Critérios de aceitação

- [x] Domínios funcionais e capacidades de negócio (L1/L2) do contexto do comerciante/varejista modelados de forma agnóstica à tecnologia em `docs/negocio/` (e alinhados no blueprint, passando em `business_lint.py`), com mapa visual em Draw.io — `docs/negocio/README.md`, `docs/arquitetura/diagramas/mapa-capacidades-negocio.drawio` (`.drawio.png`), `business_lint.py` exit 0 (15 capacidades, 6 estágios)
- [x] Diagramas C4 (Nível 1 Contexto, Nível 2 Containers e Nível 3 Componentes) e Arquitetura-Alvo AWS gerados em Draw.io (`.drawio` editáveis + `.drawio.png` reparados e verificados visualmente) em `docs/arquitetura/diagramas/`, removendo `Arquietura-solucao-v2.png` com menção incorreta a `JDBC` — `c4-modelo-completo.drawio`, `c4-contexto.drawio.png`, `c4-containers.drawio.png`, `c4-componentes.drawio.png` e `arquitetura-alvo-aws.drawio` (`.drawio.png`)
- [x] ADRs reorganizados em `docs/arquitetura/adr/` com índice de governança e todos os links cruzados atualizados — `docs/arquitetura/adr/README.md` + 13 ADRs movidos via `git mv`; 131 links Markdown/imagens verificados com 0 quebrados
- [x] Higienização editorial completa: remoção de carimbos `Autor: ULTRON` / `Gerado por ULTRON` e de resíduos de estágios intermediários em `docs/requisitos/requisitos.md`, `docs/arquitetura/`, `CLAUDE.md` e ADRs — varredura de higiene limpa
- [x] `README.md` reestruturado com Síntese Executiva, Visão de Negócio L1/L2, Matriz de Adequação de Escopo (Núcleo MVP vs. Extensões de Demonstração), Diagramas C4/AWS embutidos e Governança de Arquitetura — build Release 0 avisos, `dotnet format` exit 0 e 154/154 testes aprovados

## Exceção de portão

- **verify (`--no-verify`)**: `verify_all.sh:280` executa `dotnet test --no-build -q`, flag rejeitada pelo xunit.v3/MTP (exit 5). Verificação real executada na worktree: `dotnet build -c Release` com 0 avisos/0 erros, `dotnet format --verify-no-changes` exit 0 e `154/154` testes aprovados em 30/11/2026.
