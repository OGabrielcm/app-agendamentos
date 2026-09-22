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

A próxima decisão é o tratamento da transferência de propriedade quando existe cobrança vencida ou assinatura encerrada. A proposta pendente está no final de `docs/regras-negocio-v2.md`.

## Forma de condução

- Trate as decisões consolidadas como aprovadas pelo usuário.
- Faça uma pergunta de negócio por vez, com recomendação e exemplo quando necessário.
- Depois de cada resposta, registre a decisão no documento e avance para o próximo ponto sem esperar o usuário pedir.
- Não implemente nem remova código nesta fase.
- Não reaproveite a experiência atual de IA como solução final; alternativas serão discutidas depois dos fluxos essenciais.
- Ao terminar a descoberta, apresente os impactos nos documentos existentes antes de alterar PRD, SDD, ADR ou arquitetura.

## Prompt para iniciar no MacBook

```text
Quero continuar a descoberta das regras de negócio do app-agendamentos.

Abra o repositório emmanuelulb/app-agendamentos e use a branch feat/gabriel-contexto-regras-negocio. Leia CLAUDE.md e os padrões do projeto. Depois leia docs/regras-negocio-v2.md e docs/handoff-regras-negocio.md.

As decisões consolidadas nesses documentos já foram aprovadas e não devem ser rediscutidas sem que eu peça. Ainda estamos estruturando o produto: não altere o código e não atualize PRD, SDD, ADR ou arquitetura sem antes me mostrar os impactos.

Retome exatamente pela regra pendente sobre transferência de propriedade quando existe cobrança vencida ou quando a assinatura está apenas encerrada. Apresente sua recomendação de forma simples, faça uma pergunta por vez e, depois que eu responder, registre a decisão e avance automaticamente para o próximo ponto.
```
