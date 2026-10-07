# app-agendamentos

## Auditoria profissional temporal — 07/10/2026

Dev #03 na [PR #51 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/51), branch `feat/cloud-auditoria-profissional-2026-10-07`, base efetiva `f56c94d` (#44 integrada). [Contrato/matriz v1](docs/contrato-auditoria-profissional-2026-10-07.md) publicado cedo em `dea96b0`; [entrega, evidências e retomada](docs/entrega-auditoria-profissional-2026-10-07.md). Consulta profissional readonly parcial por raiz atual, sem ActorId/profissional atual como prova histórica. Gates locais aprovados: 565 PostgreSQL/30 unitários, 112 mocks e 53 reais, quatro skips existentes separados; CI integral da PR `37631298377` aprovada na fonte `ccf09c2`, árvore sintética idêntica. Saída retira acesso, reentrada inicia outra raiz. Sem schema/producers novos, produção ou merge pelo Dev; HOLD de publicação permanece separado da integração financeira. Blocos seguintes preservam consultas históricas.


## Coordenação atual — 06/10/2026 UTC (05/10 em Fortaleza)

O ciclo dos três Devs foi entregue; os chats estão `completed/idle`. O [checkpoint de coordenação](docs/checkpoint-orquestracao-2026-10-05.md) registra #47/#46/#45 integradas e main `9dce9c8`, com CI das pontas finais e gate pós-merge da main final `37387488590` aprovados. #42/`cd96d85` e #44/`1a9b84d` estão publicadas em rascunho, sem merge, com CI final da PR e do push de ambas aprovada; #42/#44 mantêm **MERGE HOLD** enquanto o comando real de pre-deploy/migration no Railway não estiver confirmado. Consumir main/protocolo/SHAs efetivos; comentários não retomam chats. Blocos datados abaixo preservam consultas anteriores; CI/merge não comprovam produção.

## Termos monetários e snapshot — 05/10/2026

[PR #44 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/44), branch `feat/cloud-finance-terms-snapshot-2026-10-05`, dependente da fundação v0.2 da #42 no SHA `468651a`. Main consultada inicialmente `3278a45`/checkpoint #43; fetch final `367c9fa`, sem merge/rebase; fundação não integrada, **MERGE HOLD** por processo de migration antes do startup de produção não verificado. Recusa histórica já corrigida preservada, sem reaplicar P2. [Contrato v1](docs/contrato-termos-monetarios-snapshot-2026-10-05.md) publicado em `9c636d3`; [entrega e retomada](docs/entrega-termos-monetarios-snapshot-2026-10-05.md). Código `96c0c2e` implementado e verificado localmente; revisão/CI remotos pendentes. F1/F2 seguem em entregas separadas. Sem migration de produção, cobrança, custos ou merge próprio.

## Exportação empresarial operacional básica — 05/10/2026

Fatia independente Dev #03 na [PR #45 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/45), base `3278a454ea9ff4697d19d16b86faa011a02bb3a9`, com GPT-6.1 Sol / Ultra. [Contrato v1](docs/contrato-exportacao-empresarial-operacional-2026-10-05.md) publicado cedo em `049e217`; [resultado, SHAs, verificações e retomada](docs/entrega-exportacao-empresarial-operacional-2026-10-05.md) distinguem implementação local, revisão/CI e integração. A base consome #37/`706fd355` e #39/`dec0c027`, preservando a correção dos testes de notificações. Financeiro #42 em HOLD não foi consumido; exportação financeira e auditoria profissional temporal permanecem recortes próprios. Sem schema novo ou produção; merge/fechamento ficam com o orquestrador.

## G3 — catálogo e snapshots — 05/10/2026

Fatia independente de autorização atual do catálogo histórico e preservação de reservas/propostas após edição/inativação. [Contrato antes do código](docs/contrato-agenda-g3-catalogo-2026-10-05.md), [evidências, SHAs e limites](docs/entrega-agenda-g3-catalogo-2026-10-05.md). Base local `3278a454` preservada; nova main consultada `367c9fa` confirma #41 integrada pelo orquestrador, sem reaplicar seu parser. Esta fatia aguarda revisão/integração própria e não encerra G3. Os blocos seguintes mantêm seus checkpoints anteriores; CI/merge não comprovam produção.

## G2.2 — prévia de unificação — 05/10/2026

A base `c21acd7ce9ee2aa2532d5130eca4051c0d56641e` integra a PR #36, com [CI pós-merge aprovado](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37324840962); registros anteriores aberta/sem merge são históricos. Na branch `feat/cloud-agenda-2026-10-05`, o [contrato paralelo v0.1](docs/contrato-paralelo-agenda-2026-10-05.md) define prévia autorizada com sobrevivente e origem explícita de cada campo, associações e conflitos, sem escrita. Implementada e verificada localmente; confirmação persistente e integração financeira permanecem pendentes. Nenhum merge/publicação/schema de produção foi executado nesta frente. [Entrega, SHA, testes e composição](docs/entrega-agenda-g22-2026-10-05.md).

## Administração e privacidade — 05/10/2026

Base atual `c21acd7` confirma PR #36 integrada e [CI pós-merge aprovado](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37324840962); descrições antigas de PR aberta são históricas. Primeira fatia readonly de inventário/prévia da conta e encerramento empresarial definitivo na [PR #37 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/37), sem migration/escrita/destruição. Financeiro desconhecido, resolução de agenda e política/estratégia de retenção impedem declarar elegibilidade. [Contrato](docs/contrato-paralelo-privacidade-2026-10-05.md), [comportamento, evidências e pendências](docs/entrega-privacidade-inventario-2026-10-05.md). Sem merge/publicação desta fatia; produção não verificada.

**V1.3 em revisão na [PR #39 draft](https://github.com/OGabrielcm/app-agendamentos/pull/39):** Minha conta consulta operações particulares existentes por ação/recurso/contexto, readonly e paginadas. [Contrato](docs/contrato-auditoria-particular-2026-10-05.md), [evidências e composição](docs/entrega-auditoria-particular-2026-10-05.md). Branch suplementar sobre a base comum `c21acd7`; sem integração/publicação. PR #36 já integrada, com CI pós-merge aprovado; descrições antigas abaixo são históricas.

## Frente financeira e planos — 05/10/2026

Primeira fundação implementada e verificada localmente na branch `feat/cloud-financeiro-2026-10-05`, partindo da PR #36 integrada em `c21acd7`: [contrato para frentes paralelas](docs/contrato-paralelo-financeiro-planos-2026-10-05.md) e [API](docs/api.md#direitos-e-condições-futuras--frente-financeira-de-05102026). A interface consulta direitos em **Planos e financeiro** e propõe/aceita condições futuras de aprovação de ausência em **Empresas**. Valores, cálculos, cobrança e demais fatias financeiras permanecem pendentes; piloto não comprova pagamento. [Entrega, evidências e retomada](docs/entrega-financeiro-planos-fundacao-2026-10-05.md). Produção não foi consultada nesta frente.

## Revisão da PR #36 — 05/10/2026

Gabriel solicitou a integração da PR #36 antes das novas implementações. Revisões e nova regressão PostgreSQL de proposta individual concorrente com lote concluídas sem bloqueante confirmado; publicação automática ativa exige pausa ou rodada de publicação autorizada antes do merge. [Revisão, evidências e limites atuais](docs/revisao-pr36-2026-10-05.md); [PR #36](https://github.com/OGabrielcm/app-agendamentos/pull/36) contém o resultado final de CI/integração. Os registros de 02/10 seguintes são históricos.

## Continuidade cloud — 02/10/2026

`OGabrielcm/app-agendamentos` conferido em `main 66df678`, PR #35 integrada, com CI pós-merge confirmado pela API. Branch própria `feat/gabriel-roadmap-continuation`: G1.2 propostas futuras por ocorrência, correção de cancelamento concorrente e G2.1 revisões duráveis/pessoas diferentes com exportação pessoal de formato 2 implementados. [Entrega, matriz, evidências e decisões](docs/entrega-retomada-cloud-2026-10-02.md), [demo](docs/roteiro-demo-academica-v2.md), [hospedagem/IA](docs/decisoes-hospedagem-ia-2026-10-02.md). [PR #36 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/36) aberta após o push; CI e limites registrados na entrega. A branch ainda aguarda integração à main; publicação, aceite humano e IA real continuam sem comprovação. M3/M4 escrita, unificação, financeiro/planos e demais recortes permanecem abertos. Verificação final cloud: 30 unitários, 267 PostgreSQL, oito Node, três avaliador sintético, 67 Chromium simulados e seis jornadas reais, mais restauração atual, aprovados. Suíte de interface completa adicional: 26 aprovados e quatro Demo Windows ignorados; mistura histórica de casos reais/híbridos/simulados detalhada na entrega. Sem merge ou publicação nesta rodada. Os registros seguintes preservam o histórico e suas autorizações antigas.

## Continuidade local — 01/10/2026

G1.1 acrescenta [cancelamento de este e próximos](docs/entrega-cancelamento-series.md) com prévia e confirmação atômica nas séries particulares/empresariais. [Plano anterior ao código](docs/plano-g1-cancelamento-serie-2026-10-01.md), 186 integrações PostgreSQL e quatro jornadas UI/API reais aprovadas. Somente local; edição futura em lote e o restante do roadmap permanecem abertos.

Branch `feat/gabriel-rodada-noturna`, baseada na `main 78891ef`: [plano completo](docs/plano-rodada-noturna-2026-10-01.md), [matriz acadêmica](docs/matriz-entrega-academica-v2.md), [roteiro de demonstração](docs/roteiro-demo-academica-v2.md) e [fechamento da rodada](docs/fechamento-rodada-noturna-2026-10-01.md). Há [aviso de clientes semelhantes](docs/entrega-alerta-duplicidades-visiveis.md) e [primeira fase da IA local de agenda](docs/entrega-assistente-agenda-local.md). A inferência real ainda precisa ser executada; a feature fica desabilitada por padrão. Estes recortes são locais, sem integração ou publicação.

A [retomada verificada](docs/retomada-rodada-noturna-2026-10-01.md) concluiu a [exportação pessoal básica gratuita](docs/sdd-v2-exportacao-pessoal.md) na Minha conta e a [jornada com API real em desktop/celular](docs/entrega-exportacao-pessoal.md). O [QA Windows](docs/qa-ui-windows.md) usa runtimes existentes e banco sintético descartável, sem alterar permissões. Exportação empresarial/financeira e demais direitos de privacidade continuam pendentes.

Sistema de agendamento para atuação particular e empresas com espaços, vínculos e permissões separados. A mesma pessoa usa uma conta para seus diferentes contextos. O protótipo v1 é histórico; a agenda contextual v2 é o modelo ativo desta branch.

## Status atual

**V2 publicada para teste interno em 28/09/2026**, no commit `5614a97`, após merge e correções da PR #18. A v1 e o assistente antigo foram retirados. Contas, sessões e auditoria foram preservados; backup e monitoramento pós-corte foram verificados. [Entrega da base](docs/entrega-v2-interna.md). O piloto empresarial foi publicado em `5aefd41`; a [gestão empresarial](docs/entrega-gestao-empresarial.md) em `a705e08` e o [cadastro por convite](docs/entrega-cadastro-pelo-convite.md) em `681e9e5`. A [comunicação em caixa local](docs/entrega-comunicacao-local.md) foi publicada em `bb28b1f`: captura confirmações e lembretes para teste, **sem enviar e-mail**. A [proposta de horário com aceite](docs/entrega-propostas-atendimento.md) foi publicada em `07e4298`; a [transferência empresarial com aceite](docs/entrega-transferencia-atendimento.md) em `7fad2e3`. A rota de remarcação direta responde 409. O [roadmap](docs/roadmap-execucao-v2.md) distingue as próximas entregas.

## Documentação para continuar o projeto

Fatia G3 independente da frente de agenda: [quantidade e variantes de séries](docs/contrato-agenda-g3-series-2026-10-05.md), em revisão na branch `feat/cloud-agenda-g3-series-2026-10-05`, sem publicação.

| Tema                                                            | Documento                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                   |
| --------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Produto v2 e regras aprovadas                                   | [PRD v2](PRD-v2.md), [regras](docs/regras-negocio-v2.md), [critérios de aceite](docs/criterios-aceite-v2-fundacao.md)                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                       |
| Ordem de implementação e recortes atuais                        | [blueprint do corte](docs/blueprint-cutover-v2.md), [plano v2](docs/plano-implementacao-v2.md), [SDD da fundação](docs/sdd-v2-fundacao.md), [SDD dos clientes por contexto](docs/sdd-v2-clientes-contextuais.md), [SDD dos serviços por contexto](docs/sdd-v2-servicos-contextuais.md), [SDD da agenda particular](docs/sdd-v2-agenda-particular.md), [SDD dos convites](docs/sdd-v2-convites-horarios.md), [SDD da agenda empresarial](docs/sdd-v2-agenda-empresa.md), [SDD do calendário](docs/sdd-v2-calendario.md), [SDD da operação particular](docs/sdd-v2-operacao-particular.md), [SDD das opções empresariais](docs/sdd-v2-opcoes-agenda-empresa.md), [SDD da marcação empresarial](docs/sdd-v2-marcacao-empresa.md), [SDD do resultado empresarial](docs/sdd-v2-resultado-empresa.md), [SDD da série particular](docs/sdd-v2-recorrencia-particular.md), [SDD da série empresarial](docs/sdd-v2-recorrencia-empresa.md), [progresso](PROGRESS.md) |
| Recorte empresarial atual                                       | [Gestão da empresa](docs/sdd-v2-gestao-empresa.md), [roadmap de execução](docs/roadmap-execucao-v2.md)                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                      |
| Cadastro pelo convite                                           | [Contrato e segurança](docs/sdd-v2-cadastro-pelo-convite.md)                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                |
| Cadastro por convite publicado                                  | [Versão, testes e demonstração](docs/entrega-cadastro-pelo-convite.md)                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                      |
| Comunicação local publicada                                     | [Contrato da fila e caixa de testes](docs/sdd-v2-comunicacao-local.md), [entrega e limites](docs/entrega-comunicacao-local.md), [definição de pronto](docs/roadmap-execucao-v2.md#definição-de-pronto-dod-e-verificação)                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                    |
| Proposta de horário publicada                                   | [Contrato](docs/sdd-v2-propostas-atendimento.md), [entrega e limites](docs/entrega-propostas-atendimento.md)                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                |
| Transferência empresarial publicada                             | [Contrato da fatia](docs/sdd-v2-transferencia-atendimento.md), [versão, testes e demonstração](docs/entrega-transferencia-atendimento.md)                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                   |
| Alteração dos horários do acordo integrada; publicação pendente | [Contrato da fatia](docs/sdd-v2-alteracao-acordo-horarios.md), [estado da publicação e recuperação](docs/publicacao-acordo-horarios-pendente.md)                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                            |
| Saída do vínculo integrada, publicação pendente                 | [Contrato](docs/sdd-v2-saida-vinculo.md), [validação](docs/revisao-saida-vinculo.md) e merge `fc7eb0b` da [PR #33](https://github.com/emmanuelulb/app-agendamentos/pull/33); fora da produção                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                               |
| Publicação da gestão empresarial                                | [Versão, testes e demonstração](docs/entrega-gestao-empresarial.md)                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                         |
| Vault Obsidian portátil                                         | [Abrir o mapa do projeto](vault-app-agendamentos/00%20Inicio.md), com notas atualizadas a cada entrega e sem segredos                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                       |
| Estado do código e decisões                                     | [arquitetura](ARCHITECTURE.md), [ADR](ADR.md), [histórico de mudanças](CHANGELOG.md)                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                        |
| Integração das branches v2 à `main`                             | [revisão de integração](docs/revisao-integracao-v2.md), [progresso](PROGRESS.md)                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                            |
| API e acesso                                                    | [contratos HTTP](docs/api.md), [autenticação](docs/auth.md), [contas e sessões](docs/contas-e-sessoes.md)                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                   |
| Revisão da madrugada e auditoria empresarial local              | [Relatório final da manhã](docs/relatorio-manha-2026-10-01.md), [push/CI/correções/limites](docs/revisao-rodada-noturna-2026-10-01.md), [plano V1.2](docs/plano-v1-auditoria-empresa-2026-10-01.md), [implementação e testes pendentes](docs/entrega-auditoria-empresa.md)                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                  |
| Exportação pessoal e QA Windows locais                          | [Contrato](docs/sdd-v2-exportacao-pessoal.md), [entrega](docs/entrega-exportacao-pessoal.md), [bootstrap e parada do QA](docs/qa-ui-windows.md)                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                             |
| Recuperação do motor Docker de testes                           | [Tentativas iniciais e verificação EF](docs/recuperacao-docker-2026-10-01.md), [reinício normal autorizado e bloqueio restante](docs/reinicio-docker-autorizado-2026-10-01.md)                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                              |
| Instalação, variáveis e problemas                               | [setup abaixo](#setup-local-macoslinux-bash-ou-zsh), [exemplo de ambiente](.env.example), [operação e recuperação](docs/operacao.md), [falhas de acesso](docs/auth.md#falhas-e-limites)                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                     |

As instruções para agentes estão em [AGENTS.md](AGENTS.md); o checklist de documentação anterior aos commits está lá. O [SDD anterior](SDD.md), [requisitos do MVP](REQUISITOS.md) e [RoadMap anterior](RoadMap.md) permanecem como histórico do protótipo, sem rotas ativas. **Atuação** cadastra clientes e serviços por contexto; **Agenda** consulta, cria e registra resultados nos atendimentos particulares e empresariais. As séries mantêm prévia, e o [link do cliente](docs/sdd-v2-link-cliente.md) permite consulta e cancelamento sem conta. **Comunicação** guarda confirmações e lembretes em caixa de testes local; e-mail real ainda não é enviado.

Os SDDs dos primeiros recortes v2 preservam o contexto da implementação; quando descrevem uma branch empilhada ou rota antiga, consulte o [contrato HTTP vigente](docs/api.md) e o [SDD de propostas](docs/sdd-v2-propostas-atendimento.md) para o comportamento publicado.

## Orquestração das frentes cloud

Agenda/cadastros, financeiro/planos e administração/privacidade trabalham em branches próprias; o orquestrador revisa e integra uma fatia por vez. [Plano ativo e autorização](docs/orquestracao-cloud-2026-10-05.md), [checkpoint e fila atual](docs/checkpoint-orquestracao-2026-10-05.md), [como consultar revisões e retomar cada chat](docs/protocolo-revisao-cloud-2026-10-05.md). Comentários de PR não retomam chats automaticamente.

## Evolução disponível

Contas, sessões e painel de operação foram reaproveitados na v2. O assistente antigo foi retirado porque criava um segundo caminho para a agenda. A nova função de IA tem API/UI e adaptador local implementados nesta branch para resumo da agenda e períodos livres, somente de leitura; inferência real ainda não foi comprovada. A [entrega anterior](docs/entrega-evolucao.md) permanece como histórico, sem afirmar que suas rotas antigas ainda existem.

A proposta de horário permite à equipe oferecer alternativa para uma ocorrência e ao cliente decidir pelo link individual. O atendimento original permanece confirmado até o aceite. A proposta gera aviso apenas na caixa local; a antiga rota de remarcação direta responde 409, exigindo migração de clientes da API. A alteração de horários do acordo está integrada com publicação pendente; saída de vínculos foi integrada em `fc7eb0b` pela [PR #33](https://github.com/emmanuelulb/app-agendamentos/pull/33), e ausências e fechamento seguem pendentes. [Entrega e demonstração](docs/entrega-propostas-atendimento.md).

A proposta também pode escolher outro profissional/espaço da mesma empresa, com histórico da origem e aceite do cliente. Trocar profissional exige catálogo centralizado e permissão de gerir a agenda; catálogo por profissional requer um recorte que apresente novo serviço/preço. Esta fatia está publicada para teste interno. [Entrega](docs/entrega-transferencia-atendimento.md).

Na `main c4f7328`, o código permite ao dono propor a substituição completa dos períodos semanais de um profissional. O acordo atual permanece até o aceite; atendimentos empresariais futuros que não cabem na nova escala precisam ser resolvidos explicitamente antes. **Esta fatia ainda não está publicada**: o Railway recusou novos deploys e a API anterior foi recuperada, sem alterar o banco. Condições financeiras também ficam para outro pacote. [Estado exato e retomada](docs/publicacao-acordo-horarios-pendente.md).

Na implementação integrada em `fc7eb0b`, o profissional solicita uma data de saída, o proprietário decide e a API bloqueia novas marcações na empresa a partir da data aprovada. Gabriel confirmou em 29/09/2026 a conclusão **automática**, na data aprovada ou depois, somente quando todos os atendimentos afetados estiverem explicitamente resolvidos. Atendimento ainda `Agendado` na data de saída ou depois continua pendente mesmo com horário passado; proposta pendente não basta, mas transferência aceita para destino compatível resolve. Pedido sem resposta por sete dias não encerra vínculo. O recorte foi **integrado em `fc7eb0b`** pela [PR #33](https://github.com/emmanuelulb/app-agendamentos/pull/33). Continua fora da produção, com publicação pendente e não executada nesta rodada. [Evidências e limites](docs/revisao-saida-vinculo.md). [SDD](docs/sdd-v2-saida-vinculo.md), ADR-47.

## Acesso publicado

- [Abrir Agenda](https://app-agendamentos-alpha.vercel.app)
- [Saúde da API](https://api-production-ef992.up.railway.app/health/ready)

A conta inicial e sua senha são entregues separadamente ao responsável, nunca no Git. Operação, publicação e recuperação em [docs/operacao.md](docs/operacao.md).

## Interface local

Requisitos adicionais: Node.js 22 e npm. Depois de iniciar a API em 127.0.0.1:5080 pelo procedimento abaixo:

```bash
cd frontend
npm ci
npm run dev
```

A URL exibida pelo Vite serve a interface. O proxy local encaminha /api à API .NET. Para build com API separada, definir `VITE_API_BASE_URL` com a origem HTTPS da API; nunca colocar segredos em variáveis `VITE_`. Na publicação atual da Vercel, deixar essa variável ausente ou vazia: `frontend/vercel.json` encaminha `/api` ao Railway na mesma origem. JWT fica em memória. Na evolução E2, cookie HttpOnly restaura o acesso após recarga por até quatro horas; Sair revoga a sessão. Ver docs/contas-e-sessoes.md.

```bash
npm run build
npm run format:check
```

## Teste de interface reproduzível

Na raiz, com Docker ativo e backend compilado em Release:

```bash
python3 scripts/start-ui-qa.py
cd frontend
npx playwright install chromium
npm run test:e2e
```

O script cria banco, contas e atendimentos v2 isolados. Somente no QA, ativa uma empresa pelo comando administrativo de piloto para exercitar a agenda empresarial, sem simular assinatura nem contratar serviço. Mantém manifesto privado em work/ui-qa e imprime as URLs efetivas. Reutiliza o ambiente apenas se estiver saudável; nunca limpa o banco de desenvolvimento. Evidências ficam em work/qa, ignoradas pelo Git. Ver docs/operacao.md para publicação e recuperação.

## Setup local (macOS/Linux, Bash ou Zsh)

Pré-requisitos: Git, .NET SDK **10.0.400** (aceita patches da mesma faixa via global.json), Docker com Compose e daemon em execução. Os testes usam containers temporários e precisam de Docker mesmo quando o banco local já estiver ligado.

Na raiz do repositório:

```bash
cp -n .env.example .env
```

Edite `.env`: substitua os placeholders por segredos locais aleatórios, mantendo a senha do PostgreSQL igual à da connection string. Pode gerar cada segredo com `openssl rand -hex 32`. O arquivo não é versionado. Configure o fuso IANA da unidade; `America/Fortaleza` no exemplo é apenas configuração de desenvolvimento. As três variáveis JWT agora são obrigatórias para iniciar a API. Configure chave aleatória, emissor e audiência.

```bash
set -a
source .env
set +a

docker compose up -d --wait
dotnet tool restore
dotnet restore Agendamentos.slnx --locked-mode
dotnet build Agendamentos.slnx -c Release --no-restore
dotnet ef database update --project backend/Agendamentos.Api --configuration Release --no-build
dotnet run --project backend/Agendamentos.Api -c Release --no-build
```

O .NET não lê `.env` automaticamente. No PowerShell, defina as variáveis correspondentes em `$env:ConnectionStrings__Default`, `$env:Agenda__TimeZoneId` e `$env:ASPNETCORE_URLS` antes dos comandos dotnet; o Compose lê `.env` por conta própria. Não execute `source` em arquivo de origem desconhecida.

API local em `http://127.0.0.1:5080`, banco em `127.0.0.1:55432`. Porta do banco alterada exige ajustar tanto POSTGRES_PORT quanto a connection string. Não há migração automática na inicialização: alterações de schema são aplicadas pelo comando explícito acima. Não há usuário/senha de aplicação pré-cadastrado.

Em outro terminal:

```bash
curl --fail http://127.0.0.1:5080/health/live
curl --fail http://127.0.0.1:5080/health/ready
```

Ambas retornam `Healthy` após aplicar o schema. `live` verifica o processo; `ready` exige conexão e ausência de migrations pendentes e retorna 503 quando indisponível. São rotas de infraestrutura anônimas, sem dados de negócio nem detalhes internos na resposta. Os endpoints do fluxo de agendamento estão disponíveis conforme [docs/api.md](docs/api.md). Crie primeiro uma conta usando [docs/auth.md](docs/auth.md); não há credencial padrão.

Para parar: Ctrl+C na API e `docker compose stop`. O volume preserva os dados. Não use `docker compose down -v` para uma parada normal: ele remove os dados locais. Alterar a senha no `.env` não altera a senha de um banco já inicializado; preserve a configuração existente ou faça uma alteração administrativa consciente.

## Testes e verificação

```bash
dotnet format Agendamentos.slnx --verify-no-changes --no-restore
dotnet test Agendamentos.slnx -c Release --no-build --logger trx --results-directory TestResults
python3 -m unittest discover -s scripts/tests -v
dotnet ef migrations has-pending-model-changes --project backend/Agendamentos.Api --configuration Release --no-build
```

Os testes de integração criam e removem seus próprios bancos/containers com senha aleatória; não usam `.env` nem apagam o banco de desenvolvimento. Os unitários verificam configuração e cálculo temporal; integração cobre schema, autenticação, CRUD, reserva, transições, rollback, constraints e disputas de gravação em PostgreSQL real. Cada cenário limpa apenas seu banco efêmero. As classes de integração são executadas uma por vez para evitar disputa de recursos entre containers; as requisições concorrentes dentro de cada teste continuam simultâneas. Os [critérios da fundação v2](docs/criterios-aceite-v2-fundacao.md) delimitam o recorte atual; a [matriz do MVP](docs/criterios-aceite.md) permanece como referência histórica.

A suíte Python cria bancos descartáveis a partir das migrations reais e verifica backup/restauração na v1, coexistência e após o corte, além de rejeitar um snapshot sem constraint obrigatória. A reversão de `RetireLegacyPrototype` é bloqueada explicitamente; recuperação exige backup validado em ambiente separado.

CI em `.github/workflows/ci.yml`: restore com lockfiles, formatação, build Release, testes e comparação modelo/migration. Sem deploy automático nesta fase. O workflow roda nas alterações publicadas no GitHub; os comandos também podem ser verificados localmente.

Se Testcontainers não encontrar o Docker Desktop, confirme `docker info`. Em instalações que não expõem o socket padrão, use `export DOCKER_HOST="$(docker context inspect --format '{{.Endpoints.docker.Host}}')"` no terminal de testes. Não desative a limpeza do Testcontainers para esconder falhas de infraestrutura.

## Estrutura implementada

```text
Agendamentos.slnx
backend/
  Agendamentos.Api/
    Configuration/    # JWT, erros, serialização e comandos administrativos
    Controllers/      # Rotas autenticadas e link público do atendimento
    Accounts/         # Identity, convites de conta e sessão
    Companies/        # Empresa, vínculos, convites e funções
    Contexts/         # Clientes, serviços e agenda contextual
    Communications/   # Fila, captura local e gestão de mensagens
    DTOs/             # Contratos compartilhados de autenticação/erro
    Services/         # Apoio de autenticação, fuso e validações
    Data/             # DbContext, mapeamentos e migrations
    Models/           # Usuario do ASP.NET Core Identity
    Health/           # Disponibilidade do banco/schema
    Program.cs
  Agendamentos.UnitTests/
  Agendamentos.IntegrationTests/
frontend/             # Interface React/Vite e testes de navegação
infra/postgres/       # Inicialização idempotente de btree_gist
.github/workflows/    # CI de backend e frontend
```

Controladores encaminham as operações para os serviços do contexto particular ou empresarial; o EF Core grava as reservas contextuais com validação transacional e constraints do PostgreSQL. O frontend contém somente a navegação contextual. A autenticação e as instruções administrativas estão em [docs/auth.md](docs/auth.md); a publicação coordenada da v2 está em [docs/operacao.md](docs/operacao.md).

## Atualização de uma instalação anterior

Em banco local descartável, a cadeia de migrations cria o esquema anterior e depois o retira, deixando a v2 como modelo final. Em uma instalação existente, `RetireLegacyPrototype` apaga os cadastros e reservas fictícios do protótipo e conserva as contas/sessões. Antes de aplicá-la fora de QA, seguir o [ensaio e a janela de manutenção](docs/operacao.md); executar `database update` automaticamente durante a publicação antiga não é seguro.

## Stack

- **Backend:** C# / .NET 10 (LTS) + ASP.NET Core Web API (Controller → serviços por contexto → EF Core/Npgsql)
- **Banco:** PostgreSQL, com a extensão `btree_gist` para a constraint de concorrência (SDD §6)
- **Auth:** ASP.NET Core Identity + JWT
- **Testes:** xUnit + Testcontainers
- **Frontend:** React, Vite e TypeScript
- **Deploy:** Railway (backend + Postgres) + Vercel (frontend)

## Time

3 pessoas — 2 dedicadas ao backend, 1 ao frontend, divididos por camada.

## Licença

Projeto de treinamento — uso interno.

## Demonstração multicontexto local

O [roteiro local com duas empresas](docs/demo-multicontexto-local.md) usa `scripts/start-ui-qa.ps1 -Demo`, somente dados fictícios e banco descartável: papéis por empresa, isolamento e UI desktop/celular com aviso explícito. IA fica desligada. Inclui guardas, comandos, reexecução segura e encerramento; não prepara publicação ou produção.
