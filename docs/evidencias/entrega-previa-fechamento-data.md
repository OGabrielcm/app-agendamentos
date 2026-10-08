# Prévia de fechamento de uma data empresarial — M4.1

Implementada e testada em **`6683bbba0d8ea77cfbbc3da051d3efdc8a50f826`**, somente na branch local `feat/gabriel-rodada-noturna`, sobre checkpoint preservado `3772ec9`. Plano de execução registrado antes do código em `7abab93`: [plano M4](../contratos/agenda/plano-m4-fechamento-data-2026-10-01.md). Não há integração, publicação ou confirmação de fechamento nesta fatia.

## Comportamento e contrato

`GET /api/v2/empresas/{companyId}/fechamentos/previa?date=YYYY-MM-DD`, autenticado e exclusivo do proprietário atual, retorna `companyId`, `companyName`, `date`, `timeZoneId`, `queriedAtUtc`, `bookings`, `bookingProposals` e `incomingProposals`. Consulta não exige assinatura ou piloto ativo; membro com AgendaGerir não recebe o inventário. Data ausente/inválida: 400; empresa alheia: 404; referências inconsistentes: 409 `PREVIA_INCONSISTENTE`. Resposta no-store, sem POST.

`bookings` inclui todos os Agendado da data empresarial selecionada, em ordem StartsAtUtc/ID, sem limite artificial de 100. Nome/duração/preço são os snapshots do atendimento; profissional/espaço e SeriesId/SeriesIndex preservam contexto e recorrência. `hasStarted` sinaliza os já iniciados; nem passado nem catálogo inativo alteram estados. Terminais e outras datas ficam intactos.

Propostas vigentes têm estado Pending, validade maior que o instante consultado e original ainda Agendado. `bookingProposals` lista as ligadas aos atendimentos da data; `incomingProposals` lista as que propõem essa data a partir de outro dia. O original dessas últimas permanece na sua data até aceite. A consulta considera candidatos vinculados pela proposta **ou pelo atendimento**, verifica CompanyId/referências e recusa contaminação sem ocultar a proposta nem vazar dados alheios.

Serviço `Companies/CompanyClosurePreviewService`, controller dedicado e registro DI; leituras AsNoTracking em transação PostgreSQL RepeatableRead. DTOs explícitos não incluem e-mail/celular, links/tokens, credenciais ou financeiro. Sem SaveChanges, auditoria, fila, alteração de cota, entidades ou migration. UI `CompanyClosurePreview` em Empresas, somente no painel do dono, apresenta listas, fuso/instante, vazio e erros; aborta/descarta resposta após mudança de data/empresa/API/desmontagem. Sessão/logout seguem o lifecycle existente. Componentes, cores e tipografia do DESIGN preservados.

## Verificação e revisão

Evidências da passagem final em `work/evidence/m4-final-*`: Release zero avisos/erros, formatters, publish local, unitários, suíte completa PostgreSQL incluindo schema/concorrência, frontend Node/build, Chromium simulado e real, avaliador HTTP sintético. Contadores e commits exatos no [relatório consolidado](relatorio-consolidado-rodada-noturna-2026-10-01.md).

17 casos novos PostgreSQL cobrem proprietário/permissões/outro contexto, fuso/data/estados/snapshots, 105 atendimentos, propostas saindo/entrando/vencidas/terminais, snapshot sob alteração concorrente, SQL somente SELECT e referências contaminadas inclusive CompanyId. Seis cenários simulados verificam desktop/celular, instante, ausência de escrita, vazio/409/reconsulta, respostas antigas e profissional sem controle. Duas jornadas novas com API/PostgreSQL reais criam registros sintéticos e propostas nos dois sentidos, comparam atendimentos antes/depois e verificam UI desktop/celular sem interceptar respostas. Capturas inspecionadas; QA próprio encerrado.

`padroes/agentes.md` orienta exploração/revisão independente; agente `gpt-6.1-sol/high` apontou CompanyId contaminado omitido e instante ausente na UI. Ambos corrigidos, testes acrescentados e diff reconferido sem outro defeito concreto. Review foi leitura; testes foram executados pelo agente principal. Mocks e avaliador não são inferência real. CI remoto e revisão humana não executados.

## M4 que permanece planejado

M4.2: confirmação pelo dono com justificativa/prévia revalidada, fechamento persistente e cancelamentos atômicos, bloqueio das reservas/séries/opções/propostas/aceite. M4.3: pendências urgentes e avisos individuais em caixa local, remarcação com aceite. M4.4: reabertura auditada sem restaurar cancelados. São uma data empresarial; não encerramento definitivo V3.

Contratos indispensáveis antes de escrita: destino dos Agendado já iniciados se permitir fechamento hoje/passado; remarcação de CanceladoPorFechamento (original versus nova reserva vinculada, ID/snapshot/estado); resolução da pendência quando recusa/silêncio/sem remarcação; invalidação/aviso de propostas entrando na data preservando o original de outro dia. Não se inventaram prazos, baixa automática ou preço. Justificativa, autoridade do dono, bloqueio, comunicação individual, reabertura sem restauração e financeiro manual já estão aprovados. M4.1 não depende dessas escolhas; o pacote M4 não foi declarado completo.
# Revisão contextual posterior — 01/10/2026

Correção local sobre a madrugada enviada em `3e0d22b`: validar o profissional de cada reserva/proposta como dono ou vínculo não pendente da própria empresa, antes de projetar nomes e no mesmo snapshot. Vínculos encerrados continuam no histórico; profissional de outra empresa/pessoa sem vínculo retorna PREVIA_INCONSISTENTE (409). Quatro casos acrescentados: contaminação de reserva/proposta, encerrado com reserva passada sem proposta e futura com proposta válida. Compilados/revisados estaticamente; execução PostgreSQL ainda bloqueada pelo Docker instalado indisponível. Gates abaixo pertencem à versão noturna anterior e não comprovam a correção nova. Sem schema/escrita/publicação.
