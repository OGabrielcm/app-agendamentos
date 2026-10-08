# Plano M4 — fechamento de uma data empresarial

**Versão implementada/testada M4.1:** `6683bbba0d8ea77cfbbc3da051d3efdc8a50f826`, após plano `7abab93`; sem integração/publicação. Decisões M4.2-4 abaixo permanecem abertas.


Execução M4.1 concluída localmente após este plano (`7abab93`), sem afirmar M4 completo. [Contrato/evidências](../../evidencias/entrega-previa-fechamento-data.md); [consolidado final](../../evidencias/relatorio-consolidado-rodada-noturna-2026-10-01.md). Passagem final 203 PostgreSQL, 23 Chromium simulados e seis jornadas reais; leitura sem schema/escrita. M4.2-4 conservam os contratos pendentes enumerados abaixo.


Checkpoint preservado: `3772ec9`, branch `feat/gabriel-rodada-noturna`, cópia gravável de 01/10/2026. Regras aprovadas em [§4.1](../../produto/regras-negocio-v2.md), [plano geral M4](../../planejamento/plano-rodada-noturna-2026-10-01.md) e [revisão das regras](../../evidencias/revisao-final-regras-v2.md). Fechamento é uma exceção de **uma data**, distinta do encerramento definitivo da empresa (V3). Somente código, testes, docs e commits locais; não tentar Library novamente.

## Programa M4 e sequência

1. **M4.1 inventário de prévia, executável agora:** dono escolhe uma data e consulta atendimentos ainda Agendado no contexto empresarial, snapshots combinados, profissionais/espaços, séries e propostas pendentes vigentes. Listar separadamente propostas dos atendimentos da data e propostas entrando nela com original em outra data. Consulta vazia continua válida. Não exige assinatura/piloto ativo para consultar compromissos.
2. **M4.2 confirmação persistente:** dono informa justificativa e confirma após prévia revalidada. Gravar fechamento e cancelar por fechamento em transação; bloquear reservas unitárias, séries, opções e propostas/criação/aceite na data. Manter estados terminais, outras datas e contexto particular. Requer contrato de confirmação/concorrência e tratamento dos casos abaixo antes de código.
3. **M4.3 resolução:** criar pendências urgentes/avisos individuais na caixa local e oferecer nova data/profissional com aceite do cliente. Não alegar envio externo nem efetuar ajuste financeiro automático. Definir o contrato da remarcação após cancelamento e os critérios de resolução antes de implementá-los.
4. **M4.4 reabertura:** operação autorizada/auditada libera novas marcações naquela data e conserva cancelamentos, propostas e pendências históricas. Não restaurar atendimentos automaticamente. Testar disputa de fechamento/reabertura/criação/proposta.

M4.2–4 permanecem planejados. O recorte de leitura não cria bloqueio persistente, cancelamento, comunicação, pendência de acerto, estado “fechado” ou ação de confirmar indisponível. Nenhum desses efeitos pode ser simulado como entrega.

## Critérios M4.1

- Exclusivo do proprietário atual. Membro com AgendaGerir, profissional, proprietário de outra empresa e acesso cruzado não obtêm inventário. Mesmo usuário continua sem acesso aos dados particulares de outros profissionais.
- Data obrigatória como DateOnly ISO; data ausente/inválida retorna 400. A consulta aceita data futura, atual ou passada apenas para inventário. Não inventa limite de antecedência nem retroatividade de fechamento.
- Considera **todos** os Agendado com Date igual à data selecionada, inclusive os já iniciados; aponta `hasStarted` com relógio UTC/fuso configurado. Horário passado não conclui automaticamente. Terminais ficam fora do impacto e intactos.
- Detalhes de atendimento usam nome/duração/preço combinados, não catálogo atual, e conservam SeriesId/SeriesIndex. Ordem estável por StartsAtUtc e ID. Não truncar lista nem expor link/token/contatos/financeiro.
- Propostas vigentes: Pending com ExpiresAtUtc maior que o instante consultado e atendimento original ainda Agendado. A origem e destino devem pertencer à mesma empresa. Destino externo à empresa ou referência contaminada recusa o inventário com 409, sem vazamento.
- `bookingProposals` lista as vigentes ligadas às reservas da data; `incomingProposals` lista as vigentes que propõem essa data a partir de atendimento em outra. As últimas não tornam o original um “cancelamento afetado”: ele permanece na sua data atual até aceite.
- Snapshot PostgreSQL RepeatableRead mantém empresa, atendimentos e propostas coerentes. DTOs explícitos; consulta não registra auditoria, toca entidades, invalida proposta, expira job ou altera cota.
- UI em Empresas, apenas no painel do proprietário, seguindo componentes/tokens existentes: campo de data e “Consultar prévia da data”; lista completa, fuso/instante e explicação de que é uma consulta. Mudança de data/empresa/sessão ou logout descarta resposta antiga. Sem escolha nova de UX além desse formulário existente de leitura.

Contrato: `GET /api/v2/empresas/{companyId}/fechamentos/previa?date=YYYY-MM-DD`. Retorna companyId/companyName/date/timeZoneId/queriedAtUtc, `bookings`, `bookingProposals`, `incomingProposals`. Não há fingerprint de confirmação ou POST nesta fatia. Erros 400 inválido, 404 empresa sem acesso/propriedade e 409 referência inconsistente; no-store.

## Decisões e contratos antes da escrita

- Se confirmação admitir hoje/passado: destino do Agendado já iniciado, sem concluir ou cancelar retroativamente em silêncio. A prévia informa esse fato e não decide por Gabriel.
- Como remarcar o atendimento já CanceladoPorFechamento: proposta ligada ao registro original ou nova reserva vinculada? Definir ID, snapshot/preço e estado até aceite, pois as propostas atuais exigem Agendado.
- Critérios para resolver pendência urgente quando cliente recusa, não responde ou decide não remarcar; registrar decisão explícita sem inventar prazo ou baixa automática.
- Proposta pendente que entra na data: definir invalidação/aviso do destino indisponível preservando o atendimento original de outra data; evitar cancelar esse original por engano. Isso é contrato de transição pendente, não desculpa para bloquear a consulta.

Justificativa obrigatória, confirmação pelo dono, bloqueio da data, e-mail individual e reabertura sem ressuscitar reservas já estão aprovados; não pedir nova aprovação dessas regras. Acerto financeiro é manual nesta versão, conforme as regras; falta de preço/fórmula não bloqueia M4.1.

## Implementação e verificação

Criar serviço/controller e componente de consulta isolados, sem mudar entidades/migrations ou os cancelamentos G1.1. Testes HTTP/PostgreSQL: owner-only inclusive AgendaGerir, outra empresa/particular, estados/date/fuso, mais de 100 reservas sem truncamento, snapshot com mudança concorrente, propostas entrando/saindo/vencidas/terminais, referências contaminadas e SQL somente SELECT/contagens idênticas antes/depois. Frontend: desktop/celular, vazio/erro, troca de data/empresa e resposta antiga descartada. Jornada com API/PostgreSQL reais somente sintéticos.

Gate: build Release, formatter .NET, unitários, suíte PostgreSQL com concorrência/schema, publish local, frontend Node/build/Prettier, Chromium simulado e real, revisão independente gpt-6.1-sol/high, links e docs/vault. Não contar mocks como inferência real. Fechar em commit local com estado M4.1 implementado/testado e M4.2–4 planejados, sem alegar M4 completo.
