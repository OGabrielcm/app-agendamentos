---
aliases: [Mapa do projeto]
tags: [agenda, entrada]
atualizado_em: 2026-09-28
---
# app-agendamentos · mapa do projeto

Este diretório é um vault Obsidian portátil dentro do repositório. No Mac ou no Windows, abra **`vault-app-agendamentos`** como vault. As notas resumem o estado e apontam para a documentação normativa; o código, ADR e PRD do repositório continuam sendo as fontes de verdade.

## Comece por aqui

1. [[01 Estado atual]] — versão publicada, branch em andamento e próximo passo.
2. [[02 Produto e público]] — quem usa e o que o produto promete.
3. [[03 Arquitetura]] e [[04 Domínio e autorização]] — partes do sistema e limites de acesso.
4. [[05 Fluxos implementados]] — comportamentos demonstráveis.
5. [[06 Publicação e operação]] — ambientes, migrações, backup e monitoramento.
6. [[07 Decisões]] e [[08 Roadmap]] — escolhas aprovadas, dependências e pendências.
7. [[09 Qualidade e testes]] e [[10 Guia para contribuir]] — provas e manutenção.
8. [[90 Glossário]] — nomes usados no código e nas conversas.

## Como manter o contexto confiável

- Atualize a nota afetada junto de cada PR que mude comportamento, esquema, operação ou decisão. Marque **publicado**, **em revisão** ou **planejado** sem misturar estados.
- Registre o commit ou a PR que comprova mudanças. Atualize primeiro a fonte normativa no repositório; aqui preserve uma síntese curta e links.
- Não copie senhas, tokens, links individuais de clientes, dumps, dados pessoais reais nem capturas privadas para o vault.
- Notas históricas podem permanecer, mas devem dizer que são históricas. Ao retomar um trabalho, confira `PROGRESS.md` e a branch antes de afirmar que uma função está no ar.

## Fontes do repositório

- [README](https://github.com/emmanuelulb/app-agendamentos/blob/main/README.md) · [Arquitetura](https://github.com/emmanuelulb/app-agendamentos/blob/main/ARCHITECTURE.md) · [PRD v2](https://github.com/emmanuelulb/app-agendamentos/blob/main/PRD-v2.md)
- [Regras aprovadas](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/regras-negocio-v2.md) · [ADRs](https://github.com/emmanuelulb/app-agendamentos/blob/main/ADR.md) · [Progresso](https://github.com/emmanuelulb/app-agendamentos/blob/main/PROGRESS.md)
