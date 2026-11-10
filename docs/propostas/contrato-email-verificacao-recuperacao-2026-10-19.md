# E-mail real, verificação de titularidade e recuperação de senha — proposta de contrato v0.1

19/10/2026. Maturidade: **contrato aprovado; implementação em revisão nas PRs #103–#106**. Base inicial consultada: main `06c2bc8`. Assunto de autenticação e privacidade: exige contrato antes do código ([ADR-72](../../ADR.md#adr-72--ritmo-de-entrega-proporcional-ao-risco)) e revisão Codex. O gate "e-mail externo" de [AGENTS](../../AGENTS.md#ritmo-de-entrega--decisão-de-17102026) continua fechado. Esta proposta não contrata provedor, não altera produção e não cria migration. Correções da revisão do orquestrador no SHA `fd49909` aplicadas nesta mesma versão.

Atualização de maturidade em 20/10: aprovado e integrado na [PR #96](https://github.com/OGabrielcm/app-agendamentos/pull/96), main `945cdd6`. Regras desta v0.1 preservadas. [PROGRESS](../../PROGRESS.md) distingue a implementação em revisão, os gates e a ausência de publicação desta frente.

## Ponto de partida em 19/10/2026

Fatos do código e dos contratos vigentes que este desenho reutiliza:

- [Contas e sessões](../contratos/contas-e-sessoes.md): `AccountLinks` guarda hash SHA256 de segredo aleatório de 256 bits, `SecurityStamp`, finalidade (`convite`, `recuperacao`, `empresa`), validade e `UsedAt`. O consumo em `POST /api/acesso/definir-senha` é atômico sob Serializable. O segredo fica no fragmento da URL e no corpo do POST. Emitir link novo expira os anteriores.
- `ResetPasswordAsync` muda o `SecurityStamp`. Isso revoga JWT e `BrowserSession` anteriores. O consumo também zera `AccessFailedCount` e `LockoutEnd`.
- [Autenticação](../contratos/auth.md): bloqueio de 15 minutos após 5 falhas; limite `login` de 20 requisições por minuto por IP, em memória, por processo. A API não configura proxies confiáveis hoje. Atrás do proxy do Railway, o IP observado pode ser o do proxy.
- `EmailConfirmed` é falso em todas as contas. [ADR-19](../../ADR.md#adr-19--gestão-de-contas-e-sessão-revogável-do-navegador) e [ADR-41](../../ADR.md#adr-41--convite-empresarial-não-redefine-senha-de-conta-existente) proíbem marcar confirmação sem verificação real.
- [Cadastro pelo convite](../contratos/empresas/sdd-v2-cadastro-pelo-convite.md): o fluxo empresarial só emite link de senha para e-mail sem conta. Conta ativa recebe convite comum, sem link.
- [Comunicação local](../contratos/agenda/sdd-v2-comunicacao-local.md) e [ADR-42](../../ADR.md#adr-42--comunicação-começa-em-fila-durável-e-caixa-de-testes-local): `NotificationJobs` + `LocalInboxEntries`, worker com `FOR UPDATE SKIP LOCKED`, tentativas após 1 e 5 minutos, `Falhou` na terceira. A captura passa por `ILocalNotificationSink`.

**Limite do reaproveitamento:** `NotificationJobs` exige atuação dona (`CK_NotificationJob_Owner`), atendimento ou série (`CK_NotificationJob_Source`) e cliente contextual. Mensagens de conta não têm nenhum desses. O contrato do SDD também proíbe guardar token de link no job. Por isso, mensagens de conta usam uma fila própria com o mesmo padrão, e não afrouxam as constraints existentes.

## Escopo

Entra: transporte de e-mail atrás de interface; fila de mensagens de conta; verificação de titularidade; recuperação self-service; aviso de senha alterada.

Fica fora: registro aberto (self-signup), aprovado como produto por Gabriel em 19/10/2026 ([ADR-76](../../ADR.md#adr-76--registro-aberto-exige-contrato-próprio)) e ainda sem contrato aprovado; planos e contratação manual, também em contrato próprio; troca do próprio e-mail; envio do convite por e-mail; webhooks de bounce/reclamação; SMS e WhatsApp; MFA. O contrato que implementar troca de e-mail deve invalidar as provas e os links `verificacao` do endereço anterior; este recorte não implementa troca de e-mail.

## 1. Verificação de titularidade do e-mail

- **Operação interna:** a verificação é uma operação interna, `SolicitarVerificacaoEmail(userId)`, que só enfileira um job `VerificacaoEmail`. O consumo não depende de quem pediu nem exige sessão. Este recorte não fixa como outros fluxos (como o registro aberto) usam essa operação; isso cabe ao contrato de cada fluxo, revisado à parte.
- **Gatilho neste recorte:** a pessoa autenticada pede em Minha conta. Não há verificação automática no login nem na migration.
- **Link:** finalidade nova `verificacao`, validade de 24 horas, uso único, mesmo hash e mesmo controle de `SecurityStamp`. O segredo nasce no despacho (seção 3), não no pedido. Por isso o link anterior de verificação deixa de valer quando o despacho do pedido novo emite o link novo, e não no instante do pedido; links de outras finalidades não são tocados. O limite por conta da seção 2 vale para pedidos de verificação: 3 por hora, com 60 segundos de intervalo, qualquer que seja o gatilho.
- **Consumo:** `POST /api/acesso/verificar-email` com `{token}` no corpo, público e limitado pela política `login`. Tudo acontece em uma única transação Serializable, na ordem:
  1. Busca o link pelo hash **e** por `Purpose = 'verificacao'` (igualdade exata) e `CompanyInvitationId IS NULL`. Um segredo válido de `convite`, `empresa`, `recuperacao` ou de qualquer finalidade desconhecida não é encontrado por essa busca: a resposta é a genérica e o link alheio continua intacto, sem `UsedAt`.
  2. Revalida, sem atalho: `UsedAt` nulo, `ExpiresAt` futuro, `AccessEnabled=true`, `PendingInvitation=false` e `link.SecurityStamp` igual ao da conta.
  3. Grava `UsedAt`, `EmailConfirmed=true` e a auditoria `EmailVerificado` na mesma transação. Qualquer falha ou conflito (`40001`/`40P01`, erro de Identity) desfaz as três gravações juntas: o link não fica consumido sem a confirmação, nem o contrário.
  4. Não muda senha, não muda `SecurityStamp`, não autentica e não revoga sessões. Conta já confirmada consome o link e continua confirmada.
- **Sentido inverso:** `POST /api/acesso/definir-senha` continua aceitando somente `convite`, `recuperacao` e `empresa` (o `switch` atual de `ValidPurpose` já recusa finalidade desconhecida). Um link `verificacao` levado a `definir-senha` recebe `LINK_INVALIDO` e não muda senha.
- **Login:** este recorte não exige `EmailConfirmed=true` para entrar.
- **Contas existentes:** continuam com `EmailConfirmed=false` e continuam entrando normalmente. A interface mostra o estado "e-mail não verificado" e oferece a verificação. A recuperação administrativa (tela e CLI) não muda.
- **Contas pendentes de convite:** não pedem verificação, porque não entram. Depois de ativadas, seguem a regra das contas existentes. Link de convite compartilhado manualmente continua sem provar titularidade.
- **Erro:** link inválido, usado, vencido ou de conta bloqueada recebe a mesma resposta genérica de [contas e sessões](../contratos/contas-e-sessoes.md).

## 2. Esqueci a senha

- **Pedido:** `POST /api/acesso/recuperar-senha` com `{email}`, público. A resposta é sempre `202` com o mesmo corpo e os mesmos cabeçalhos, exista ou não a conta. O pedido só grava job; nenhuma chamada ao provedor acontece no caminho da requisição.
- **Elegibilidade:** conta existente, `AccessEnabled=true`, `PendingInvitation=false` e `EmailConfirmed=true`. Fora disso, nada é enfileirado e a resposta é a mesma. Conta não verificada recupera acesso somente pelo administrador, porque um endereço digitado errado entregaria a conta a outra pessoa.
- **Limite por IP (por instância):** política nova `password-recovery`, 5 pedidos por 15 minutos por IP, sem fila, no mesmo limiter em memória das políticas atuais. A promessa é **por instância da API**, não global: com N instâncias, um IP pode fazer até 5×N pedidos na janela. Hoje a API roda em uma instância. Excesso retorna `429 TENTATIVAS_EXCEDIDAS` com `Retry-After`. O consumo do link continua na política `login`. Tornar esse limite global (estado compartilhado e teste entre instâncias) exige revisão própria antes de escalar a API para mais de uma instância; até lá, a proteção que vale entre instâncias é o limite por conta.
- **Limite por conta (global):** no máximo 3 jobs `RecuperacaoSenha` por conta em 60 minutos e intervalo mínimo de 60 segundos. A contagem usa `AccountMessageJobs` dentro da transação Serializable, então vale com várias instâncias. Excesso responde o mesmo `202`, sem job novo.
- **Pré-requisito do limite por IP:** configurar proxies confiáveis (`ForwardedHeaders`) antes de publicar. Sem isso, todos os pedidos parecem vir do mesmo IP e o limite vira um bloqueio de todos.
- **Pedido repetido:** existe no máximo um job `Queued` por conta e `Kind` (índice único parcial). Pedido com job `Queued` da mesma conta e do mesmo `Kind` não cria outro, responde o mesmo `202` e não conta no limite.
- **Link:** finalidade `recuperacao`, validade de 30 minutos, igual à recuperação administrativa. O segredo nasce no despacho, não no pedido (ver seção 3). O link `recuperacao` anterior ainda não usado deixa de valer quando o despacho do pedido novo emite o link novo; entre o pedido e esse despacho, o link anterior continua válido até vencer. Isso evita que pedidos de terceiros derrubem um link que a pessoa está usando.
- **Consumo:** contrato existente de `POST /api/acesso/definir-senha`, sem mudança de rota. A troca muda o `SecurityStamp`: todas as sessões de navegador e todos os JWT anteriores passam a receber `401 NAO_AUTENTICADO`. O bloqueio por falhas é zerado, como hoje. Depois do consumo, a API enfileira `SenhaAlterada`, sem link.
- **Efeito do pedido sem consumo:** nenhum. Não bloqueia a conta, não revoga sessão e não muda senha. Um terceiro que repete pedidos só gera mensagens até o limite por conta.
- **Regra empresarial preservada:** o proprietário nunca emite nem vê link de senha de conta ativa. O self-service envia o link somente ao endereço verificado da própria conta. Conta pendente de convite administrativo ou empresarial não recebe link de recuperação; segue o convite.
- **Auditoria:** `RecuperacaoSolicitada` e `AcessoDefinido` com `ResourceId` da conta e sem e-mail, IP ou segredo. Pedido para e-mail sem conta não gera registro.

## 3. Fila de mensagens de conta e transporte

### Modelo proposto

`AccountMessageJobs`, migration aditiva futura:

| Campo | Regra |
| --- | --- |
| `Id`, `UserId` | FK restritiva para a conta. |
| `Kind` | `VerificacaoEmail`, `RecuperacaoSenha`, `SenhaAlterada`, com check constraint. |
| `Status` | `Queued`, `Sending`, `Sent`, `Captured`, `Failed`, `Cancelled`, com check constraint e token de concorrência. |
| `AttemptCount`, `NextAttemptAtUtc` | Reservas já commitadas (orçamento de 3, check `AttemptCount BETWEEN 0 AND 3`) e próxima execução. |
| `CurrentAttemptId`, `LeaseUntilUtc` | Tentativa vigente (FK para `AccountMessageAttempts`, nula fora de `Sending`) e fim da reserva. Check: `Status = 'Sending'` se e somente se os dois estão preenchidos. |
| `FailureCode` | Código técnico seguro da última falha; nunca corpo, e-mail ou mensagem de exceção. |
| `CreatedAtUtc`, `SentAtUtc` | `timestamp with time zone`. |

`AccountMessageAttempts`, na mesma migration aditiva:

| Campo | Regra |
| --- | --- |
| `Id` | GUID novo a cada reserva. É a identidade da tentativa e a chave de idempotência enviada ao provedor. |
| `JobId`, `Generation` | FK para o job e número sequencial da tentativa; único por (`JobId`, `Generation`). |
| `AccountLinkId` | FK única para o `AccountLink` criado nesta tentativa; nula para `SenhaAlterada`, que não tem link. |
| `Outcome` | `Reservada`, `Aceita`, `Capturada`, `Falhou`, `Ambigua`, `Substituida`, com check constraint. |
| `ProviderMessageId`, `FailureCode` | ID devolvido pelo provedor ou código seguro. |
| `ReservedAtUtc`, `FinishedAtUtc` | `timestamp with time zone`. |

Nenhuma das duas tabelas guarda destinatário, assunto, corpo, IP nem segredo. O destinatário é lido da conta no despacho. O texto vem de um modelo fixo por `Kind`. `AccountLinks` não muda de esquema: a ligação com a tentativa fica em `AccountMessageAttempts.AccountLinkId`.

### Despacho

1. **Reserva:** transação Serializable com `FOR UPDATE SKIP LOCKED` pega um job `Queued` vencido **ou** um job `Sending` com `LeaseUntilUtc` vencido. Se havia tentativa vigente com lease vencido, marca essa tentativa `Substituida` e expira o link dela (`ExpiresAt = now`) antes de qualquer outra decisão. Depois:
   - **Elegibilidade caiu** (seção 2 ou 1): marca o job `Cancelled`, limpa `CurrentAttemptId`/`LeaseUntilUtc` e faz commit.
   - **Orçamento esgotado** (`AttemptCount = 3`): marca o job `Failed` com `FailureCode = ORCAMENTO_ESGOTADO`, limpa `CurrentAttemptId`/`LeaseUntilUtc` e faz commit. Não cria quarta geração nem link novo, e o transporte não é chamado.
   - **Caso contrário:** expira os demais links ainda válidos da mesma conta e finalidade; cria a tentativa nova (`Generation = AttemptCount + 1`) e o `AccountLink` novo (somente hash), ligados por `AccountLinkId`; grava `AttemptCount = AttemptCount + 1`, `CurrentAttemptId`, `Status = Sending` e `LeaseUntilUtc`; faz commit.
   - **Contagem:** a tentativa conta no commit da reserva, mesmo que o processo caia antes do envio ou do resultado. Conflito `40001`/`40P01` que desfaz a reserva não conta, porque nada foi commitado. O passo 3 nunca incrementa `AttemptCount`.
2. **Envio:** fora de qualquer transação, o segredo existe somente em memória. O worker chama o transporte com `Id` da tentativa como chave de idempotência e com timeout menor que o lease (proposta: timeout de 30 s, lease de 2 min). O cancelamento por timeout reduz, mas não elimina, o retorno de uma tentativa depois do lease; o cercamento do passo 3 cobre o resto.
3. **Resultado com cercamento (fencing):** nova transação Serializable atualiza o job somente com a condição `Id = @job AND CurrentAttemptId = @attempt AND Status = 'Sending'`.
   - Uma linha afetada: grava o `Outcome` da tentativa e o estado do job: `Sent` ou `Captured` no sucesso. Em falha ou `Ambigua`, expira o link da própria tentativa e, se `AttemptCount < 3`, volta a `Queued` com `NextAttemptAtUtc` em 1 minuto (depois da primeira reserva) ou 5 minutos (depois da segunda); com `AttemptCount = 3`, `Failed`.
   - Zero linhas: a tentativa é antiga. O worker só grava o `Outcome` na própria linha de `AccountMessageAttempts`; não altera job, outra tentativa nem nenhum link. O link dela já foi expirado pela reserva que a substituiu, então um resultado atrasado nunca cancela nem substitui o link vigente.
4. **Queda do processo:** coberta pelo passo 1: o lease vence e a próxima reserva substitui a tentativa caída. Como cada reserva commitada já consumiu orçamento, três quedas seguidas levam o job a `Failed` na quarta reserva, sem quarta chamada ao transporte.

Transação nunca fica aberta durante a chamada externa. Os conflitos `40001`/`40P01` seguem a regra do SDD de comunicação: desfazem e voltam no próximo ciclo, sem consumir tentativa.

### Aceitação externa ambígua

`SKIP LOCKED` e o lease impedem duas tentativas **vigentes** do mesmo job ao mesmo tempo. Eles não garantem envio único: o provedor pode aceitar a mensagem e a resposta ou o commit do passo 3 se perderem (timeout depois do envio, queda do processo, falha do banco). A garantia realista deste contrato é:

- **Orçamento por job:** até 3 tentativas reservadas por job. Não há promessa de entrega: o resultado pode ser zero, uma ou até três mensagens aceitas pelo provedor para o mesmo pedido.
- **No máximo um link válido por conta e finalidade**, sempre o da tentativa vigente. Mensagens de tentativas substituídas chegam com link que já não funciona e que leva à resposta genérica.
- **Timeout, conexão interrompida ou erro sem código definitivo** contam como `Ambigua`: tratados como falha para backoff e contagem, sem nova chamada dentro da mesma tentativa. A chave de idempotência por tentativa evita duplicar somente repetições internas do adaptador; tentativa nova é mensagem nova.
- **Sem teto horário de despacho:** o limite por conta da seção 2 conta jobs criados, não mensagens despachadas. Backlog, backoff ou indisponibilidade podem deslocar tentativas antigas para a hora atual. Este contrato não promete teto de mensagens por hora; só o orçamento de 3 tentativas por job.

### Interface de transporte

`IEmailTransport.SendAsync(EmailMessage, string idempotencyKey, CancellationToken)` devolve aceito com `ProviderMessageId`, falha com código seguro ou ambíguo. Vale somente para `AccountMessageJobs`. Implementações:

- **`local`** (padrão em todos os ambientes): grava uma captura de conta (abaixo). Não grava corpo nem segredo.
- **`provider`**: adaptador do provedor escolhido (D-1). Chave de API só em variável de ambiente. Startup falha se `Email__Transport=provider` e a configuração estiver incompleta.
- **Testes:** os testes de integração substituem o transporte por captura em memória e leem o link dali. Não há endpoint de teste para ler links.

`NotificationJobs`, `LocalInboxEntries`, `ILocalNotificationSink` e suas constraints **não mudam** neste recorte. Levar mensagens de clientes ao provedor é D-4 e exige contrato próprio. A chave `Email__ExternalCategories` aceita somente os `Kind` de conta; o valor padrão é nenhum.

### Captura local de conta

`LocalInboxEntries` tem FK obrigatória para `NotificationJob` e não serve para mensagens de conta. A captura de conta usa tabela própria:

| Campo | Regra |
| --- | --- |
| `AttemptId` | PK e FK restritiva para `AccountMessageAttempts`; uma captura por tentativa. |
| `CapturedAtUtc` | `timestamp with time zone`. |

Não há coluna de corpo, assunto, destinatário ou link. A tela de QA, restrita a quem tem `CanManageUsers`, mostra `Kind`, conta, horário e estado, e monta a prévia na leitura a partir do modelo fixo, com `[link omitido]` no lugar do link. Consequência: pela caixa local ninguém consegue abrir o link; o ciclo completo de verificação e recuperação só é exercitado pelos testes de integração (transporte em memória). Para recuperação manual continua valendo o link administrativo atual.

**Limite sintético:** enquanto D-3 (retenção) não estiver decidida, `AccountMessageJobs`, `AccountMessageAttempts` e capturas de conta só recebem dados sintéticos (desenvolvimento, CI e staging sintético). Em ambiente com dados reais, as rotas `recuperar-senha` e o pedido de verificação ficam desligadas por configuração (`Email__AccountMessages=false`, padrão) e respondem `404`, sem criar job.

### Texto na interface

`Sent` significa "aceito pelo provedor". A interface nunca diz "entregue". `Captured` continua "capturado na caixa de testes".

## 4. Critérios de aceite

1. `recuperar-senha` devolve o mesmo status, corpo e cabeçalhos para e-mail desconhecido, conta pendente, bloqueada, não verificada e verificada. Somente a última cria job.
2. Limite por conta vale sob concorrência real e com duas instâncias. Limite por IP devolve 429 com `Retry-After` dentro de uma instância; o contrato não promete limite por IP entre instâncias.
3. Link de recuperação é de uso único, vence em 30 minutos e deixa de valer quando o despacho de um pedido novo emite outro link. O consumo revoga todas as sessões e JWT anteriores, zera o bloqueio e enfileira `SenhaAlterada`.
4. Verificação define `EmailConfirmed=true` sem revogar sessões, na mesma transação que consome o link. Segredos válidos de `convite`, `empresa` e `recuperacao` levados a `verificar-email` não confirmam e-mail e continuam sem uso; segredo `verificacao` levado a `definir-senha` não muda senha. Contas existentes ficam com falso depois da migration.
5. Nenhum fluxo empresarial ou self-service gera link de senha para conta ativa que chegue a outra pessoa. Contas pendentes não usam recuperação.
6. Nenhum segredo, link, corpo ou e-mail aparece em `AccountMessageJobs`, `AccountMessageAttempts`, captura de conta, auditoria ou logs. `NotificationJobs` e `LocalInboxEntries` não mudam. Com `Email__AccountMessages=false`, as rotas novas respondem 404 e não criam job.
7. Nunca há duas tentativas vigentes do mesmo job. Resultado de tentativa substituída não altera job, outra tentativa nem link vigente. Cada reserva commitada consome orçamento, mesmo sem resultado; nenhum job passa de 3 gerações nem de 3 chamadas ao transporte. Aceitação ambígua conta como falha; falhas seguem 1 min, 5 min e `Failed`; cada tentativa gera link novo e só o da tentativa vigente funciona.
8. Com o transporte padrão, nada sai da aplicação. Nenhum custo novo antes de D-1 e D-2.

## 5. Testes previstos

**PostgreSQL e HTTP** (`Agendamentos.IntegrationTests`, banco real, relógio controlado):

- Matriz de elegibilidade do pedido de recuperação, comparando respostas byte a byte.
- Disputa com barreira e conexões distintas: N pedidos simultâneos para a mesma conta criam no máximo 3 jobs.
- Ciclo do link: uso único, expiração de 30 minutos, invalidação por pedido novo, `SecurityStamp` alterado.
- Revogação: JWT antigo e cookie `AgendaSession` antigo recebem 401 depois do consumo; lockout zerado.
- Verificação: 24 horas, uso único, sessões preservadas, inválida após troca de senha. Matriz negativa: segredo de `convite`, `empresa`, `recuperacao` e finalidade desconhecida em `verificar-email`; link usado, vencido, de conta bloqueada, pendente ou com stamp antigo; falha forçada depois de marcar o link, verificando rollback de `UsedAt`, `EmailConfirmed` e auditoria.
- Regressões: convite empresarial para conta ativa, conta pendente administrativa e conta pendente empresarial.
- Despacho com duas conexões e transporte falso controlado por barreira: worker A reserva, lease vence, worker B assume; A retorna depois com sucesso e com falha, e nenhum dos dois casos altera job, tentativa de B ou link de B. Resposta perdida: transporte aceita e lança exceção antes do commit; o job vira `Ambigua`, segue backoff e só o link da tentativa nova funciona. Durante a chamada do transporte, `pg_stat_activity` não mostra a conexão do worker `idle in transaction`. Falhas, backoff e `Failed` na terceira.
- Orçamento com quedas: três vezes seguidas o worker reserva e é encerrado antes do envio ou antes do resultado; a cada lease vencido a reserva seguinte assume. Depois da terceira queda, a quarta reserva marca `Failed` (`ORCAMENTO_ESGOTADO`), expira o link da terceira geração e não cria a quarta; o transporte falso registra no máximo 3 chamadas. Um resultado tardio da terceira tentativa, chegando depois do `Failed`, só grava a própria linha. Conflito forçado (`40001`) na reserva não incrementa `AttemptCount`.
- Ausência de segredo: varredura das tabelas de jobs, tentativas, captura de conta, auditoria e do log de teste.
- Limite por IP: 429 na sexta chamada em uma instância; teste documenta que duas instâncias não compartilham o contador.
- Configuração: `provider` sem chave falha no startup; padrão `local`.
- Migration aditiva, `Down` bloqueado como em ADR-42, EF sem drift, upgrade sobre backup restaurado.

**Frontend:** formulário "Esqueci a senha" com mensagem genérica e tratamento de 429; estado de verificação em Minha conta; página existente de definição de senha reaproveitada. Mocks e uma jornada real sintética do pedido, sem ler links reais.

**Gates:** `/security-review` antes de fechar a implementação; CI padrão; revisão Codex do contrato.

## 6. Pré-requisito bloqueante: domínio próprio

O app não tem domínio próprio. Hoje usa somente `*.vercel.app` e `*.up.railway.app`. Esses domínios pertencem aos provedores: o projeto não controla o DNS deles, então não pode publicar SPF, DKIM e DMARC. Eles não servem como remetente.

**Nenhum envio externo começa sem domínio próprio com SPF, DKIM e DMARC válidos.** O transporte `provider` não é ativado antes disso, mesmo com D-1 decidida. Comprar o domínio é decisão e custo de Gabriel. A caixa local, a fila e os testes não dependem do domínio e podem avançar antes.

## 7. Decisões abertas (Gabriel)

Esta proposta não resolve:

- **D-1 Provedor e custo:** qual serviço, plano gratuito ou pago, limites de envio, região de dados e quem paga. Nenhuma contratação antes dessa decisão.
- **D-2 Domínio e remetente:** qual domínio comprar, registrador, custo anual, endereço remetente e se o envio usa subdomínio próprio. Resolve o pré-requisito da seção 6.
- **D-3 Retenção:** prazo de guarda de `AccountMessageJobs`, das capturas da caixa local e dos IDs do provedor. Também o que o provedor retém do lado dele.
- **D-4 Categorias externas iniciais:** só mensagens de conta, ou também confirmações e lembretes de clientes. Os clientes não têm conta e seus e-mails não são verificados.

**Contratos relacionados, fora desta proposta:** o registro aberto ([ADR-76](../../ADR.md#adr-76--registro-aberto-exige-contrato-próprio)) e planos com contratação manual têm contratos próprios. Este contrato não define as regras deles.

## 8. Ordem sugerida depois das decisões

1. Revisão Codex e aprovação deste contrato.
2. Proxies confiáveis e política `password-recovery`.
3. Fila `AccountMessageJobs`, tentativas, captura de conta e transporte `local`, com dados sintéticos; ciclo completo coberto pelos testes de integração.
4. Decisões D-1 a D-4, compra do domínio (seção 6) e autorização do gate "e-mail externo".
5. Adaptador `provider`, DNS do domínio e ativação por categoria, com ensaio em ambiente de teste antes de produção.
