# Recorte v2: convites e horários contratados

Estado: contrato inicial da API publicado na base v2 5614a97. A branch do piloto acrescenta telas de convites/permissões e nomes dos espaços na resposta; ver sdd-v2-piloto-empresarial.md.

## Comportamento entregue

- O proprietário propõe um vínculo para uma **conta já existente e ativa**, identificada por e-mail. O papel pode ser `Profissional`, com um a 70 períodos semanais, ou `Atendente`, sem período nem espaço.
- Cada período profissional informa espaço da mesma empresa, dia da semana (`0` domingo a `6` sábado), início e fim no fuso da agenda. Os períodos de uma mesma proposta não se sobrepõem, mesmo que usem cadeiras diferentes.
- O convite vigora sete dias. Enquanto pendente, reserva os períodos do espaço contra outros convites; não bloqueia a agenda particular do convidado. Revogação, recusa ou expiração liberam a reserva. Um convite expirado aparece como `Expired` na listagem.
- O convidado vê somente seus convites e pode aceitar ou recusar. Só o proprietário lista ou revoga convites da empresa. O aceite revalida o espaço, outros períodos ativos e todos os agendamentos contextuais futuros da pessoa. Havendo conflito, retorna 409 e deixa o convite pendente para ajuste, sem cancelar nada.
- Após o aceite, a pessoa vira membro ativo e os períodos semanais bloqueiam novas marcações e remarcações **particulares** naqueles horários, mesmo sem cliente marcado na empresa. Horários fora dos períodos continuam livres. O vínculo guarda qual convite foi aceito para que uma futura saída possa desativar exatamente aquele conjunto de períodos.
- Se um vínculo encerrado for reativado por outro convite, as permissões delegadas antigas são removidas; o proprietário precisa concedê-las novamente.
- Criação e aceite usam transações serializáveis; falhas de serialização ou deadlock identificadas pelo PostgreSQL retornam 409 `CONCORRENCIA_REPETIR`, sem convite ou vínculo parcial. A auditoria registra autor, empresa e ação sem guardar o e-mail no texto do evento.

## Contratos HTTP

Todas as rotas exigem autenticação:

| Método e rota | Acesso | Resultado |
| --- | --- | --- |
| `POST /api/v2/convites-empresa/empresa/{id}` | Proprietário | Cria convite para conta existente; corpo: `email`, `role`, `periods`. |
| `GET /api/v2/convites-empresa/empresa/{id}` | Proprietário | Lista convites da empresa. |
| `GET /api/v2/convites-empresa/meus` | Convidado | Lista só os próprios convites. |
| `POST /api/v2/convites-empresa/{id}/aceitar` | Convidado | Revalida e ativa vínculo. |
| `POST /api/v2/convites-empresa/{id}/recusar` | Convidado | Libera a proposta. |
| `POST /api/v2/convites-empresa/{id}/revogar` | Proprietário | Libera a proposta. |

Exemplo de período: `{"spaceId":"<uuid>","dayOfWeek":1,"startsAt":"08:00","endsAt":"15:00"}`. Horários adjacentes são permitidos; o fim de um período não ocupa o começo do seguinte. A API não revela compromissos particulares à empresa: no conflito, informa apenas que a agenda está ocupada.

## Limites deste recorte

Não há envio de e-mail, criação de conta pelo link, termos financeiros no acordo, alteração de períodos, encerramento do vínculo, alocação do próprio dono como profissional nem criação de atendimento empresarial. A rota atual usa a caixa de convites da conta autenticada; o fluxo completo aprovado exigirá entrega por e-mail e primeiro acesso antes de ser considerado pronto. Horários contratados ainda não são protegidos contra inserções diretas no banco fora desta API; antes da agenda empresarial, adicionar proteção/ensaios para escrita concorrente entre todos os fluxos e reconciliação da agenda antiga. A empresa continua em rascunho sem assinatura ativa até existir cobrança.
