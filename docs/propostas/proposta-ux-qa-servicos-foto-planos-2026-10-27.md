# Sugestões do QA fora da entrega de 27/10 — proposta v0.1

27/10/2026. Maturidade: **proposta para decisão**, sem código, schema ou produção. Base: main `3eaa745`. Origem: segundo review de UX das testadoras no staging sintético (itens 2, 7 e 8 de 11). Os outros itens entraram como mudanças de interface nas PRs `feat/ui-*` do mesmo dia.

Os três itens tocam áreas que o [ADR-72](../../ADR.md#adr-72--ritmo-de-entrega-proporcional-ao-risco) e o [ADR-79](../../ADR.md#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) reservam para contrato e revisão do Codex: duração e conflito de agenda, dinheiro, arquivos pessoais e plano. Por isso ficaram fora do staging de hoje.

## 1. Mais de um serviço no mesmo atendimento (item 2)

**Pedido:** no Novo agendamento, um botão "+" ao lado do Serviço para somar serviços (ex.: Coloração 1h30 + Escova 45 min) e reservar a janela inteira (2h15).

**Por que não é só tela:** hoje o atendimento particular guarda um único `ServiceId`, com duração e preço copiados do serviço. O fim do atendimento, o conflito no banco (`EXCLUDE USING gist`), o limite mensal, o valor a receber, o registro de pagamento e a mensagem de cobrança partem desse serviço único.

**Proposta de recorte (v1):**

- Atendimento com uma lista ordenada de 1 a 5 itens de serviço. Cada item guarda nome, duração e preço copiados no momento do agendamento, como já acontece com o serviço único.
- Duração total = soma das durações; preço total = soma dos preços. O fim do atendimento usa a duração total. O conflito continua no banco, sobre a janela total, sem mudar a constraint.
- O primeiro item continua em `ServiceId` para não quebrar leituras, exportação e financeiro existentes; os demais ficam numa tabela filha (`ItensAtendimento`). Atendimento antigo = lista com um item.
- Conta como **um** atendimento no limite mensal do plano gratuito.
- Financeiro: um único valor a receber (o total). Pagamento parcial continua fora (regra 11.1).
- Remarcar mantém a lista. Editar a lista depois de criado fica fora da v1 (cancelar e criar de novo).
- Interface: campo Serviço um pouco mais estreito com botão "+"; cada serviço extra numa linha com "×"; resumo "2 serviços · 2h15 · R$ 250,00".

**Decisões abertas para Gabriel:** limite de itens (proposta: 5); se o mesmo serviço pode repetir; se o link do cliente mostra cada serviço ou só o total.

**Critérios de aceite:** PostgreSQL real com disputa de janela total; atendimento antigo lido como um item; limite mensal conta 1; valor a receber igual à soma; migration aditiva com `Down` recusado havendo itens extras.

## 2. Foto no perfil (item 7)

**Pedido:** adicionar foto ao perfil em Minha conta. (O comentário cita "perfil do cliente", mas o print é da Minha conta do profissional.)

**Por que não é só tela:** o app não guarda arquivos hoje. Foto exige armazenamento de arquivos (custo novo no Railway ou serviço externo), limite de tamanho e tipo, remoção de metadados (EXIF pode trazer localização), exclusão quando a conta sair, inclusão na exportação de dados pessoais e no inventário de privacidade.

**Proposta de recorte (v1):**

- Somente a foto do próprio profissional, opcional, JPEG/PNG/WebP até 2 MB, recortada em quadrado e reduzida para 256×256 no servidor, sem EXIF.
- Guardada no banco (`bytea`, ~30 KB por foto) na tabela `PerfisProfissionais`, para não contratar armazenamento novo. Servida por endpoint autenticado com cache privado.
- Remover a foto apaga o conteúdo. Entra na exportação pessoal e no inventário de privacidade.
- Onde aparece: avatar da Minha conta e do topo do app. Link do cliente fica fora da v1.

**Decisões abertas para Gabriel:** guardar no banco (sem custo novo) ou em armazenamento de arquivos; se a foto aparece para o cliente no link do atendimento.

**Critérios de aceite:** arquivo acima do limite ou de tipo errado responde 400; EXIF removido; outro usuário não lê a foto; exportação inclui; migration aditiva.

## 3. Ver planos e trocar de plano (item 8)

**Pedido:** na aba Pagamentos, uma opção que leve aos planos e à troca do plano atual.

**Por que não é só tela:** o catálogo de planos, o pedido de contratação e o registro de ciclo pago pessoal estão no contrato da [PR #97](https://github.com/OGabrielcm/app-agendamentos/pull/97), que o ADR-79 mantém congelada até pedido de Gabriel. Hoje a aba já mostra o plano, a validade e, para quem não paga, o texto "Para contratar, fale com o responsável pela sua conta".

**Proposta:**

- **Agora, sem backend (pode entrar quando Gabriel quiser):** botão "Ver planos" na aba Pagamentos que abre um painel com o plano gratuito e o pago (preço e o que libera, textos já usados no app) e um botão "Quero contratar" que abre o WhatsApp do responsável com mensagem pronta. Depende só de Gabriel informar o número ou e-mail de contato para o staging.
- **Depois, com a PR #97 descongelada:** a mesma entrada leva à tela de planos do contrato, com pedido de contratação manual. Troca de plano dentro do ciclo continua fora, como já previsto lá.

**Decisões abertas para Gabriel:** liberar o passo "agora" (e qual contato usar) ou esperar a #97.

## 4. Fora deste documento

Nenhum dos três itens altera produção, envio externo, IA real ou dados de testadores. Cada item vira contrato próprio (v1.0) só depois das decisões acima, com revisão do Codex no SHA da PR de backend.
