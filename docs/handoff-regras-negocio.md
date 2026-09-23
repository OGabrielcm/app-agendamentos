# Handoff — continuação das regras de negócio

## Objetivo

Permitir que outra sessão, inclusive no MacBook, retome a descoberta do produto exatamente do ponto atual sem depender do histórico deste chat.

## Fonte principal

Leia primeiro `docs/regras-negocio-v2.md`. Ele consolida as decisões aprovadas e prevalece, para esta descoberta, sobre notas antigas que descrevem o produto anterior. Ainda não é um PRD aprovado e não autoriza implementação.

Depois consulte, apenas para avaliar impactos e conflitos:

- `REQUISITOS.md`
- `SDD.md`
- `ADR.md`
- `ARCHITECTURE.md`
- `RoadMap.md`
- `PROGRESS.md`
- `DESIGN.md`

## Ponto de retomada

O tratamento da transferência com cobrança vencida ou assinatura encerrada foi aprovado. As cinco propostas restantes e a análise da aplicação existente estão reunidas em `docs/revisao-final-regras-v2.md`, com cenários para a primeira etapa em `docs/criterios-aceite-v2-fundacao.md`. Elas ainda **não** foram aprovadas. A aplicação funcional mais avançada está em `feat/gabriel-evolucao-ia`, enquanto esta branch é documental e `main` conserva progresso antigo.

## Forma de condução

- Trate as decisões consolidadas como aprovadas pelo usuário.
- Apresente o pacote de revisão como um todo, com decisões D1–D5, premissas e impacto. O usuário pediu para concluir a descoberta em uma revisão única, sem prompt de transferência ou longa entrevista ponto a ponto.
- Quando o usuário aprovar ou corrigir o pacote, registre as decisões finais e reconcilie os contratos da primeira etapa antes de alterar o código.
- Não implemente nem remova código nesta fase.
- Não reaproveite a experiência atual de IA como solução final; alternativas serão discutidas depois dos fluxos essenciais.
- Ao terminar a descoberta, apresente os impactos nos documentos existentes antes de alterar PRD, SDD, ADR ou arquitetura.

## Próximo passo após a revisão

Começar da branch funcional em uma branch de trabalho isolada, incorporar as decisões aprovadas, reconciliar requisitos, ADR e SDD da primeira etapa e implementar por fatias pequenas com critérios de aceite. Não usar a `main` documental como se contivesse a aplicação. A integração em `main` continua sujeita a PR e revisão.
