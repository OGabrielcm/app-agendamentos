# Transferência empresarial de atendimento — recorte de mudanças v2

**Estado:** integrado em `7fad2e3` e publicado para teste interno em 29/09/2026; [evidências e limites](../../evidencias/entrega-transferencia-atendimento.md). Fonte: [regras aprovadas](../../produto/regras-negocio-v2.md) §§5, 7 e 10.1. Estende a [proposta de horário](sdd-v2-propostas-atendimento.md) já publicada, sem criar outro caminho de aceite.

## Resultado e escopo

Proprietário ou pessoa com `AgendaGerir` propõe transferir uma ocorrência futura para outro profissional, outro espaço e/ou horário **da mesma empresa**. O atendimento original continua confirmado enquanto o cliente decide pelo link individual. A alternativa reserva profissional, espaço e cliente durante a validade da proposta. Aceite revalida o acordo atual, a operação da empresa, serviço e disponibilidade; só então atualiza o mesmo atendimento, preservando preço/duração combinados e histórico. Recusa, revogação ou expiração liberam a alternativa. Profissional sem `AgendaGerir` continua podendo propor apenas outro horário para seu próprio atendimento, sem transferi-lo a colega.

Trocar **profissional** nesta fatia exige **catálogo centralizado** e serviço ativo compatível com o destino. Em catálogo `PorProfissional`, o serviço pertence a uma pessoa; trocar profissional exige escolher novo serviço e apresentar preço/duração ao cliente, o que entra em recorte próprio. A empresa ainda pode propor outro espaço para o **mesmo** profissional, se ele tiver acordo aceito para o destino. Não alterar preço ou duração por suposição. Não mover atendimento para outra empresa nem trocar cliente.

## Dados e invariantes

- `BookingChangeProposal.ProfessionalId/SpaceId` já representam o **destino** e participam das três exclusões GiST da reserva temporária. Acrescentar `OriginalProfessionalId/OriginalSpaceId` para manter autoria histórica depois do aceite. Na migration aditiva, preencher os registros anteriores com seus destinos (até agora eram sempre iguais à origem), conferir FKs e bloquear `Down` que perderia esse vínculo. O atendimento confirmado continua com o profissional/espaço originais até o aceite.
- Solicitação de empresa recebe `{date,startTime,professionalId?,spaceId?}`; IDs omitidos preservam o original. Mesmo horário é válido se profissional ou espaço mudar. Proposta sem qualquer alteração recebe 409. Os campos de destino não são aceitos na atuação particular.
- Criação e aceite usam transações serializáveis. O destino precisa de vínculo profissional ativo, convite aceito e período para aquele espaço/data/intervalo. O espaço precisa estar ativo. Exigir que o serviço da reserva pertença ao catálogo centralizado ativo; se o modo ou serviço mudar antes do aceite, rejeitar sem consumir proposta nem alterar original.
- `AgendaGerir` ou proprietário autorizam transferir. O cliente só decide com o token individual válido do atendimento; nenhuma autorização vem do payload. Após aceite, invalidar o link antigo e emitir novo apenas por operador autorizado. Auditoria registra proposta, decisão e transferência com IDs, contexto e horário, sem dados privados em texto.
- Aviso da proposta na caixa local descreve novo profissional/espaço/horário, sem token. O aviso de confirmação após aceite também precisa refletir o destino. Não afirmar envio de e-mail; WhatsApp permanece manual.

## Interface e contrato

Na visão empresarial da Agenda, operador com `AgendaGerir` escolhe profissional e espaço entre os períodos aceitos para a data. A tela mostra original e destino antes de criar proposta. A página pública do cliente mostra profissional/espaço de origem e destino e exige confirmação explícita para aceitar ou recusar. Estado vazio, falha, rede incerta e revogação seguem o componente de proposta existente. A visão particular e o profissional sem delegação mantêm o formulário simples de horário.

`GET/POST .../agendamentos/{id}/propostas`, `POST .../revogar` e os endpoints públicos de decisão permanecem; os DTOs acrescentam identidade e nome de origem/destino sem expor outras agendas. Contrato aditivo para esses campos; `PUT .../reagendar` continua 409. Versão publicada só muda após CI, ensaio em backup, smoke no domínio e restauração posterior.

## Critérios de aceite

1. Transferência com/sem mudança de horário em catálogo centralizado mantém original até aceite, preserva mesmo ID, cliente, serviço, preço e duração; depois libera profissional/espaço de origem.
2. Catálogo por profissional, alvo sem vínculo/período/espaço ativo, piloto inativo, usuário sem `AgendaGerir`, outra empresa e conflito de profissional/espaço/cliente retornam erro sem mutação.
3. Corridas proposta versus reserva comum e aceite versus alteração de vínculo/espaço não produzem dupla ocupação; duas decisões não consomem a mesma proposta.
4. Link mostra origem/destino e aviso local não inclui segredo. Recusa, revogação, expiração e cancelamento liberam a alternativa; histórico e auditoria permanecem.
5. Migration ensaiada em backup real restaurado, modelo EF sem drift, testes HTTP/PostgreSQL e navegador/CI aprovados, publicação sintética e backup pós-corte restaurado. Vault e relatório distinguem esta fatia do pacote completo.

Alteração de acordos, saída de vínculo, ausência, fechamento, catálogo por profissional com novo preço/serviço e comunicação externa continuam no [roadmap](../../planejamento/roadmap-execucao-v2.md).
