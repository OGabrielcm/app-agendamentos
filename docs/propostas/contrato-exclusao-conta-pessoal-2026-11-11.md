# Exclusão de conta pessoal pelo administrador — v1.0

11/11/2026. Maturidade: **aprovada por Gabriel em 11/11/2026; implementada** na Fase 3 do [plano de lançamento](../planejamento/plano-lancamento-2026-11-10.md). Decisões de Gabriel em 11/11/2026: a exclusão é feita por um botão no painel administrativo, acionado ao receber o pedido por contato@atendaly.com, e nesta versão vale só para contas pessoais. Cumpre a seção 9 dos [termos 1.0](termos-uso-v1.0-2026-11-10.md) e a seção 6 do [aviso de privacidade 1.0](aviso-privacidade-v1.0-2026-11-10.md). Reaproveita a [prévia de exclusão](../contratos/privacidade/contrato-paralelo-privacidade-2026-10-05.md), que passa a ter uma execução.

## Fluxo

1. A pessoa escreve para contato@atendaly.com a partir do e-mail da conta. Se escrever de outro endereço, Gabriel pede confirmação pelo e-mail da conta antes de agir.
2. Gabriel abre **Contas → Excluir conta**. A tela mostra a prévia do que será apagado e o que impede a exclusão.
3. Gabriel informa a data do pedido e redigita o e-mail da conta. Se houver ciclo pago vigente, também confirma que a devolução proporcional foi tratada.
4. A exclusão roda numa única transação. A tela mostra o resumo com o que foi apagado e o que ficou.
5. Gabriel responde ao pedido pelo contato@ usando o modelo de [operação](../operacao/operacao.md), com o resumo. O app não envia esse e-mail, porque o endereço da conta deixa de existir na exclusão.

O prazo é de até 15 dias depois do pedido. A API recusa uma data de pedido no futuro ou com mais de 15 dias, a menos que venha com um motivo de atraso, que fica registrado.

## API

Política `AccountManager` (administrador global atual), sem cache.

- `GET /api/v2/administracao/contas/{userId}/exclusao/previa`: contagens por categoria, impedimentos, ciclo pago vigente e o instante da leitura. É só leitura.
- `POST /api/v2/administracao/contas/{userId}/exclusao` com `{ commandId, requestedOn, emailConfirmation, paidCycleRefundHandled, delayReason? }`.
  - `requestedOn` é uma data local no fuso do app.
  - `emailConfirmation` precisa ser igual ao e-mail atual da conta, sem diferenciar maiúsculas.
  - É idempotente por `(ator, commandId)` e pelo hash do conteúdo. O mesmo comando devolve o mesmo resultado; o mesmo comando com conteúdo diferente devolve 409 `COMANDO_REUTILIZADO`.
- `GET /api/v2/administracao/contas/{userId}/exclusao/comandos/{commandId}`: conferência depois de uma resposta incerta, no mesmo padrão dos ciclos pagos.

### Impedimentos (409, com `code`)

| Código | Quando |
| --- | --- |
| `CONTA_PROPRIA` | O ator tenta excluir a própria conta. |
| `CONTA_ADMINISTRADORA` | A conta é administradora global. |
| `CONTA_COM_EMPRESA` | Proprietária de empresa, com qualquer vínculo (inclusive encerrado) ou com convite de empresa. Os vínculos encerrados deixam referências em dados da empresa; contas com empresa ficam para quando o modo empresa abrir. |
| `CONTA_COM_HISTORICO_ADMINISTRATIVO` | A conta já registrou ciclos pagos, anulações ou exclusões como administradora; esse histórico é preservado. |
| `CADASTRO_PENDENTE` | Cadastro ainda não confirmado; a limpeza automática apaga em 7 dias. |
| `ATENDIMENTOS_FUTUROS` | Há reservas particulares `Agendado` que terminam depois de agora. |
| `PROPOSTAS_PENDENTES` | Há propostas de remarcação pendentes. |
| `DEVOLUCAO_NAO_CONFIRMADA` | Há ciclo pago vigente e `paidCycleRefundHandled` não é `true`. |
| `EMAIL_NAO_CONFERE` | O e-mail redigitado não é o da conta. |
| `PRAZO_DO_PEDIDO` | A data do pedido está no futuro, ou passou de 15 dias sem `delayReason` (10 a 500 caracteres). |
| `CONTA_JA_EXCLUIDA` | A conta já foi excluída por outro comando. |

Os impedimentos são conferidos de novo dentro da transação, com a linha do usuário bloqueada.

## Execução

Uma transação serializável, com até duas novas tentativas em conflito e `lock_timeout` curto.

**Fica guardado** (5 anos, aviso de privacidade §6):
- os ciclos pagos pessoais (`SubscriptionPaidCycles`), seus comandos e anulações, e a auditoria `AssinaturaPessoal.*`;
- `AccountErasureRecords`, uma linha nova e imutável por exclusão: `Id`, `UserId`, `ActorId`, `CommandId`, `PayloadHash`, `RequestedOn`, `CompletedAtUtc`, `RequesterEmail`, `DelayReason` e o resumo das contagens;
- a linha do usuário em `AspNetUsers`, **anonimizada**, porque os ciclos pagos apontam para ela:
  - nome "Conta excluída";
  - e-mail e nome de usuário `excluida-{id}@conta-excluida.invalid`;
  - sem senha, com carimbo de segurança novo e acesso desligado;
  - telefone e aceite do aviso limpos; ficam só as datas de criação, que não identificam a pessoa.

  As tabelas de claims, logins, tokens e papéis do Identity são apagadas.

**É apagado:**
- sessões e links de acesso;
- mensagens de conta, com tentativas e capturas;
- perfil profissional, configurações de pagamento, expediente, configurações de agenda e bloqueios;
- serviços, clientes, revisões de duplicidade e membros de mesclagem;
- reservas, propostas, recebimentos manuais e retratos financeiros;
- despesas e pagamentos de despesa;
- notificações e caixa local;
- a auditoria em que a conta é ator ou recurso, exceto `AssinaturaPessoal.*`.

**Gatilhos de imutabilidade.** Retratos financeiros, despesas, pagamentos de despesa, revisões de duplicidade e membros de mesclagem bloqueiam `DELETE` hoje. Uma migration recria essas funções para aceitar `DELETE` só quando `current_setting('app.account_erasure_user', true)` é igual ao dono da linha. A execução define esse valor com `SET LOCAL` dentro da transação. `UPDATE` continua bloqueado sempre. Os gatilhos dos ciclos pagos não mudam.

A execução fecha com uma checagem: a prévia da conta precisa voltar com zero em todas as categorias apagadas, e nenhuma chave estrangeira de coluna única para `AspNetUsers` pode continuar apontando para a conta, exceto as dos ciclos pagos e a do registro do pedido. A lista dessas chaves vem do catálogo do PostgreSQL, então uma tabela nova que aponte para usuários faz a exclusão falhar fechada até entrar na lista. Se a checagem não passar, a transação é desfeita e a resposta é 500 `EXCLUSAO_INCOMPLETA`, sem apagar nada.

O assistente não guarda conversas no banco, então não há o que apagar dele.

**Depois da exclusão.** Gatilhos recusam qualquer inserção ou alteração ligada à conta excluída, inclusive na linha do usuário e nos ciclos pagos. Assim um pedido que passou pela autenticação antes da exclusão não grava dados novos, e a conta não pode ser reativada, receber link de acesso nem novo ciclo pago; a API responde 409 `CONTA_EXCLUIDA`. Devoluções e anulações de ciclo pago são feitas antes da exclusão. Uma trava ocupada por mais de 5 s em três tentativas responde 409 `EXCLUSAO_OCUPADA`.

## Interface

Em **Contas**, cada conta pessoal ganha a ação "Excluir conta". O modal tem quatro etapas:
1. A prévia: o que será apagado, o que fica e os impedimentos, com o texto de cada um.
2. O formulário: data do pedido, e-mail, devolução e motivo de atraso, quando se aplicarem.
3. A confirmação: digitar `EXCLUIR`.
4. O resumo final, com um botão para copiar o texto da resposta ao pedido.

Resposta incerta mostra "Conferir o envio anterior", como no registro de ciclo pago.

## Testes e revisão

- **Testes de integração com PostgreSQL:**
  - cada impedimento;
  - conta com dados em todas as categorias, conferindo o que sai e o que fica;
  - gatilhos ainda bloqueiam `DELETE` sem a variável e `DELETE` de outro dono;
  - idempotência e reuso de comando;
  - conta já excluída;
  - login, recuperação de senha e sessão antiga falham depois da exclusão;
  - outras contas intactas.
- **Teste de migration:** a migration só sobe; o `Down` lança `NotSupportedException`, como na ADR-96.
- **Testes da interface:** e2e simulado e e2e profissional do modal.
- **Revisão:** independente (ADR-95), e Gabriel lê o resumo antes do merge.

## Fora desta versão

- Contas com empresa.
- Exclusão pela própria pessoa em Minha conta. Exigiria mudar os textos legais.
- Limpeza dos `AccountErasureRecords`, dos ciclos pagos e da linha anonimizada depois de 5 anos.
- Envio automático do e-mail de confirmação.
