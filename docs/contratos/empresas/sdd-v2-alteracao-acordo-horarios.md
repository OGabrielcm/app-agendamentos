# Alteração dos horários do acordo empresarial — recorte v2

**Estado:** código integrado na `main c4f7328`, ainda não publicado após [pausa de deploys do Railway](../../operacao/publicacao-acordo-horarios-pendente.md). Fonte: [regras aprovadas](../../produto/regras-negocio-v2.md) §§5 e 17.3. Acordos financeiros entram no pacote financeiro, sem inventar preço, comissão ou vigência retroativa.

## Resultado e limites

O proprietário propõe a **substituição integral** dos períodos semanais de um vínculo profissional ativo. A proposta vale sete dias; o profissional vê horários atuais e propostos e aceita ou recusa. A proposta pendente reserva os novos períodos contra terceiros, mas o acordo atual continua efetivo para agenda pessoal, empresa e espaços. Revogação, recusa e expiração liberam apenas a alternativa. A nova escala entra em vigor no aceite, sem alterar atendimentos passados, preço, duração, cliente ou serviço.

Atendimentos empresariais futuros do profissional que não cabem integralmente nos novos períodos e espaços ficam **pendentes de resolução**, com lista por data/horário/espaço. A proposta pode ser criada, mas o aceite retorna 409 `ATENDIMENTOS_PENDENTES` até a equipe transferir/remarcar cada atendimento com aceite do cliente ou cancelá-lo. Nada é movido/cancelado automaticamente. Atendimentos particulares ou de outras empresas que colidam com os novos horários também impedem o aceite, sem revelar seus clientes à empresa. O profissional pode decidir apenas depois de ver a proposta; uma decisão concorrente revalida todo o estado no servidor.

Este recorte mantém o papel `Profissional` e as permissões já delegadas. Mudança de papel, termos financeiros, saída do vínculo e exceção pontual fora do acordo não são inferidas de uma mudança semanal. O proprietário da empresa que também atende usa o mesmo fluxo para o próprio vínculo, com aceite explícito.

## Modelo e invariantes

- Reutilizar `CompanyInvitation` e `ContractedPeriod`: a proposta de alteração tem `ReplacesInvitationId` opcional apontando para o convite aceito atual. O conjunto de períodos da proposta é completo; não há atualização in-place dos períodos anteriores. FK restritiva e índice no novo campo preservam rastreabilidade. Os convites históricos existentes recebem `null` na migration aditiva; o `Down` é bloqueado por perda da cadeia histórica.
- Só um convite pendente válido pode substituir o mesmo acordo. Ao aceitar, conferir que o vínculo continua ativo, profissional, na mesma empresa e apontando exatamente para `ReplacesInvitationId`. Marcar o acordo anterior `Superseded` e apontar o vínculo para a proposta aceita na mesma transação serializável. Se houve outra troca ou saída, responder 409 sem escrita.
- Nas verificações de espaço/profissional, excluir somente o acordo que esta proposta substituirá e a própria proposta; todos os demais convites pendentes e vínculos ativos continuam protegidos. Revalidar espaço ativo, horários de outras empresas e reservas particulares/externas no aceite.
- Convite aceito anterior permanece histórico, sem apagar períodos. A lista e a auditoria distinguem proposta de alteração, aceite e acordo substituído. Permissões do vínculo permanecem, pois o papel não muda.
- Um atendimento empresarial futuro é compatível somente quando um período novo cobre **todo** o intervalo no **mesmo espaço** e dia da semana. Reservas pendentes de cliente ainda não aceitas não contam como resolução; o atendimento original continua confirmado. A consulta de impacto expõe apenas ID, data, horário e espaço dos atendimentos daquela empresa/profissional para proprietário e convidado.

## API e interface

- `POST /api/v2/convites-empresa/empresa/{companyId}/profissionais/{professionalId}/alteracao-horarios` (proprietário): `{periods:[{spaceId,dayOfWeek,startsAt,endsAt}]}`; retorna convite pendente com origem e proposta. IDs de empresa/profissional vêm da rota e são conferidos no servidor.
- `GET /api/v2/convites-empresa/{invitationId}/atendimentos-afetados` (proprietário ou convidado enquanto seu vínculo/acordo anterior estiver ativo): lista dinâmica de atendimentos futuros incompatíveis, sem dados de outros contextos. Após saída ou troca do vínculo, o antigo profissional recebe 404.
- Rotas existentes de `aceitar`, `recusar`, `revogar`, `meus` e lista da empresa são reutilizadas. DTO acrescenta `replacesInvitationId` e `previousPeriods`; convite antigo passa a mostrar `Superseded` após novo aceite.
- Em **Empresas → Convites da empresa**, o dono parte do acordo aceito e edita o conjunto completo de períodos; a proposta fica identificada como alteração. Em **Convites recebidos**, o profissional compara antes/depois e vê os atendimentos pendentes. A interface orienta usar a Agenda para resolver cada um antes do aceite. Estados vazio, carregamento, erro e rede incerta seguem os componentes existentes.

## Critérios de aceite

1. Proposta aceita sem atendimentos afetados troca só os períodos atuais; até o aceite, agenda particular/empresarial segue o acordo anterior. Recusa, revogação e expiração não alteram vínculo.
2. Redução/mudança com reserva futura afetada permite propor, mas bloqueia aceite até resolução explícita; lista de impacto diminui após transferência/aceite do cliente ou cancelamento. O mesmo atendimento não é apagado nem movido por alterar acordo.
3. Conflitos com espaço, período de outra empresa, atendimento particular e duas decisões/propostas concorrentes retornam 409 sem estado parcial. Usuário sem propriedade, outro profissional ou outra empresa recebe 404/403 conforme o contrato existente.
4. Migration é ensaiada em backup restaurado, modelo EF sem drift, testes HTTP/PostgreSQL e navegador/CI passam; publicação interna tem smoke sintético, backup pós-corte e monitor. Relatório/vault distinguem este recorte dos termos financeiros e da saída do vínculo.
