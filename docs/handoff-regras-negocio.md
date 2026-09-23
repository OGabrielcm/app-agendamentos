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

O tratamento da transferência com cobrança vencida ou assinatura encerrada foi aprovado. A próxima rodada de cinco propostas está no final de `docs/regras-negocio-v2.md`; nenhuma delas foi aprovada ainda.

## Forma de condução

- Trate as decisões consolidadas como aprovadas pelo usuário.
- Apresente os próximos pontos em grupos de cinco, cada um com recomendação curta. Depois discuta e registre as escolhas do usuário.
- Depois de cada resposta, registre a decisão no documento e avance para o próximo ponto sem esperar o usuário pedir.
- Não implemente nem remova código nesta fase.
- Não reaproveite a experiência atual de IA como solução final; alternativas serão discutidas depois dos fluxos essenciais.
- Ao terminar a descoberta, apresente os impactos nos documentos existentes antes de alterar PRD, SDD, ADR ou arquitetura.

## Prompt para iniciar no MacBook

```text
Quero continuar a descoberta das regras de negócio do app-agendamentos.

Abra o repositório emmanuelulb/app-agendamentos e use a branch feat/gabriel-contexto-regras-negocio. Leia CLAUDE.md e os padrões do projeto. Depois leia docs/regras-negocio-v2.md e docs/handoff-regras-negocio.md.

As decisões consolidadas nesses documentos já foram aprovadas e não devem ser rediscutidas sem que eu peça. Ainda estamos estruturando o produto: não altere o código e não atualize PRD, SDD, ADR ou arquitetura sem antes me mostrar os impactos.

Retome pelo grupo de cinco propostas no final de docs/regras-negocio-v2.md. Apresente cada ponto com uma sugestão curta, sem tratá-la como aprovada. Depois que eu responder, registre as decisões e avance para o próximo grupo de cinco.
```
