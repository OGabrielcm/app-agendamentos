# Propostas de mudança de atendimento — primeiro recorte de resolução v2

**Estado:** primeira fatia publicada para teste interno em `07e4298`; [entrega e evidências](../../evidencias/entrega-propostas-atendimento.md). Fonte de negócio: [regras aprovadas](../../produto/regras-negocio-v2.md) §§7, 9 e 10.1. Este recorte trata uma ocorrência futura por vez, mantendo cliente, serviço, profissional e espaço; transferência de profissional, alteração de acordo, saída, ausência e fechamento são fatias posteriores do mesmo pacote.

## Resultado observável

Uma pessoa autorizada propõe outro dia/horário para um atendimento ainda possível. O original continua confirmado. O horário alternativo fica reservado por até 24 horas, sem ultrapassar o início mais próximo entre o original e a alternativa. A página individual do cliente mostra as duas opções e permite **aceitar** ou **recusar** explicitamente. A equipe pode revogar uma proposta errada. Aceite revalida disponibilidade, vínculo e cota e só então altera o atendimento original; recusa, revogação ou expiração liberam a alternativa e mantêm o original. O cliente não tem conta. O link individual existente continua sendo compartilhado manualmente, sem envio de e-mail real.

Nenhuma proposta confirma automaticamente a nova reserva. A interface da equipe identifica a pendência e não apresenta o horário alternativo como atendimento confirmado. A criação gera aviso na caixa de testes local, vinculado à proposta, sem e-mail externo ou link secreto no texto. Cada decisão é auditada sem atribuir ao cliente uma conta que ele não possui.

## Persistência e concorrência

- `BookingChangeProposal` referencia o atendimento original e guarda contexto, cliente, profissional, espaço, intervalo alternativo UTC/local, horário original observado, expiração, estado (`Pending`, `Accepted`, `Rejected`, `Expired`, `Invalidated`) e timestamps de decisão. Uma proposta pendente por atendimento, por índice único parcial. Histórico não é apagado.
- A proposta pendente é a reserva técnica do horário alternativo. Exclusões GiST parciais impedem duas propostas pendentes para o mesmo profissional/espaço/cliente incompatível. Ao criar/remarcar atendimentos, a transação serializável consulta propostas pendentes não expiradas; ao criar/aceitar proposta, consulta atendimentos e outras propostas. Uma disputa entre as duas tabelas deve terminar em sucesso de apenas uma escrita, ou 409 para repetir. Não usar apenas validação em memória ou prévia de UI como garantia.
- Prazo: `min(agora + 24h, início do atendimento original, início da alternativa)`. Proposta cujo prazo já venceu não nasce. Worker próprio expira propostas vencidas; os caminhos de escrita também ignoram/encerram as expiradas antes de reservar outra alternativa. Índice parcial por estado e expiração sustenta a limpeza.
- Aceite usa transação serializável, trava a proposta e revalida o atendimento original no horário/estado observados, acordo empresarial, slot, cota e permissão contextual. Muda o mesmo `ContextBooking`, preservando histórico; invalida o link individual anterior conforme ADR-35 e recalcula mensagens pela fila local. O cliente recebe confirmação apenas na resposta atual e na caixa interna; a equipe precisa emitir/compartilhar novo link para consultas futuras.
- Cancelamento do original invalida a proposta pendente na mesma gravação. A proposta não segura a vaga depois da decisão. Falha de aceite não consome a proposta nem altera o original. `Down` das migrations que apagariam propostas/decisões ou o vínculo com o aviso fica bloqueado.

O PostgreSQL detecta conflitos de serialização por leituras de predicado; a API deve traduzir SQLSTATE `40001`/`40P01` para 409 e pedir repetição da **operação inteira**, sem reaproveitar prévia antiga. [Isolamento serializável](https://www.postgresql.org/docs/current/transaction-iso.html) e [tratamento de falhas](https://www.postgresql.org/docs/current/mvcc-serialization-failure-handling.html) são referências para a prova concorrente. Antes de integrar, testes reais com duas conexões devem demonstrar a exclusão entre proposta e reserva normal.

## Contratos e acesso

| Operação | Quem pode | Resultado |
| --- | --- | --- |
| `POST /api/v2/particular/agendamentos/{id}/propostas` e equivalente empresarial | Dono particular; na empresa, profissional do atendimento com vínculo ativo ou `AgendaGerir` | Alternativa `{date,startTime}`; 201 com proposta, prazo e original. 409 para conflito/estado/prazo. |
| `GET .../{id}/propostas` | Mesmo operador contextual | `{proposal: null}` ou última proposta/decisão, sem segredo do link. |
| `POST .../{id}/propostas/revogar` | Mesmo operador contextual | Invalida a pendente, libera a alternativa e preserva o original; 409 se já decidida. |
| `POST /api/v2/cliente/atendimento/proposta/aceitar` ou `/recusar` | Portador do link individual válido | `{token}`; decisão única e resposta mínima do atendimento. Segredo incorreto/rotacionado/expirado retorna 404; estado incompatível retorna 409. |
| `POST /api/v2/cliente/atendimento/consultar` | Portador do link | Acrescenta proposta pendente com alternativa e expiração, somente para o atendimento do token. |

As rotas públicas mantêm o limite por IP, sem cache, token no corpo do POST e somente seu hash no banco. A UI da equipe apresenta proposta/estado no card da agenda; a página do cliente exige confirmação explícita e oferece recusa. Erro de rede incerto obriga consulta antes de repetir. Formulário manual de agendamento permanece utilizável.

## Aceite da fatia

1. Criar, consultar, aceitar, recusar e expirar uma proposta particular e empresarial pelo HTTP/UI, mantendo o original até o aceite.
2. Duas propostas conflitantes, proposta contra reserva normal e dois aceites simultâneos não produzem sobreposição nem dupla decisão em PostgreSQL real; testar ambos os sentidos da corrida.
3. Cancelamento/remarcação concorrente, link rotacionado, vínculo revogado, piloto desativado, cota mensal e usuário de outro contexto deixam original/histórico íntegros e retornam erro coerente.
4. Migrations aditivas ensaiadas no backup restaurado, `Down` bloqueado, CI da ponta verde, smoke sintético no domínio e backup posterior restaurado.
5. Documentação e vault distinguem código local, integrado e publicado; nenhum e-mail/WhatsApp é declarado entregue.

Esta fatia não encerra sozinha o pacote “Mudanças e resolução”: transferência de profissional, acordo, saída, ausência e fechamento continuam abertos no [roadmap](../../planejamento/roadmap-execucao-v2.md). A antiga rota `PUT .../reagendar` permanece mapeada apenas para responder 409 `PROPOSTA_OBRIGATORIA`, sem alterar dados; clientes da API precisam migrar para `POST .../propostas` e aceite pelo link. A proposta gera somente aviso na caixa local; a equipe compartilha o link manualmente, e a mudança aceita gera a comunicação local de reagendamento já existente.
