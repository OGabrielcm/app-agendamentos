# Contrato HTTP do app-agendamentos

Rotas reconciliadas em 08/10/2026 contra a main `a92f7ff`. [PROGRESS](../../PROGRESS.md) registra integração e CI; rótulos históricos de publicação abaixo conservam as versões observadas, sem nova inspeção de produção. [Texto anterior integral](../historico/continuidade/2026-10-08/docs/api.md).

## Termos monetários e captura — fatia dependente #44

Contrato v1 integrado à main: #42/#44 têm integração confirmada. O HOLD de integração anterior foi superado; publicação/schema atuais não foram verificados por esta organização. [Contrato, precisão e limites](financeiro/contrato-termos-monetarios-snapshot-2026-10-05.md), [entrega e evidências](../evidencias/entrega-termos-monetarios-snapshot-2026-10-05.md).

O POST existente de termos financeiros aceita `monetaryTerms` opcional: `{rentCents,rentPeriod,commissionPercent,commissionBasis,settlementPeriod}`. Pares completos ou nulos, pelo menos aluguel/comissão explícitos; moeda fixa BRL. DTO acrescenta `monetaryTerms`, com moeda e períodos, e estado `Known`/`Unknown`. Se a raiz já tem termos monetários aceitos, omiti-los na nova proposta responde 409 `TERMOS_MONETARIOS_OBRIGATORIOS`, sem apagar o acordo. Aceite/recusa/revogação e avisos preservam seus endpoints e autorização; recusa histórica corrigida permanece. Uma vigência monetária anterior a outra versão já aceita sem valores na raiz responde 409 `TERMOS_VIGENCIA_MONETARIA_INCOMPATIVEL`. Cortes de calendário não são inferidos.

`GET /api/v2/financeiro/atendimentos/{bookingId}/snapshot` retorna captura persistida mínima: estado `Known`/`Unknown`/`Personal`, data/preço originais, contexto/profissional/raiz/versão e condições capturadas; marcação anterior sem captura retorna `LegacyUnknown` com valores originais nulos. `attributionNeedsReview` mantém incerteza após qualquer transferência profissional, inclusive ida e volta. Não expor valores pelo DTO amplo da agenda: somente `canReadFinancialSnapshot` orienta a interface e não substitui autorização do GET.

Titular particular, proprietário atual, profissional original da captura ou permissão atual `FinanceiroDashboardLer` podem consultar; credencial e propriedade/permissão revalidadas antes da entrega. Só histórico mínimo próprio após saída; 404 para falta de acesso, 401 para credencial revogada, 409 para origem inconsistente. Respostas no-store. Nenhum endpoint de recebimento, despesa, exportação financeira ou acerto nesta fatia.

## Exportação empresarial operacional básica

`GET /api/v2/empresas/{companyId}/exportacao-operacional`, cookie/Bearer, somente dono atual mesmo com assinatura/piloto inativos. JSON attachment `dados-operacionais-empresa.json`, schema 1, scope `company-operational-basic`; coleções e campos na [whitelist v1](privacidade/contrato-exportacao-empresarial-operacional-2026-10-05.md). Inclui contatos dos clientes empresariais e metadados de comunicação; exclui login/perfil particular, mensagens, segredos, financeiro e auditorias. 401 credencial inválida/revogada, 404 sem propriedade, 409 `EXPORTACAO_DADOS_INCONSISTENTES`, 413 `EXPORTACAO_LIMITE` acima de 10.000 por coleção ou 16 MiB UTF-8. Todos os status no-store/no-cache, sem arquivo parcial ou escrita. [Evidências e limites](../evidencias/entrega-exportacao-empresarial-operacional-2026-10-05.md).

## Prévias de privacidade — schema 1, integradas readonly

`GET /api/v2/minha-conta/previa-exclusao` inventaria somente a conta autenticada; `GET /api/v2/empresas/{companyId}/previa-encerramento-definitivo` exige proprietário atual, inclusive com operação inativa. Respostas sem cache com contagens, pendências, finalidades e referências mínimas, sempre `readonly:true`, `canExecute:false`, `eligibility:"indeterminada"`. Snapshot PostgreSQL readonly e revalidação atual de credencial/propriedade antes da entrega. 401 credencial inválida/revogada; 404 empresa ausente/outro proprietário; 413 mais de 1.000 referências, sem documento parcial. Nenhuma execução destrutiva/escrita/migration. [Contrato completo e dependências](privacidade/contrato-paralelo-privacidade-2026-10-05.md), [entrega](../evidencias/entrega-privacidade-inventario-2026-10-05.md).

## Direitos e condições futuras — fundação v0.2 de 05/10/2026 (histórico)

Fundação integrada pela #42. As evidências locais originais pertencem à branch `feat/cloud-financeiro-2026-10-05`; não comprovam produção atual. [Contrato, maturidade e critérios](financeiro/contrato-paralelo-financeiro-planos-2026-10-05.md). Todas as rotas exigem autenticação e retornam `Cache-Control: no-store`.

| Método e rota | Comportamento |
| --- | --- |
| `GET /api/v2/particular/direitos` | Direitos do próprio titular, cota, benefício financeiro e pendências |
| `GET /api/v2/empresas/{companyId}/direitos` | Direitos por empresa e funções atuais do ator, capacidade e ciclo |
| `GET /api/v2/empresas/{companyId}/termos-financeiros/vinculos` | Vínculos profissionais atuais ou com histórico de condições, visíveis ao proprietário ou ao próprio titular |
| `GET /api/v2/empresas/{companyId}/vinculos/{membershipId}/termos-financeiros` | Histórico de versões de condição de ausência |
| `POST` na mesma rota | Proprietário propõe `{effectiveFrom,requiresAbsenceApproval}`, ambos explícitos; 201 |
| `GET` na mesma rota + `/vigente?date=YYYY-MM-DD` | Versão aceita válida na data; 404 se desconhecida |
| `POST` na mesma rota + `/{id}/aceitar` ou `/recusar` | Profissional destinatário decide proposta pendente |
| `POST` na mesma rota + `/{id}/revogar` | Proprietário revoga somente proposta pendente |
| `GET /api/v2/financeiro/avisos` | Avisos locais do destinatário autenticado |
| `PUT /api/v2/financeiro/avisos/{id}/lido` | Destinatário confirma leitura idempotente |
| `GET /api/v2/financeiro/meus-acordos` | Projeção mínima das próprias condições, inclusive após saída; sem acesso empresarial geral |

DTO de direitos distingue criar lançamentos, consultar histórico, exportar dados e emitir relatório financeiro pago. `paidCycle` informa origem explícita e intervalo UTC semiaberto; `debtState: "Unknown"` nunca comprova dívida zero. Não há endpoint de ativar ciclo pago nem de processar cobrança. Piloto não libera financeiro pago. Exportação pessoal schema 2 permanece gratuita e distinta.

Na fundação v0.2 sem esta extensão, versões retornam `versionNumber`, `effectiveFrom`, `requiresAbsenceApproval`, `status`, instantes de proposta/decisão, `canAccept`, `agreementInvitationId`, `belongsToCurrentAgreement` e `monetaryTermsState: "PendingDecision"`. A fatia #44 descrita acima estende esse DTO para `Known`/`Unknown` e condições monetárias opcionais. Somente condição de ausência integra a fundação v0.2 original; aceitar não aceita valores/comissão/aluguel. Entradas incompletas ou campos monetários não suportados retornam 400; recurso/contexto/função indisponível retorna 404; proposta respondida, concorrência ou vigência não futura retorna 409. Autorizações e gravações de decisão/auditoria/aviso são transacionais. Ausência de versão não significa dispensa de aprovação; o 404 de `/vigente` usa `TERMOS_SEM_VERSAO_VIGENTE`.

## Prévia de fechamento de uma data — contrato local M4.1

`GET /api/v2/empresas/{companyId}/fechamentos/previa?date=YYYY-MM-DD`, somente proprietário atual, autenticado/no-store. Não exige assinatura/piloto para consultar. Retorna companyId/companyName/date/timeZoneId/queriedAtUtc, bookings com snapshots/série/hasStarted, bookingProposals e incomingProposals vigentes. Snapshot RepeatableRead e whitelist sem contatos/tokens; sem POST/escrita. 400 data ausente/inválida, 404 sem propriedade, 409 PREVIA_INCONSISTENTE. [Campos/regras/testes](../evidencias/entrega-previa-fechamento-data.md).

## Cancelamento futuro de série — contrato local G1.1

Nas bases `/api/v2/particular/agendamentos` e `/api/v2/empresas/{companyId}/agendamentos`, `GET /{id}/serie/cancelamento/previa` retorna snapshot com âncora/série/fuso/fingerprint e ocorrências afetadas; `POST /{id}/serie/cancelamento` recebe `{fingerprint}` e devolve `{cancelledIds}`. Exige âncora futura agendada em série e autorização para cada ocorrência. Confirmação serializável cancela todas ou nenhuma, preserva histórico e exige nova prévia se qualquer fato/proposta mudar. Sem migration/cache; 400 inválido, 404 sem acesso, 409 lote indisponível/alterado ou concorrência. [Campos, atomicidade e evidências](../evidencias/entrega-cancelamento-series.md). Cancelamento pelo link do cliente continua individual.

## Exportação pessoal — schema 2 integrado

`GET /api/v2/minha-conta/exportacao`, cookie/Bearer autenticado, exporta exclusivamente o próprio titular em attachment `dados-pessoais-agenda.json`, `application/json`, sem cache. Não aceita seleção de outra pessoa/contexto. Envelope versão 2, escopo `personal-basic`, perfil e preferências, clientes/serviços particulares inclusive inativos, atendimentos, propostas e revisões de clientes G2.1 de todo o histórico. Não inclui dados empresariais, relatórios financeiros, sessões, links ou segredos.

401 para credencial inválida/revogada, 409 `EXPORTACAO_DADOS_INCONSISTENTES` para referências contaminadas, 413 `EXPORTACAO_LIMITE` acima de 10.000 registros por coleção ou 16 MiB UTF-8; nenhum erro fornece attachment parcial. Não há migration ou escrita. [Campos e critérios V01–V10](privacidade/sdd-v2-exportacao-pessoal.md), [verificação da UI/API](../evidencias/entrega-exportacao-pessoal.md). Integrada à main; as evidências locais originais não comprovam publicação atual.

## Assistente local — integrado, inferência real pendente

API/UI/adaptador integrados; modelo real e utilidade ainda não avaliados, sem comprovação de publicação da IA. `GET /api/v2/assistente/status` autenticado informa `enabled` e modo `local-readonly`; isso não confirma disponibilidade do modelo. `POST /api/v2/assistente/minha-agenda` autenticado aceita somente `intent`, `from`, `to` e, para `PeriodosLivres`, `windowStart`, `windowEnd`, `minimumMinutes`. Resumo usa `ResumoAgenda`; intervalo máximo de sete dias inclusivos. Campos desconhecidos, IDs de ator/contexto e texto livre são recusados.

Resposta contém fuso, instante da consulta, intenção, fatos e linhas fundamentadas, sem dados identificadores de clientes. Erros relevantes: 400 entrada/janela inválida, 401 credencial revogada/expirada, 409 agenda/acesso alterado durante inferência, 429 limite local, 502 saída do modelo inválida, 503 feature/runtime indisponível. Operação somente de leitura; disponibilidade não dispensa validação de uma futura reserva. [SDD completo](agenda/sdd-v2-assistente-agenda-local.md) e [configuração local](../evidencias/entrega-assistente-agenda-local.md).

Estado publicado em 29/09/2026: uma conta por pessoa, dados de negócio por atuação particular ou empresa, reservas em `AgendamentosContextuais` e comunicação em caixa local. O protótipo v1 não possui controladores HTTP. Consultar [operação](../operacao/operacao.md) antes de tocar a base publicada.

## Convenções

- JSON em camelCase, IDs UUID, data `YYYY-MM-DD` e horário local `HH:mm` no fuso da API (`GET /api/v2/fuso-horario`). Valores monetários decimais não negativos com até duas casas.
- As rotas privadas recebem JWT Bearer ou a sessão válida em cookie. A identidade (`sub`) nunca vem do body; proprietário, vínculo, permissão e dono do recurso são conferidos no servidor.
- A API devolve erros próprios no formato `{ "codigo": "...", "mensagem": "..." }`. 400 para dados inválidos; 401/403 para falta de autenticação/acesso; 404 para recurso ausente ou de outro contexto; 409 para regra de negócio e concorrência. 429 inclui `Retry-After` quando a rota está limitada.
- Prévia e horário visível não garantem reserva. Criação e remarcação revalidam disponibilidade e conflitos no PostgreSQL. A exclusão GiST cobre profissional e espaço dentro da única tabela contextual.

## Conta e sessão

| Rota                                                       | Acesso                                 | Resultado                                                                               |
| ---------------------------------------------------------- | -------------------------------------- | --------------------------------------------------------------------------------------- |
| `POST /api/auth/login`                                     | Público                                | `{email,senha}` → `accessToken`, `expiresAt`, `usuario: {id,nome,gerenciaContas}`.      |
| `GET /api/auth/session` e `POST /api/auth/logout`          | Cookie de navegador                    | Restauram ou encerram a sessão sem ampliar as quatro horas absolutas.                   |
| `GET /api/contas?pagina=1`                                 | Gestor de contas                       | Página de pessoas, acesso e estado de convite.                                          |
| `POST /api/contas/convites`                                | Gestor de contas                       | `{email,nome,gerenciaContas}` → link privado de uso único; não define papel de empresa. |
| `PUT /api/contas/{id}` e `POST /api/contas/{id}/link`      | Gestor de contas                       | Atualizam habilitação/gestão ou geram link novo.                                        |
| `POST /api/acesso/definir-senha` e `PUT /api/acesso/senha` | Portador do link ou pessoa autenticada | Definem/trocam senha; troca revoga acesso anterior.                                     |

Gerenciar contas não autoriza ler automaticamente agendas ou cadastros de outras empresas. Papéis e funções empresariais são definidos por vínculo próprio. Ver [autenticação](auth.md) e [sessão](contas-e-sessoes.md).

### Cadastro por convite empresarial publicado para teste interno

- `POST /api/v2/convites-empresa/empresa/{id}/nova-conta`: somente proprietário, `{nome,email,role,periods}`. Cria conta pendente, convite e link atômicos; resposta inclui o convite, segredo de uso único e validade para compartilhamento manual. Conta já ativa ou pendente de outro fluxo não recebe link de senha.
- `POST /api/v2/convites-empresa/empresa/{id}/{invitationId}/renovar-link`: somente proprietário da empresa e convite de conta ainda pendente. Revalida os períodos, estende a validade e invalida links empresariais anteriores.
- `POST /api/v2/convites-empresa/entrada/consultar`: público e limitado por IP; `{token}` → empresa, destinatário, papel, fuso, períodos e expiração. Segredo revogado/usado/vencido retorna erro genérico, sem confirmar a existência de conta.
- `POST /api/acesso/definir-senha` também aceita link de finalidade `empresa` vinculado a convite pendente/vigente. Ativa a conta sem aceitar o vínculo. Depois de entrar, a pessoa usa o aceite/recusa empresarial já existente. DTO de convite informa `inviteeNeedsAccount` para orientar reemissão ao proprietário.

O token fica no fragmento do link `#/convite-empresa?token=...`, nunca em URL HTTP ou log. A migration `AddCompanyOnboardingLinks` acrescenta somente `AccountLinks.CompanyInvitationId` anulável com FK restritiva; aplicada no ambiente publicado em `681e9e5`. [Contrato](empresas/sdd-v2-cadastro-pelo-convite.md) e [entrega](../evidencias/entrega-cadastro-pelo-convite.md).

**Alteração dos horários do acordo integrada ao código, ainda não publicada:** `POST /api/v2/convites-empresa/empresa/{companyId}/profissionais/{professionalId}/alteracao-horarios` é exclusivo do proprietário e recebe `{periods:[{spaceId,dayOfWeek,startsAt,endsAt}]}` como substituição completa da escala. Retorna o convite pendente com `replacesInvitationId` e `previousPeriods`. `GET /api/v2/convites-empresa/{id}/atendimentos-afetados` permite ao proprietário ou convidado com vínculo/acordo anterior ainda ativo consultar IDs, datas, horas e espaços dos atendimentos futuros incompatíveis; após encerramento do vínculo, o convidado recebe 404. `POST .../{id}/aceitar` reutiliza a rota existente, mas responde 409 `ATENDIMENTOS_PENDENTES` até que essas reservas sejam resolvidas; aceite revalida conflitos e marca a versão antiga `Superseded`. Recusa, revogação ou expiração não alteram o acordo atual. A API publicada ainda não oferece estas rotas; [contrato](empresas/sdd-v2-alteracao-acordo-horarios.md) e [checkpoint](../operacao/publicacao-acordo-horarios-pendente.md).

**Saída do vínculo integrada, ainda não publicada:** merge `fc7eb0b` da [PR #33](https://github.com/emmanuelulb/app-agendamentos/pull/33) em 30/09/2026. Em `/api/v2/empresas/{companyId}/saidas-vinculo`, `POST /minha` recebe `{desiredExitDate}` do profissional ativo; `GET /minhas` mostra suas solicitações e `GET /` é restrito ao proprietário. O dono decide pedido pendente por `POST /{id}/aprovar` ou `/recusar`; `GET /{id}/atendimentos-afetados` lista atendimentos `Agendado` dessa empresa/profissional com data igual ou posterior à saída, inclusive os cujo horário já terminou, para as partes autorizadas. Pedido sem resposta há sete dias apenas sinaliza análise manual. [Contrato](empresas/sdd-v2-saida-vinculo.md), ADR-47.

Após aprovação, a data da saída é inclusiva. As opções de agenda respondem **200**, filtrando o profissional bloqueado; criação simples e validação de destino das propostas usam **409 `SAIDA_APROVADA`**. A prévia da série responde **200** com `canCreate=false` e `issueCode=SAIDA_APROVADA` nas ocorrências afetadas; a confirmação revalida a série e responde **409 `SERIE_REVISAR`** se houver pendências. A aprovação invalida alternativas temporárias incompatíveis, nunca reservas confirmadas. Propostas invalidadas seguem o contrato de estado da proposta no aceite, sem garantia de retornar `SAIDA_APROVADA`.

Na data aprovada ou depois, o worker conclui automaticamente somente após resolução explícita de todos os atendimentos afetados: conclusão/falta, cancelamento ou remarcação/transferência aceita para destino compatível. A passagem do horário e uma proposta ainda pendente não resolvem o atendimento original. A conclusão encerra o vínculo e preserva histórico/atuação particular, sem novo clique do proprietário.

## Atuações, clientes e serviços

| Rota base                                             | Operações                                                                       | Regra de acesso                                                                                                                             |
| ----------------------------------------------------- | ------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------- |
| `/api/v2/empresas`                                    | GET/POST, GET por ID; espaços, vínculos, configurações e permissões em subrotas | Proprietário ou vínculo ativo no contexto solicitado. A empresa nasce sem assinatura ativa e não aceita reservas empresariais até ativação. |
| `/api/v2/convites-empresa`                            | GET `meus`/`empresa/{id}`; POST criar, aceitar, recusar e revogar               | Proprietário propõe para conta existente; convidado aceita/recusa. Aceite revalida períodos e ativação do vínculo.                          |
| `/api/v2/particular/clientes` e `/servicos`           | GET/POST e GET/PUT por ID                                                       | Apenas o cadastro de quem está autenticado.                                                                                                 |
| `/api/v2/empresas/{empresaId}/clientes` e `/servicos` | GET/POST e GET/PUT por ID                                                       | Visibilidade/edição conforme proprietário, vínculo, função e relação com o atendimento.                                                     |

Cliente novo: `{name,email,mobile}`; atualização acrescenta `active` obrigatório. Serviço novo: `{name,durationMinutes,price}`; atualização acrescenta `active`. Cada cliente e serviço pertence exclusivamente à pessoa ou empresa. Serviço empresarial pode pertencer a um profissional quando a empresa escolhe catálogo `PorProfissional`; `GET .../servicos/acesso` informa o direito da tela. Contratos completos em [clientes](agenda/sdd-v2-clientes-contextuais.md), [serviços](agenda/sdd-v2-servicos-contextuais.md) e [convites](empresas/sdd-v2-convites-horarios.md).

`canEdit` de serviço empresarial e PUT consideram a função vigente: proprietário da empresa, concessão atual de `CatalogoGerir` ou profissional ativo editando o próprio serviço em `PorProfissional`. Proprietário histórico que retorna como atendente sem concessão recebe `canEdit:false` e PUT 404. Edição/inativação não muda snapshots de reservas anteriores; propostas continuam exigindo aceite e revalidação conforme o [contrato G3](agenda/contrato-agenda-g3-catalogo-2026-10-05.md).

## Agenda contextual

| Rota base                                   | Operações                                                                                               | Condição principal                                                                                                                                 |
| ------------------------------------------- | ------------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------- |
| `/api/v2/particular/agendamentos`           | GET lista/detalhe/configuração; POST reserva e série; PUT configuração, cancelamento, conclusão e falta | Cliente/serviço da própria pessoa, futuro válido, período empresarial livre e cota mensal de 30. Mudança de horário exige proposta.                |
| `/api/v2/empresas/{empresaId}/agendamentos` | GET lista/detalhe/opções; POST reserva e série; PUT cancelamento, conclusão e falta                     | Empresa ativa, profissional com vínculo/período aceito e espaço da empresa; função para gerir cada atendimento. Mudança de horário exige proposta. |
| `GET /api/v2/minha-agenda?from=...&to=...`  | Leitura de até 31 dias                                                                                  | Próprios atendimentos particulares/empresariais e blocos contratados ativos, sem filtrar por outra pessoa.                                         |

Criação particular: `{customerId,serviceId,date,startTime}`. Criação empresarial acrescenta `professionalId`, `spaceId` e `confirmSimultaneous` quando a empresa permite uma exceção para o cliente. Série usa `POST .../serie/previa` seguido de `POST .../serie` com lista explícita de `occurrences`; nenhuma data é omitida silenciosamente. `PUT .../{id}/reagendar` responde 409 `PROPOSTA_OBRIGATORIA`, sem escrita; a mudança exige proposta e aceite conforme abaixo. Cancelar libera o horário; conclusão e falta só ocorrem após o início, exceto a conclusão particular com chegada registrada, descrita abaixo. A regra empresarial não muda. Preço e duração combinados ficam congelados na reserva. Ver [agenda particular](../historico/v2/primeiros-recortes/sdd-v2-agenda-particular.md) e [empresarial](../historico/v2/primeiros-recortes/sdd-v2-agenda-empresa.md).

**Agenda do profissional v1.0 em revisão** ([proposta](../propostas/contrato-agenda-expediente-bloqueios-status-2026-10-21.md)): a criação particular aceita `note` opcional (até 500) e o atendimento devolve `note`, `confirmedAtUtc` e `arrivedAtUtc`. `PUT .../{id}/confirmar` e `PUT .../{id}/chegou` (só no dia) marcam Confirmado e Em atendimento sem mudar o status; repetir qualquer um devolve a data já gravada, inclusive a chegada depois do dia; concluir antes do início exige chegada registrada. `GET/PUT /api/v2/particular/horario-atendimento` lê e grava até 2 intervalos por dia da semana, com padrão seg–sáb 09:00–19:00. `GET /api/v2/particular/bloqueios?from&to`, `POST` e `DELETE /{id}` gerenciam bloqueios; criar atendimento, série ou proposta sobre bloqueio responde 409 `HORARIO_BLOQUEADO`, e bloqueio sobre atendimento responde 409 `HORARIO_OCUPADO`.

## Comunicação em caixa local publicada para teste interno

| Rota                                                                  | Acesso                                            | Resultado                                                                                                                                                  |
| --------------------------------------------------------------------- | ------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `GET /api/v2/particular/comunicacao?pagina=1&status=Failed`           | Dono da atuação particular                        | Página de 25 mensagens; `status` opcional: `Queued`, `Captured`, `Failed` ou `Cancelled`.                                                                  |
| `GET /api/v2/empresas/{companyId}/comunicacao?pagina=1&status=Failed` | Proprietário ou vínculo com `AgendaGerir`         | Mesma página, restrita à empresa.                                                                                                                          |
| `POST .../comunicacao/{id}/reenviar`                                  | Mesmo direito de leitura                          | Recoloca somente falha persistente na fila local; 409 se o estado mudou.                                                                                   |
| `PUT .../comunicacao/{id}/destinatario`                               | Particular ou, na empresa, também `ClientesGerir` | `{email}` corrige o cadastro contextual e mensagens pendentes, depois recoloca a falha na fila; 400 para endereço inválido e 409 para estado incompatível. |

O item expõe tipo, estado, destinatário, assunto/corpo, horário previsto/capturado, tentativas e falha técnica segura. A lista não retorna mensagens de outra atuação. `Captured` significa **capturado na caixa de testes**, não entregue ao cliente. Reserva singular gera uma confirmação; série gera uma confirmação com as ocorrências; lembretes de 24h/1h são individuais quando ainda futuros. Cancelamento e remarcação interrompem jobs obsoletos. [Contrato detalhado](agenda/sdd-v2-comunicacao-local.md).

## Propostas de horário publicadas para teste interno

`GET/POST .../agendamentos/{bookingId}/propostas` nas atuações particular e empresarial consulta a última proposta (`{proposal: null}` quando vazia) ou cria alternativa `{date,startTime}` para o mesmo profissional/espaço. `POST .../propostas/revogar` libera a alternativa sem cancelar o original. A consulta pública por link individual acrescenta `proposal` com alternativa/prazo; `POST /api/v2/cliente/atendimento/proposta/aceitar` ou `/recusar` recebe `{token}` e decide uma única vez. O aceite invalida o link anterior, revalida disponibilidade e mantém o ID do atendimento. Tokens incorretos retornam 404, conflitos/expiração 409. A criação registra aviso somente na caixa local; `PUT .../reagendar` responde 409 `PROPOSTA_OBRIGATORIA`, sem escrita. Clientes da API devem mudar para proposta e aceite. [SDD e entrega](../evidencias/entrega-propostas-atendimento.md).

**Transferência empresarial publicada para teste interno em `7fad2e3`:** o `POST .../propostas` empresarial aceita também `professionalId` e `spaceId` opcionais. Omiti-los mantém o profissional e o espaço atuais do atendimento. Trocar profissional exige `AgendaGerir`, serviço ativo do catálogo centralizado e acordo aceito para o espaço/horário de destino; catálogo por profissional retorna 409 sem mudar a reserva. Os DTOs de proposta e a consulta pública acrescentam origem/destino e nomes; preço/duração do atendimento permanecem. O mesmo endpoint de aceite faz a transferência. [Contrato](agenda/sdd-v2-transferencia-atendimento.md) e [entrega](../evidencias/entrega-transferencia-atendimento.md).

## Link do cliente e operação

- `POST /api/v2/particular/agendamentos/{id}/link-cliente` ou `POST /api/v2/empresas/{empresaId}/agendamentos/{id}/link-cliente` emite token individual somente para operador autorizado. Emissão nova ou remarcação efetiva invalida o anterior.
- `POST /api/v2/cliente/atendimento/consultar` e `POST /api/v2/cliente/atendimento/cancelar` aceitam `{token}` sem login. Cancelamento aceita ainda `note` de até 500 caracteres. Token inválido/expirado retorna 404; transição concorrente retorna 409. As duas rotas têm limite por IP e não são cacheadas. Compartilhamento ainda é manual.
- `GET /api/operacao` e `/api/operacao/auditoria` exigem gestor de contas. Mostram estado de backup/monitor, contagem técnica e trilha de autoria sem pedidos de IA antiga.
- `GET /health/live` confirma processo; `GET /health/ready` confirma banco e migrations. Não aplicam migration automaticamente.

## Rotas retiradas no corte

`/api/agendamentos`, `/api/clientes`, `/api/servicos`, `/api/prestadores`, a disponibilidade do protótipo e `/api/assistente` deixam de estar mapeadas. Seus dados fictícios são retirados pela migration `RetireLegacyPrototype` após o corte operacional seguro. Autenticação, contas e operação continuam nas rotas compartilhadas acima. Código e documentação histórica da v1 permanecem no Git/ADR, sem servir como contrato da API atual.

## Acréscimos do piloto empresarial

DTO de empresa acrescenta `pilotoAtivo`, `operacaoHabilitada` e `podeGerirEspacos`; opções de agendamento acrescentam `pilotActive` e `operationEnabled`. Campos de assinatura preservam seu significado. Criação de empresa não aceita ativação pelo payload. A ativação é exclusivamente administrativa pela CLI descrita em operação.

Convites incluem `spaceName` nos períodos para explicar o acordo antes do vínculo; listagem/alteração de vínculo inclui `nome`. Auditoria operacional acrescenta `motivo` opcional, visível somente ao gestor global existente. Rotas e verificações de autorização permanecem as mesmas.

## Gestão empresarial publicada para teste interno

- `POST /api/v2/convites-empresa/empresa/{companyId}/proprio-profissional` recebe apenas `periods`. O servidor fixa pessoa e papel `Profissional`; o proprietário precisa aceitar o convite em `/meus` antes de atuar. A rota comum continua recusando autoatribuição.
- `PUT /api/v2/empresas/{companyId}/espacos/{spaceId}` recebe `{nome,ativo}`. Exige `EspacosGerir`, respeita a capacidade ao ativar e responde 409 ao tentar desativar espaço com atendimento futuro, convite vigente ou período aceito ativo. Nenhum atendimento é cancelado automaticamente.
- DTO de empresa acrescenta `podeGerirCatalogo`. A interface usa esse indicador para `PUT .../catalogo/configuracao`; `GET/PUT .../agenda/configuracao` mantém alteração exclusiva do proprietário. O servidor revalida as permissões.

## Auditoria particular operacional — V1.3

`GET /api/v2/particular/auditoria?limit=50&cursor=...`, autenticado/no-store, somente titular, sem requisito de plano. Página `{scope:"personal-operational",timeZoneId,queriedAtUtc,items,nextCursor}`; itens `{id,autorId,autor,acao,recursoTipo,recursoId,ocorridoEm}`, sem motivo livre/contatos. Allowlist exata e ResourceId associado ao recurso particular próprio, não ActorId sozinho; referências contaminadas recebem 409 `AUDITORIA_DADOS_INCONSISTENTES` sem página. Limite 1–100; 400 parâmetros/cursor inválidos ou alheios, 401 credencial inválida/revogada. Snapshot readonly por página, ordenação OccurredAt/Id DESC e revalidação final em conexão nova. [Contrato completo](auditoria/contrato-auditoria-particular-2026-10-05.md), [evidências e limites](../evidencias/entrega-auditoria-particular-2026-10-05.md). Não inclui auditoria empresarial/global, exportação ou relatório financeiro.

## Auditoria empresarial — contrato V1.2 integrado

`GET /api/v2/empresas/{companyId}/auditoria?limit=50&cursor=...`, autenticado/no-store, somente proprietário atual, sem requisito de assinatura/piloto/gestão global. Página companyId/companyName/timeZoneId/queriedAtUtc/items/nextCursor; item id/autorId/autor/acao/motivo/recursoId/ocorridoEm. Limite 1–100 (padrão 50), cursor contextual versão/instante UTC/Id, ordenação OccurredAt/Id DESC e snapshot por página. Cada página revalida dono; eventos sem EmpresaId não são inferidos. 401 anônimo, 404 sem propriedade, 400 parâmetros/cursor inválidos. Sem escrita ou edição/exclusão de histórico; a rota operacional global conserva AccountManager e seu alcance. [Contrato e validação pendente](../evidencias/entrega-auditoria-empresa.md).

## Continuidade de 02/10/2026 — séries e revisões de clientes

G1.2 usa as bases `/api/v2/particular/agendamentos/{bookingId}/serie/propostas` e `/api/v2/empresas/{companyId}/agendamentos/{bookingId}/serie/propostas`: GET `ocorrencias`, POST `previa` e POST na base. Cada ocorrência futura precisa de escolha explícita `keep`/`propose`; confirmação inclui o fingerprint da prévia e cria todas as propostas ou nenhuma. Cada cliente decide cada proposta pelo link individual existente; o original permanece válido. [Payloads, autorização e limites](agenda/plano-retomada-cloud-2026-10-02.md).

G2.1 usa `/api/v2/particular/clientes/revisoes` e `/api/v2/empresas/{companyId}/clientes/revisoes`: GET com `status=Pending|Different` e `cursor` opcional retorna até 50 pares e `nextCursor`; POST `/{id}/pessoas-diferentes` recebe `{fingerprint}` e confirma somente esse par. Lista e decisão são no-store, particulares próprias ou empresariais sob `ClientesGerir`/propriedade. EmpresaDto expõe `podeGerirClientes` para a guarda da interface; a API revalida o acesso. Cadastro urgente preserva seu DTO e não revela contatos ocultos. Sem rota de confirmação de unificação. [Contrato completo](agenda/plano-g2-pendencias-clientes-2026-10-02.md).

Exportação pessoal retorna formato 2 com `customerReviews`, conservando os campos anteriores, limites e snapshot/credencial final. [SDD](privacidade/sdd-v2-exportacao-pessoal.md).

### G2.2 — prévia autorizada de unificação (integrada readonly)

`POST /api/v2/particular/clientes/revisoes/{id}/previa-unificacao` e `POST /api/v2/empresas/{companyId}/clientes/revisoes/{id}/previa-unificacao` recebem `{fingerprint,survivorCustomerId,fields:{name,email,mobile,active}}`, com fonte `First|Second` explícita em cada campo. Titular/proprietário/ClientesGerir atuais consultam resultado proposto, diferenças, contagens de associações e conflitos; detalhes de agenda/financeiro e tokens não são projetados. Resposta no-store, snapshot PostgreSQL READ ONLY e revalidação do acesso após leitura. 400 para escolhas inválidas, 404 para recurso/acesso indisponível, 409 para revisão/fingerprint alterado ou referências inconsistentes. Não grava clientes/revisões/avisos/auditoria; fingerprint da prévia é resumo consultivo, não token de confirmação. [Contrato v0.1 e limites](agenda/contrato-paralelo-agenda-2026-10-05.md).

## Auditoria profissional temporal — consulta parcial

`GET /api/v2/empresas/{companyId}/auditoria-profissional?limit=50&cursor=...`: somente titular com vínculo atual Ativo/Profissional e cadeia aceita válida. Dono/Atendente/grants de agenda não substituem esse vínculo; saída retira acesso e reentrada usa nova raiz. Limite 1–100, cursor vinculado a pessoa/empresa/raiz, snapshot por página, ordenação UTC/ID decrescente e revalidação final. No-store/no-cache também em erros. 400 parâmetro/cursor inválido, 401 credencial inválida, 404 acesso ausente, 409 referências incoerentes.

Resposta `{scope:"professional-operational-partial",empresaId,agreementInvitationId,timeZoneId,queriedAtUtc,coverage:{included,excluded},items,nextCursor}`. Item `{id,acao,recursoTipo,recursoId,pessoaAfetadaId,agreementInvitationId,ocorridoEm,categoriaAutor}`. Sem nomes/IDs de terceiros, motivos, contatos ou valores. Ações de convites/acordo atual e criação com snapshot da raiz atual; transferências/propostas e outros eventos excluídos explicitamente. Vazio não comprova ausência de histórico. [Matriz/limites](auditoria/contrato-auditoria-profissional-2026-10-07.md).

## F1 — primeiro recebimento manual integrado

| Método e rota | Comportamento |
| --- | --- |
| `GET /api/v2/financeiro/recebimentos/atendimentos` | Lista autorizada por contexto, limite/cursor; campos e paginação no contrato. |
| `GET /api/v2/financeiro/atendimentos/{bookingId}/recebimento` | Prévia e condições atuais de leitura/declaração. |
| `POST /api/v2/financeiro/atendimentos/{bookingId}/recebimento` | Primeira declaração manual integral positiva após Concluido, com comando idempotente, expectativas e recebedor explícito. |
| `GET /api/v2/financeiro/recebimentos/comandos/{commandId}` | Reconcilia o comando do próprio ator sem presumir sucesso pela ausência de resposta. |

Cookie/Bearer e no-store; direitos/funções financeiros e credencial revalidados no servidor. Evento e auditoria são atômicos; replay idêntico retorna o resultado existente e payload diferente conflita. Preço zero, transferência profissional inclusive ida e volta, LegacyUnknown, correção/devolução e F2 ficam fora desta escrita. Não processa pagamento em provedor. [Payloads, códigos e limites v1.2](financeiro/contrato-f1-recebimento-manual-2026-10-07.md), [entrega](../evidencias/entrega-f1-recebimento-manual-2026-10-07.md).

**F1 v1.3 em revisão** ([proposta](../propostas/contrato-f1-forma-desconto-pix-resumo-2026-10-21.md)): o `POST` de recebimento aceita `paymentMethod` (`Pix`, `Credito`, `Debito`, `Dinheiro`) e `discountCents` opcionais, e a resposta acrescenta `paymentMethod`, `discountCents` e `receivedCents`. `GET /api/v2/financeiro/resumo?from&to` (até 31 dias, contexto particular) devolve recebido, a receber, agendado, faltas, totais por forma e por dia, lista a receber e movimentações. `GET/PUT /api/v2/financeiro/chave-pix` lê e grava a chave Pix do próprio usuário (1 a 77 caracteres, ou `null` para apagar).

## M2 — exceção pontual, opções/prévia integradas readonly

`GET /api/v2/empresas/{companyId}/agendamentos/excecoes/opcoes?date=YYYY-MM-DD` exige data explícita; `POST /api/v2/empresas/{companyId}/agendamentos/excecoes/previa` recebe o payload definido no contrato M2. Consultam somente o contexto e atuação autorizados, revalidam autoridade/fatos em snapshot readonly e retornam no-store. Não projetam termos/valores financeiros nem criam proposta, reserva, hold, comunicação ou fato persistente. Prévia não concede autoridade para a escrita futura. [Contrato v0.1](agenda/contrato-m2-excecao-pontual-2026-10-07.md), [entrega](../evidencias/entrega-m2-excecao-pontual-2026-10-07.md).

### M2 escrita v0.4 — implementação parcial em draft #82

Na candidata #82, `POST /api/v2/empresas/{companyId}/agendamentos/excecoes/propostas` recebe os campos estritos do contrato de escrita, incluindo commandId, previewDigest e confirmação explícita de simultaneidade. A transação Serializable relê a prévia e valida cliente/credencial/proprietário atuais; grava proposta AwaitingBoth, decisão Create e auditoria atômica, sem reserva, hold ou aviso. Mesmo comando/payload retorna o detalhe atual sem duplicar fatos; divergência retorna M2_COMANDO_DIVERGENTE, após conferir visibilidade atual. GET de detalhe e de comando são no-store; expiração/invalidação do detalhe são calculadas sem escrita. O comando só expõe Applied/Kind/ProposalId ao próprio ator com visibilidade atual, senão NotFound.

`GET /api/v2/empresas/{companyId}/agendamentos/excecoes/propostas` acrescenta lista readonly com status pending/closed ou omitido, limit 1–100 (padrão 50) e cursor opaco vinculado ao ator/empresa/filtro. Proprietário atual ou AgendaGerir lê toda a empresa; profissional ativo lê somente as próprias propostas, com autorização antes de ordenar/paginar. Pending usa estado persistido aguardando e início futuro, ordenado por StartsAtUtc/Id crescente; demais filtros usam CreatedAtUtc/Id decrescente. Invalidação lazy não muda o filtro persistido nem grava evento. Cada página usa snapshot próprio e revalida credencial/visibilidade atuais antes da entrega; não promete snapshot entre páginas.

`POST .../propostas/{proposalId}/recusar` e `POST .../propostas/{proposalId}/desistir` recebem commandId/factsDigest estritos. Somente partes atuais podem decidir: AgendaGerir/criador isoladamente não basta. Recusa exige lado ainda não aceito; desistência é livre antes de efetivar, inclusive sem aceite prévio. Estado, decisão e auditoria são atômicos e replay não duplica fatos. Comando autorizado que detecte início atingido ou invalidação estrutural confirma o terminal antes de responder 409 M2_PROPOSTA_EXPIRADA/M2_PROPOSTA_INVALIDADA; o comando recusado não ganha chave própria. Expire usa ator nulo/causal no início; Invalidate registra ator da detecção e causa nominal. Consultas posteriores conservam estado/causa persistidos, sem recalcular o histórico terminal.

`POST .../propostas/{proposalId}/aceitar-profissional` e `/aceitar-empresa` recebem commandId/factsDigest e exigem a parte atual da rota. Um aceite não vale pelo outro, inclusive com ambos os papéis na mesma pessoa. O final revalida disponibilidade com intervalo/preço/duração consentidos, e confirma reserva, snapshot financeiro pela data, decisões, eventos e aviso apenas local atomicamente. Erro reversível conserva o primeiro aceite; replay não duplica reserva/histórico/aviso. FinancialTermsState da proposta permanece histórico; diferença na captura exige versão aceita concreta e coerente do mesmo vínculo/raiz.

O worker candidato materializa expiração em lotes serializáveis de até 100 propostas, com causal no início, registro no processamento e autoria de sistema, sem aviso. Essa etapa não está integrada/publicada e ainda depende de revisão/gates de aceites/efetivação e não implementa consumidor profissional nominal ou UI de escrita. Prévia da candidata é m2-preview-v0.2 com digest, opções permanecem v0.1; a implementação integrada readonly descrita acima continua distinta. [Contrato M2 v0.4](agenda/contrato-m2-excecao-pontual-2026-10-14-v0.4.md), [estado e evidências](../../PROGRESS.md).
