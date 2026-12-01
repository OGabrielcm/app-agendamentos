# Plano de ação das pendências do loop de limpeza — 30/11/2026

Plano pedido por Gabriel no chat de 30/11/2026, ao fim do loop de limpeza sem mudança de comportamento da [PR #209](https://github.com/OGabrielcm/app-agendamentos/pull/209). Reúne o que as revisões deixaram em aberto e o que ficou fora do loop por decisão. É planejamento: não autoriza produção, custo novo nem decisão de produto. Cada correção segue em PR própria, com o estado de execução na PR e no [PROGRESS](../../PROGRESS.md).

Atualize a coluna **Estado** deste arquivo quando um item fechar, com o link da PR.

## 1. Integração do loop

| Item | Estado |
| --- | --- |
| PR #209: 20 commits de refatoração, documentação e testes de caracterização. Baseline e resultado final comparados no bilhete da PR (integração .NET 1216 → 1217, node 38 → 47, professional 35/35, mock 199/201 com as mesmas 2 falhas da main). | Integração autorizada por Gabriel em 30/11, com revisão independente da [ADR-95](../../ADR.md#adr-95--revisão-sem-codex-por-agente-revisor-independente) registrada na PR |
| Falhas mockadas que já existiam na main `cea39ff`: `e2e-mocked/accounts-signup-pending.spec.ts:3` e `e2e-mocked/auth-entry.spec.ts:256`. | Aberto. Investigar se o teste ou a tela ficou para trás depois das PRs #204 e #206 |

## 2. Bugs pré-existentes encontrados nas revisões

Foram registrados e não corrigidos junto com a refatoração (R7 de [refatoração](../../padroes/refatoracao.md)). Os caminhos são os da main depois da #209.

| Prioridade | Bug | Onde | Revisão exigida | Estado |
| --- | --- | --- | --- | --- |
| P1 dinheiro | O aviso de pagamento usa o preço da lista, e não o da prévia enviada ao servidor; a checagem do desconto também | `frontend/src/features/financeiro/PaymentPanel.tsx` | ADR-95 | Integrado em 01/12/2026: [#211](https://github.com/OGabrielcm/app-agendamentos/pull/211) |
| P1 dinheiro | Erro do pagamento some: `failed()` recarrega o resumo, o painel desmonta e perde o erro (inclusive o aviso de resultado incerto) | `ProfessionalFinancePage.tsx` + `PaymentPanel.tsx` | ADR-95 | Integrado em 01/12/2026: [#211](https://github.com/OGabrielcm/app-agendamentos/pull/211) |
| P1 segurança | Claim `sub` inválido responde 500 em vez de 403 (`Guid.Parse`) | `backend/.../Features/Contas/AccountsController.cs` | `/security-review` | Integrado em 01/12/2026: [#213](https://github.com/OGabrielcm/app-agendamentos/pull/213) |
| P1 segurança | `PersonalDataExportController` fora do no-store anterior ao MVC; um 401 sai sem `no-store` | `backend/.../Shared/NoStoreResponseCache.cs` | `/security-review` | Integrado em 01/12/2026: [#214](https://github.com/OGabrielcm/app-agendamentos/pull/214). Medido na main: o 401 já saía com `no-store`; faltava `Pragma: no-cache` |
| P2 | Edição de bloqueio: depois de falha com restauração, o painel aponta para um bloco que não existe; depois de mover sem apagar o antigo, um novo salvar duplica; é possível salvar antes de carregar os atendimentos do dia | `frontend/src/features/agenda/BlockPanels.tsx` | `/code-review` | Integrado em 01/12/2026: [#215](https://github.com/OGabrielcm/app-agendamentos/pull/215) |
| P2 | Card do plano gira para sempre se `/api/v2/fuso-horario` falha | `frontend/src/features/contas/AccountTabs.tsx` | `/code-review` | Integrado em 01/12/2026: [#216](https://github.com/OGabrielcm/app-agendamentos/pull/216) |
| P2 | Preço zero sem desconto mostra o erro de desconto, e não o motivo de preço zero | `PaymentPanel.tsx` | ADR-95 | Integrado em 01/12/2026: [#211](https://github.com/OGabrielcm/app-agendamentos/pull/211) |
| P2 | Nome do perfil salvo sem `trim` | `AccountTabs.tsx` | `/code-review` | Integrado em 01/12/2026: [#216](https://github.com/OGabrielcm/app-agendamentos/pull/216) |
| P2 | `wa.me` com 55 duplicado para celular salvo com +55 | `clientes/ProfessionalClientsPage.tsx`, `agenda/CustomerBookingShare.tsx` | `/code-review` | Aberto |
| P2 | Despesas pagas sempre em horário de Fortaleza, com o rótulo fixo, mesmo com outro fuso configurado (muda texto visível: confirmar redação com Gabriel) | `financeiro/PersonalExpensesPanel.tsx` | `/code-review` | Aberto |
| P2 | PUT do modo de catálogo mostra a mensagem comum em vez do aviso de resultado incerto e não recarrega a lista | `clientes/ContextWorkspacePage.tsx` | `/code-review` | Integrado em 01/12/2026: [#217](https://github.com/OGabrielcm/app-agendamentos/pull/217) |
| P3 | Painéis de auditoria: página malformada derruba a tela, render descartado deixa "Consultando registros…" preso, atualizar apaga a lista antes da resposta | `frontend/src/shared/useAuditPages.ts`, `privacidade/PersonalAudit.tsx` | `/code-review` | Aberto |
| P3 | Seeds de demo: ID de bloqueio só pela data (reexecução de 7 a 9 dias quebra o seed do staging), histórico por cima de bloqueios, recibo com hora futura, horário fora da grade sem recibo | `backend/.../Features/Seed/` | ADR-95 | Integrado em 01/12/2026: [#226](https://github.com/OGabrielcm/app-agendamentos/pull/226), recomposição da #210 |
| P3 | `AgendaClock.DayRangeUtc` lança exceção quando a meia-noite local não existe (horário de verão às 00:00) | `backend/.../Shared/AgendaClock.cs` | ADR-95 | Aberto. Confirmar o `Agenda__TimeZoneId` do staging; com Fortaleza é inalcançável |

## 3. Duplicações em área gated (sem bug conhecido)

Ficaram fora do loop porque tocam os gates do [AGENTS](../../AGENTS.md). Cada uma exige primeiro testes de caracterização do comportamento atual, depois a refatoração e `/security-review`.

| Item | Tamanho | Pré-requisito | Estado |
| --- | --- | --- | --- |
| Busca do SQLSTATE na cadeia de exceções | ~25 sites, conjuntos de códigos diferentes por serviço | Teste por código de erro e mensagem em cada serviço | Aberto, aguarda pedido de Gabriel |
| Leitura do claim `sub` e `FromPrincipal` | ~29 + 45 chamadas; duas credenciais quase idênticas | Corrigir antes o bug do `Guid.Parse` (seção 2) | Aberto, aguarda pedido de Gabriel |
| `AuthorizeAsync`/`FinalCheckAsync` copiados | 3 serviços, com locks `FOR SHARE` | Testes de autorização e corrida existentes | Aberto, aguarda pedido de Gabriel |
| Checagens de vínculo e permissão inline | ~48 sites; boa parte em código congelado | Decisão da seção 4 | Aberto |

## 4. Código congelado que não representa o MVP

A [ADR-79](../../ADR.md#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) congelou empresa, dono, atendente, vínculos, M2, A2, séries empresariais, comunicação e planos empresariais, preservando o código. Na main `cea39ff` isso soma cerca de 5,8 mil linhas no backend (`Features/Empresas`, `ExcecoesEmpresa`, `Company*`, M2) e 7,6 mil no frontend (`features/empresas`, `Company*`, `Series*`): perto de 25% da base. O loop não refatorou esse código. As únicas exceções são dois middlewares no-store idênticos, absorvidos pelo middleware comum com o mesmo comportamento.

Custo de manter como está: duplicações que ficam (cópias de `failure`, formatadores, `Conflict`, dois decodificadores de cursor), testes de integração longos e ruído na leitura do código do autônomo.

| Opção | O que significa | Impacto |
| --- | --- | --- |
| A. Manter congelado | Nada muda até nova decisão | Risco zero agora; custo acima continua |
| B. Isolar sem apagar | Mover o código de empresa para um módulo próprio, atrás da flag, fora do caminho do autônomo. Banco, migrations e contratos ficam | Refatoração estrutural (strangler, R4); precisa de ADR e inventário prévio |
| C. Remover do código | Histórico preservado no git com tag; tabelas e migrations continuam no banco | Conflita com o PRD v2 e com as PRs congeladas #97 e #103–#106; exige decisão de produto e ADR |

Recomendação: A até o lançamento do MVP; depois, B. Antes da decisão, levantar o inventário do que é exclusivo de empresa e do que é compartilhado com o autônomo (serviços, entidades, telas e testes), para decidir com números.

| Próximo passo | Responsável | Estado |
| --- | --- | --- |
| Decidir entre A, B e C e registrar ADR nova | Gabriel | Aguardando decisão |
| Inventário exclusivo × compartilhado | Claude | Concluído em 30/11: [inventário do código congelado](inventario-codigo-congelado-2026-11-30.md), com etapas 0 a 3 de limpeza e o achado do `POST api/v2/empresas` aberto |

## Ordem sugerida

1. P1 de dinheiro e de segurança da seção 2, em PRs pequenas e separadas.
2. As 2 falhas mockadas da seção 1, para voltar a ter a suíte mock inteira verde.
3. P2 da seção 2, agrupados por tela.
4. Decisão da seção 4. Depois dela, a seção 3 e os P3.

## 5. Achados das jornadas mockadas do MVP (01/12/2026)

As jornadas novas de `frontend/e2e-professional/` encontraram estes problemas. Todos já existiam antes do loop de limpeza: o código anterior à #209 se comporta igual. Foram registrados sem correção (R7), e os testes que os exporiam ficaram de fora.

| Prioridade | Problema | Onde | Revisão exigida | Estado |
| --- | --- | --- | --- | --- |
| P2 | O erro de uma ação de status do atendimento (confirmar, chegou, concluir, não compareceu, cancelar) some. `act()` grava o erro e chama `changed("")`; o recarregamento deixa `data` indefinido, o `BookingDetail` desmonta e volta sem a mensagem. Mesmo padrão do pagamento que a #211 (ainda aberta) corrige | `frontend/src/features/agenda/AgendaPanels.tsx`, `ProfessionalAgendaPage.tsx`, `useQuery` em `frontend/src/shared/api.ts` | `/code-review` | Integrado em 01/12/2026: [#221](https://github.com/OGabrielcm/app-agendamentos/pull/221) |
| P2 | No Financeiro, período "Personalizado" com o campo "De" ou "Até" vazio derruba a página inteira: o título do período chama `dateLabel("")`, que lança `RangeError`, antes de a validação mostrar "Escolha as duas datas." | `frontend/src/features/financeiro/ProfessionalFinancePage.tsx` (`periodTitles`) | `/code-review` | Integrado em 01/12/2026: [#223](https://github.com/OGabrielcm/app-agendamentos/pull/223) |
| P3 | Depois do login feito em `#/login`, a URL continua `#/login` enquanto a agenda aparece | `frontend/src/app/App.tsx` | `/code-review` | Integrado em 01/12/2026: [#222](https://github.com/OGabrielcm/app-agendamentos/pull/222) |
| P3 | O valor da despesa não aceita separador de milhar ("1.234,50" é recusado), embora a tela exiba valores nesse formato | `frontend/src/features/financeiro/financialTerms.ts` (`parseBrlCents`), usado pelas despesas e pelo `MonetaryTermsEditor` | `/code-review` | Aberto. Decidir com Gabriel se é para aceitar |
| P3 | Atendimento movido para outra semana em outro aparelho: depois de uma ação recusada, a recarga não o encontra e o painel fecha sem a mensagem; `panel` continua com o id e o painel reabre ao navegar até a semana dele. Achado na revisão da #221, comportamento igual ao da main | `frontend/src/features/agenda/ProfessionalAgendaPage.tsx` | `/code-review` | Aberto |
| P3 | Recarga da lista que falha depois de uma ação recusada: o painel some, mas `panel` não é limpo, e ele reabre sozinho quando a lista volta. Achado na revisão da #221, comportamento igual ao da main | `frontend/src/features/agenda/ProfessionalAgendaPage.tsx` | `/code-review` | Aberto |
| P3 | Com período personalizado inválido (data vazia, início depois do fim, fora de 2000–2099 ou com ano de cinco dígitos, que a checagem por texto deixa passar), a aba Movimentações ainda busca as despesas: `listExpenses` só confere `from` e ignora `customError`. Com início muito antigo, pode paginar até 20 páginas que nunca aparecem. Achado na revisão da #223, comportamento igual ao da main | `frontend/src/features/financeiro/ProfessionalFinancePage.tsx` | `/code-review` | Aberto |
| P3 | Quem já tem sessão, abre `#/inicio` e clica em "Entrar" vê a agenda com a URL em `#/login`: `leaveLoginRoute` só roda no login e na restauração da sessão. Achado na revisão da #222 | `frontend/src/app/App.tsx`, `frontend/src/features/publico/LandingPage.tsx` | `/code-review` | Aberto |
