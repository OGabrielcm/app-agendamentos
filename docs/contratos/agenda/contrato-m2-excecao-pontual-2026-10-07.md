# M2 — exceção pontual fora do acordo empresarial

Contrato v0.1; API `m2-preview-v0.1`. Dev #01, 07/10/2026, America/Fortaleza. Contrato publicado para revisão antecipada; escrita condicionada às decisões e à revisão descritas abaixo. A primeira entrega implementa apenas a prévia real readonly.

## Base efetiva e composição

Base obtida por fetch: `f56c94dafd2b0c6ad6466cf32d6d6f5c2df5e8b8`. A PR #44 está integrada nesse SHA, com fonte revisada `b9cb16d8821fa6a90a9cd0211bddc67ac6a77c4f` e fundação #42/`e87bdaa337eed71342d9615d0720722a65787ebd`. Reviews, comentários gerais/de linha e CI pós-merge `37614417598` consultados: verify/frontend aprovados. As anotações antigas de #44 aberta/MERGE HOLD conservam a data; não representam o estado desta base. Integração no GitHub não comprova publicação/schema de produção, que continuam em janela própria.

G3 catálogo/snapshots #46 está integrado em `36e493d2d1acfdad966e7870ccfb161d3758eea7`; séries #41 também estão na base. Não reaplicar o P2 do parser. Direitos, termos versionados, raiz do acordo e capturas financeiras são consumidos da main; nenhuma dependência de branch financeira ou de auditoria temporal não integrada.

Branch `feat/cloud-agenda-m2-2026-10-07`, no checkout existente, sem worktree/reset/force-push. Branch G3 anterior e commits preservados. Subagentes de implementação configurados explicitamente com `gpt-6.1-sol`, `reasoning_effort=ultra`; isso comprova a configuração solicitada, não uma identidade interna de execução.

Fontes: [regras v2](../../produto/regras-negocio-v2.md), [plano M2/M3/M4](../../planejamento/plano-rodada-noturna-2026-10-01.md), [protocolo cloud](../../planejamento/protocolo-revisao-cloud-2026-10-05.md), [direitos/condições v0.2](../financeiro/contrato-paralelo-financeiro-planos-2026-10-05.md), [termos/capturas v1](../financeiro/contrato-termos-monetarios-snapshot-2026-10-05.md) e [revisão final #44](../../evidencias/revisao-pr44-2026-10-05.md).

## Limite desta entrega

A pessoa consulta um atendimento empresarial prospectivo fora do horário ou espaço do acordo habitual do profissional. A prévia apresenta contexto, profissional, espaço, serviço, duração/preço atuais, data/horário/fuso, acordo vigente, impedimentos e dois aceites necessários.

Não recebe cliente ou reserva existente. Não confirma atendimento, cria proposta, guarda horário, altera acordo recorrente, gera avisos ou escreve auditoria. Alterar uma reserva confirmada permanece no fluxo de proposta/revalidação e confirmação do cliente quando aplicável. Ausência M3 e fechamento M4 são recortes próprios.

`canPrepareException=true` significa apenas que os fatos consultados permitem preparar uma futura proposta de exceção. Não autoriza confirmação nem constitui consentimento. `reservationCreated` é sempre `false`; ambos os aceites são sempre necessários e ainda não recebidos.

## Autoridade atual e futura

| Ator com acesso vigente                                               | Consultar prévia                | Iniciar futura proposta         | Decidir pelo profissional             | Decidir pela empresa                                                                 |
| --------------------------------------------------------------------- | ------------------------------- | ------------------------------- | ------------------------------------- | ------------------------------------------------------------------------------------ |
| Proprietário atual                                                    | Profissionais atuais da empresa | Previsto no contrato de escrita | Não, salvo ser o próprio profissional | Previsto, com aceite explícito                                                       |
| Membro ativo com `AgendaGerir` atual                                  | Profissionais atuais da empresa | Previsto no contrato de escrita | Não, salvo ser o próprio profissional | Grant genérico não substitui consentimento; delegação decisória precisa ser revisada |
| Profissional ativo com acordo aceito                                  | Somente para si na empresa      | Previsto para si                | Previsto, com aceite explícito        | Não por ser profissional                                                             |
| `AgendaCompletaLer`, catálogo/espaços ou funções financeiras isoladas | Não concedem esta prévia        | Não inferido                    | Não inferido                          | Não inferido                                                                         |
| Vínculo inativo, saída efetiva ou proprietário histórico              | Não por histórico               | Não                             | Não                                   | Não                                                                                  |

Iniciar não conta como aceite automático. O contrato de escrita deverá definir a autoridade empresarial atual sem inventar grant nem conceder aprovação pela propriedade histórica. Os dois consentimentos representam partes distintas; eventual ator que reúna papéis não autoriza dupla decisão implícita. Aceite de termos financeiros não equivale a aceite M2.

Conta, sessão/credencial, propriedade/grant atual e vínculo são validados na leitura e novamente antes de devolver os dados. Saída aprovada impede a data afetada. Ausência de direitos vigentes não vira autorização pela assinatura legada/piloto histórico; usa-se a política de direitos integrada. Nenhum detalhe de outra empresa, agenda particular ou cliente acompanha um impedimento global.

## API readonly

`GET /api/v2/empresas/{companyId}/agendamentos/excecoes/opcoes?date=YYYY-MM-DD`

Retorna opções próprias desta funcionalidade, independentes de haver período contratado no dia. Campos:

- `contractVersion`, `companyId`, `canPreview`, `operationEnabled`, `timeZoneId`;
- `professionals`: `id`, `name`, `membershipId`, `currentInvitationId`, `rootInvitationId`;
- `spaces`: `id`, `name`, somente espaços ativos no contexto;
- `services`: `id`, `name`, `professionalId` opcional, `durationMinutes`, `price`, respeitando catálogo centralizado/por profissional e atividade.

Sem direitos operacionais, `canPreview=false` e opções vazias. Falta de autoridade retorna 404. As opções não abrem consulta de catálogo particular/outro contexto. O consumidor deve descartar opções/resultados ao mudar contexto, data ou identidade da requisição.

A data das opções pode ser o dia atual ou futuro; o POST exige instante futuro. `operationEnabled` vem da política integrada e permite explicar a recusa operacional. Consulta direta com direitos inativos mantém 200 com impedimento `ASSINATURA_INATIVA`, sem autorizar proposta. Revalidação de fatos alterados pode responder `PREVIA_EXCECAO_DESATUALIZADA` (409).

`POST /api/v2/empresas/{companyId}/agendamentos/excecoes/previa`

Entrada estrita: `professionalId`, `spaceId`, `serviceId`, `date`, `startTime`. Não aceita identificador de cliente, reserva, preço, duração, aceite, flag de bypass nem campo financeiro. Duração/preço vêm do serviço atual autorizado, prospectivamente.

Datas usam `YYYY-MM-DD`; horários retornados seguem o conversor integrado `HH:mm`, com precisão de minuto. Instantes de consulta permanecem UTC com informação de fuso da agenda separada.

Saída:

- `contractVersion`, `companyId` e IDs/nomes do profissional, espaço e serviço;
- `durationMinutes`, `price`, `date`, `startTime`, `endTime`, `timeZoneId`, `previewedAtUtc`;
- `agreement`: `membershipId`, `currentInvitationId`, `rootInvitationId` e `periods` (`spaceId`, `spaceName`, `dayOfWeek`, `startsAt`, `endsAt`) do convite aceito atual, ordenados por dia/horário/espaço;
- `withinAgreement`, `canPrepareException`, `financialTermsState` (`Known` ou `Unknown`);
- `conflicts`: códigos e mensagens genéricas, sem IDs/nomes/valores de terceiros;
- `approvals.professional` e `approvals.company`: `required=true`, `accepted=false`;
- `reservationCreated=false`.

`withinAgreement` exige período aceito que contenha o intervalo integral no espaço selecionado. Intervalo já coberto é reserva comum, não exceção, e deixa `canPrepareException=false`. Estar fora do acordo não encerra a validação dos demais conflitos.

A UI mostra a escala habitual consultada e guarda os identificadores completos num detalhe opcional. A escala representa o acordo aceito atual, inclusive referência a espaço que se tornou inativo; não recalcula o acordo nem altera suas referências.

| Resposta | Significado                                                                                                           |
| -------- | --------------------------------------------------------------------------------------------------------------------- |
| 200      | Consulta válida, inclusive com impedimentos e `canPrepareException=false`                                             |
| 400      | Payload/data/horário inválidos, passado, segundos, intervalo que atravessa o dia ou horário local ambíguo/inexistente |
| 404      | Sem autoridade atual, referência fora do contexto ou identidade não visível                                           |
| 409      | Profissional/acordo indisponível, saída aprovada ou elegibilidade alterada durante a leitura                          |
| 401      | Credencial ausente/revogada conforme autenticação vigente                                                             |

Respostas sem cache (`Cache-Control: no-store`). A UI não apresenta dados antigos depois de erro, troca de contexto/data/campo ou resposta atrasada.

## Conflitos e consistência

Ler um snapshot consistente PostgreSQL com `RepeatableRead` e `SET TRANSACTION READ ONLY`, usando `AsNoTracking`. Revalidar credencial/autoridade e referências atuais em contexto novo antes do retorno. Mudança de vínculo/acordo/serviço/espaço/saída/direitos pode recusar a leitura; isto não torna a prévia uma trava ou garantia futura.

Na revalidação final, opções e prévia devem comprovar que o convite atual devolvido ainda é o `AcceptedInvitationId` do vínculo e está `Accepted`, além da raiz financeira. Aceite de emenda entre a materialização do vínculo e a releitura pelo resolvedor conserva a raiz, mas torna a escala antiga superseded: retornar 409 sem seus dados, mesmo quando a raiz é idêntica. A condição financeira da raiz não substitui essa verificação do acordo semanal atual.

Verificar sobreposição do profissional globalmente, incluindo agenda particular e outras empresas, e do espaço empresarial. Considerar reservas individuais e ocorrências de séries, propostas de alteração válidas que guardam horário e períodos contratados aceitos. Convites pendentes ainda válidos guardam somente o espaço empresarial; não criam bloqueio global do profissional antes do aceite, conforme o contrato de convites integrado. A própria contratação vigente do profissional pode ser ultrapassada somente como objeto da exceção; contratação/convidado de terceiro no espaço e acordo de outra empresa do profissional continuam impedimentos. Não revelar a origem privada desses impedimentos.

A prévia não cria hold. Uma eventual escrita deverá repetir a validação completa no segundo aceite em transação, com proteção concorrente contra dupla confirmação e conflitos, atomicidade/rollback e resposta determinística para disputa. Um resultado anterior positivo não basta.

## Acordo, termos e fatos financeiros

Vincular ao membro profissional atual e à cadeia aceita de `AcceptedInvitationId`. Emenda semanal conserva raiz; saída/reentrada inicia raiz nova. Raiz/cadeia quebrada ou estado não aceito não permite preparar exceção. Usar o resolvedor integrado `FinancialTermsService.ResolveForBookingAsync` internamente, sem abrir a API sensível a `AgendaGerir`.

Versão aceita é selecionada pela data do atendimento. `financialTermsState=Known` requer versão vigente com representação monetária conhecida; ausência de versão ou versão sem valores é `Unknown`, nunca zero nem aprovação de ausência. A prévia informa apenas esse estado, sem valores monetários do acordo, ID da versão financeira ou `RequiresAbsenceApproval`. Consulta de valores permanece nos grants exatos do contrato financeiro.

Preço/duração mostrados são prospectivos do catálogo atual; não são captura persistida. Na futura marcação, congelar preço do serviço e capturar versão financeira por data do atendimento atomicamente, usando o contrato #44. Catálogo/novos termos não recalculam reservas/capturas anteriores; não gerar recebimentos, despesas, acertos ou calcular comissão/aluguel nesta funcionalidade.

## Contrato de escrita a revisar

Os dois aceites explícitos, em ambas as ordens, e revalidação final de profissional/espaço já foram aprovados por Gabriel. A fase readonly não implementa estes estados/transições:

| Estado proposto                      | Fato representado                                                                      |
| ------------------------------------ | -------------------------------------------------------------------------------------- |
| Rascunho                             | Dados ainda não propostos; nenhuma reserva                                             |
| Aguardando ambos                     | Proposta registrada, nenhum aceite                                                     |
| Aguardando profissional/empresa      | Uma parte aceitou os fatos exatos                                                      |
| Efetivada                            | Dois aceites e revalidação atômica bem-sucedida; vínculo único à marcação resultante   |
| Recusada                             | Uma parte recusou antes da efetivação                                                  |
| Cancelada / expirada / desatualizada | Destino condicionado às decisões abaixo; não liberar reserva confirmada por inferência |

Fatos propostos imutáveis: empresa, membro/profissional, acordo atual/raiz, espaço, serviço e representação prospectiva, data/intervalo/fuso, autor, instante e versão do contrato. Aceites deverão registrar parte, decisor com autoridade vigente, instante, versão da proposta e evidência dos fatos aceitos. Alterar fatos não reaproveita aceites; mudança de elegibilidade precisa de resolução explícita/revalidação. Preservar histórico de decisões, raiz original, resultado e referências financeiras reais.

Pontos para auditoria temporal Dev #03: proposta criada, decisão de cada parte, desistência/expiração, invalidação na revalidação, efetivação e ligação à reserva/snapshot. Registrar ator/parte/instante/estado anterior e posterior/contrato/acordo, sem expor dados privados em contexto diverso. Nenhum consumidor de branch não revisada ou lançamento de auditoria é implementado na prévia.

## Decisões críticas pendentes

Pergunta enviada a Gabriel nesta retomada; revisão solicitada na PR. Ausência de resposta não aprova regras. Proposta concreta:

| Decisão                     | Proposta                                                                           | Alternativa e impacto                                                                                          |
| --------------------------- | ---------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------- |
| Prazo/expiração             | Expirar no início do horário pretendido                                            | Prazo fixo configurado pode encerrar antes; exige definir duração e tratamento perto do atendimento            |
| Desistência após um aceite  | Qualquer parte pode desistir até o segundo aceite; mudar dados exige novos aceites | Tornar primeiro aceite irrevogável exige definir resolução/abandonos e responsabilidade                        |
| Reserva temporária pendente | Não guardar horário; decidir disputa na revalidação final                          | Hold exige prazo, liberação, concorrência e prioridade; pode bloquear outras marcações sem duplo consentimento |

As 24 horas de propostas de alteração de reserva não são uma decisão M2. A representação de delegação do decisor empresarial deve ser revisada antes da escrita; permissão genérica não substitui consentimento.

Avançar para escrita somente quando contrato revisado e decisões críticas recebidas. Até lá, entregar prévia funcional, UI, testes e inventário, com ponto de retomada explícito. M3 receberá contrato próprio após esta entrega; M4 conserva quatro decisões do plano.

## Verificação e arquivos compartilhados

Baseline antes de código: build Release da main, recorte PostgreSQL de reservas/acordos/saídas/propostas/séries/catálogo/capturas e frontend build/formatter/Node. Ao entregar: gates obrigatórios da main, PostgreSQL real dedicado, desktop/celular com API real pelo runner isolado #47, inspector independente e inventário antes/depois de toda consulta.

Casos: isolamento empresa/particular; atual proprietário/grant/profissional próprio; credencial/grant revogados durante leitura; saída aprovada; conta/acordo/raiz inválidos; datas/horários; serviço/espaço inativos; direitos vigentes/inativos; conflitos globais de profissional/espaço, séries/propostas; Known/Unknown por data/raiz sem vazamento monetário; resposta atrasada descartada; inventário de todas as tabelas preservado, incluindo contratos, propostas, reservas, avisos, auditoria e snapshots.

Concentrar backend/controlador/DTOs/testes em arquivos M2 novos. Conexões compartilhadas previstas: uma inscrição DI em `Program.cs` e painel em `ContextCalendarPage.tsx`; sem refatorar reservas/propostas gerais, DTO antigo, `DbContext`, schema/migration ou navegação global. Docs centrais/vault só recebem ponte atual para este contrato/entrega, preservando históricos. Mudanças compartilhadas serão apontadas na PR para composição pelo orquestrador.

Artefatos/logs/manifestos/dados sintéticos ficam em `work/`, fora do Git; relatório final conterá somente evidência sanitizada. Sem IA real, e-mail externo, QA global, produção manual, gastos, dependências de produção ou novos comentários no código. Merge e fechamento permanecem exclusivos do orquestrador.
