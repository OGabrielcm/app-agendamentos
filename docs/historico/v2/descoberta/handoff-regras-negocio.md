Fonte histórica: [a92f7ff / docs/handoff-regras-negocio.md](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/docs/handoff-regras-negocio.md). Texto/evidências pertencem ao contexto de origem; produto e procedimentos atuais estão no [índice](../../../README.md). Os endereços locais foram reconciliados sem renovar o aceite da origem.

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

O usuário aprovou as cinco decisões finais e as premissas do pacote em 23/09/2026. A análise da aplicação existente está em `docs/revisao-final-regras-v2.md`, com cenários para a primeira etapa em `docs/criterios-aceite-v2-fundacao.md`. A aplicação funcional mais avançada está em `feat/gabriel-evolucao-ia`; a integração com `main` é o próximo trabalho.

## Forma de condução

- Trate as decisões consolidadas como aprovadas pelo usuário.
- Trate as decisões D1–D5 e as premissas aprovadas como parte do produto v2. Não reabra a descoberta sem novo motivo concreto.
- Reconcile os contratos da primeira etapa com a base funcional antes de alterar o código.
- A implementação por etapas foi autorizada; nenhuma migração/publicação de produção decorre automaticamente disso.
- Não reaproveite a experiência atual de IA como solução final; alternativas serão discutidas depois dos fluxos essenciais.
- Ao terminar a descoberta, apresente os impactos nos documentos existentes antes de alterar PRD, SDD, ADR ou arquitetura.

## Próximo passo após a revisão

Começar da branch funcional em uma branch de trabalho isolada, incorporar as decisões aprovadas, reconciliar requisitos, ADR e SDD da primeira etapa e implementar por fatias pequenas com critérios de aceite. Não usar a `main` documental como se contivesse a aplicação. A integração em `main` continua sujeita a PR e revisão.
