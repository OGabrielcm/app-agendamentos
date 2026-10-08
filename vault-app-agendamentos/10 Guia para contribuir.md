---
tags: [agenda, desenvolvimento]
atualizado_em: 2026-10-08
---
# Guia para contribuir

1. Leia [[01 Estado atual]], `AGENTS.md` e `PROGRESS.md`. Confira branch, commit e árvore de trabalho antes de editar.
2. Consulte [[07 Decisões]], PRD e o SDD do recorte. Descreva o menor resultado observável e a regra de autorização.
3. Preserve camadas existentes: React para apresentação; controllers para entrada/autorização; serviços para regras; EF/PostgreSQL para integridade. Migração aplicada nunca é reescrita.
4. Antes do commit, execute verificações proporcionais, atualize README/API/operação/ADR quando afetados e **a nota deste vault que resume a mudança**. Verifique links internos e nenhum segredo/dado pessoal.
5. Use branch clara e Conventional Commit em inglês. Abra PR revisável; para código, espere a CI e trate falhas. Merges autônomos são permitidos só neste repositório após revisão; custos e dados reais continuam sujeitos aos limites de [[07 Decisões]].
6. Após publicação, registre URL, commit, implantação, backup e teste humano separadamente em [[06 Publicação e operação]] e [[01 Estado atual]].

A configuração vigente dos Devs/auxiliares é a preferência **Luna/Max**, e do orquestrador **XHigh**, conforme [AGENTS](../AGENTS.md) e [padrão de agentes](../padroes/agentes.md). Registrar só a configuração efetivamente enviada ou exposta, preservar os chats externos e reutilizar agentes nas correções.

O vault é memória de trabalho, não substitui os contratos do Git. Notas devem ser curtas e reutilizáveis, não cópias de logs. Para uma decisão nova, use [[Modelos/Nota de decisão]] e depois o ADR normativo do repositório.
