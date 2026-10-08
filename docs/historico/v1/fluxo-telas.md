Fonte histórica: [a92f7ff / docs/fluxo-telas.md](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/docs/fluxo-telas.md). Texto/evidências pertencem ao contexto de origem; produto e procedimentos atuais estão no [índice](../../README.md). Os endereços locais foram reconciliados sem renovar o aceite da origem.

# Fluxo de Telas — app-agendamentos

**Documento histórico do protótipo v1.** Rotas e telas referenciadas abaixo foram retiradas no corte v2. Para a navegação atual, consulte [README](../../../README.md), [contrato HTTP](../../contratos/api.md) e [blueprint](../transicao-v1-v2/blueprint-cutover-v2.md).

> Referência para prototipação (Figma). Revisão contratual de 2026-09-05 (ADR-10/11), ainda não implementada. Não é o produto final — os nomes de tela abaixo são os pontos que o fluxo precisa cobrir, não um layout. Derivado de `SDD.md` §4–9; qualquer divergência entre este documento e o SDD, o SDD vence (atualizar este arquivo).

**Papéis:**
- **Atendente** — acesso completo, opera o sistema em nome do cliente.
- **Prestador** — login só para consultar a própria agenda (somente leitura).

---

## 1. Mapa de navegação

Estrutura geral do app após login. O papel do usuário (`Usuario.Papel`) decide o que aparece no painel — só o Atendente cria, edita, cancela e conclui; o Prestador só visualiza a própria agenda.

```mermaid
flowchart LR
    L["Tela de Login"] -->|"papel: Atendente"| D["Painel do Atendente"]
    L -->|"papel: Prestador"| MA["Minha Agenda (somente leitura)"]

    D --> AG["Agenda do Dia"]
    D --> PR["Gestão de Prestadores"]
    D --> SV["Gestão de Serviços"]
    D --> CL["Gestão de Clientes"]

    AG --> NA["+ Novo Agendamento"]
    AG --> DET["Detalhe do Agendamento"]
    DET --> CANC["Cancelar"]
    DET --> REAG["Reagendar"]
    DET --> CONC["Concluir após o horário final"]
    REAG -.-> NA

    SV --> DISP["Disponibilidade do Serviço"]
```

## 2. Criar um agendamento (`POST /api/agendamentos`)

Wizard que o Atendente percorre para marcar um horário. O passo de escolher prestador só aparece se o serviço exigir (`Servico.RequerPrestador`); o prestador é escolhido antes da consulta, que envia serviço, data e prestador quando exigido. A API revalida a escolha ao gravar (SDD §§5–6), mesmo se o horário estava disponível na consulta anterior.

```mermaid
flowchart TD
    A["Selecionar Cliente"] --> B["Selecionar Serviço"]
    B --> C{"Serviço exige prestador?"}
    C -->|"sim"| D["Selecionar Prestador ativo"]
    C -->|"não"| E["Selecionar Data"]
    D --> E
    E --> F["GET horarios-disponiveis"]
    F --> G{"Há horário livre?"}
    G -->|"não"| H["Aviso: nenhum horário disponível nesse dia"]
    H -.-> E
    G -->|"sim"| I["Selecionar horário"]
    I --> J["Confirmar agendamento"]
    J --> K{"Agendamento confirmado?"}
    K -->|"conflito"| L["Horário indisponível; atualizar a lista"]
    L -.-> F
    K -->|"ok"| M["Agendamento criado"]
    M --> N["Volta para Agenda do Dia"]
```

## 3. Cancelamento em cascata (alterar disponibilidade do serviço)

Fluxo pouco óbvio que precisa de uma tela própria: quando o Atendente reduz ou desativa a janela de um serviço, o sistema cancela sozinho os agendamentos futuros que ficaram fora do novo horário — sem reagendar automaticamente (SDD §6.3).

```mermaid
flowchart TD
    A["Atendente edita Disponibilidade do Serviço"] --> B{"Reduz ou desativa um dia?"}
    B -->|"não"| C["Salva normalmente"]
    B -->|"sim"| D["Sistema busca agendamentos futuros fora da nova janela"]
    D --> E["Cancela esses agendamentos automaticamente"]
    E --> F["Tela de aviso: N agendamentos cancelados — lista para contato manual"]
```

> **Nota:** não existe reagendamento automático nesse fluxo (fora de escopo do MVP). A tela de aviso é a única forma de o Atendente saber quem precisa ser contatado — vale a pena pensar nela como uma lista exportável/copiável, não só um alerta que some.

## 4. Inventário de telas

| Tela | Papel | O que precisa ter |
|---|---|---|
| Login | Atendente, Prestador | Email + senha. Erro: "credenciais inválidas" (nunca detalhar se foi o email ou a senha). |
| Painel | Atendente | Atalhos para Agenda do Dia, Prestadores, Serviços, Clientes e "+ Novo Agendamento" em destaque. |
| Agenda do Dia | Atendente | Lista de agendamentos por data, filtro por prestador (RF07). Estado vazio: "nenhum agendamento neste dia". Cada item abre o Detalhe. |
| Minha Agenda | Prestador | Mesma visual da Agenda do Dia, mas somente leitura e já filtrada pelo `PrestadorId` do usuário logado — sem ação de criar/cancelar. |
| Detalhe do Agendamento | Atendente | Cliente, serviço, prestador (se houver), horário, status. Ações conforme status: Cancelar (com confirmação), Reagendar (mantém cliente/serviço) e Concluir após o horário final. Concluídos não permitem cancelar/reagendar. Repetições seguem SDD §6.5. |
| Novo Agendamento | Atendente | Wizard de 4–5 passos (ver diagrama 2). Precisa de estado de carregamento nos horários e de erro de conflito de horário. |
| Gestão de Prestadores | Atendente | Lista + criar/editar nome. Toggle ativo/inativo; bloquear inativação com reservas futuras. Excluir somente sem histórico e sem vínculo impeditivo a usuário. |
| Gestão de Serviços | Atendente | Lista + criar/editar nome, duração (min), preço opcional, e os toggles "exige prestador" e ativo/inativo. Duração/exigência não mudam com reservas futuras; nome/preço continuam editáveis. Excluir/inativar conforme RF11. |
| Disponibilidade do Serviço | Atendente | Grade de 7 dias da semana × horário de abertura/fechamento + ativo/inativo por dia. Editar aqui pode disparar o fluxo 3 (cancelamento em cascata) — vale um aviso antes de salvar. |
| Gestão de Clientes | Atendente | Lista com busca + criar/editar nome, telefone e ativo/inativo. Excluir/inativar conforme RF11. |

---

## 5. Estados e limites operacionais

- Exibir o fuso da unidade na agenda; seletores oferecem somente início futuro com término no mesmo dia. Não usar o fuso do navegador para decidir validade.
- Prestador tem somente Minha Agenda; a API impõe o mesmo escopo. Não construir tela de gestão de contas nesta versão.
- Reagendamento preserva cliente/serviço, permite escolher data/horário e prestador quando exigido; dados originais ficam visíveis. Consultar horários com `reagendamentoDe` da reserva original, conforme [API na fonte registrada](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/docs/api.md), para permitir aproveitar o próprio intervalo. Em falha, informar que a reserva original foi preservada quando a API confirmou rollback. Resultado de rede desconhecido exige consultar a agenda antes de repetir.
- Inativação de cadastro com reserva futura exibe o impedimento e orienta resolver as reservas. Desativação/redução de disponibilidade mantém o cancelamento em cascata, com aviso antes de salvar e lista de afetados após sucesso.
- Não oferecer Concluir antes do fim; ocultar ações inválidas pelo status e tratar igualmente a rejeição do servidor.
- Em 401, pedir novo login; em 403, informar falta de permissão; em 409 de horário, recarregar a lista. Nunca exibir SQLSTATE ou nomes de constraints ao usuário.

**Próximo passo de UI:** na fase 5 do RoadMap, escolher framework/armazenamento de token e prototipar as telas a partir deste fluxo. Não há frontend implementado nesta revisão.
