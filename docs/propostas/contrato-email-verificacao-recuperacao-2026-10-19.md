# E-mail real, verificação de titularidade e recuperação de senha — proposta de contrato v0.1

19/10/2026. Maturidade: **proposta para revisão, sem implementação**. Base consultada: main `06c2bc8`. Assunto de autenticação e privacidade: exige contrato antes do código ([ADR-72](../../ADR.md#adr-72--ritmo-de-entrega-proporcional-ao-risco)) e revisão Codex. O gate "e-mail externo" de [AGENTS](../../AGENTS.md#ritmo-de-entrega--decisão-de-17102026) continua fechado. Esta proposta não contrata provedor, não altera produção e não cria migration.

## Ponto de partida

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

Fica fora: registro aberto (self-signup), aprovado por Gabriel em 19/10/2026 com contrato próprio; planos e contratação manual, também em contrato próprio; troca do próprio e-mail; envio do convite por e-mail; webhooks de bounce/reclamação; SMS e WhatsApp; MFA. Qualquer troca futura de e-mail volta `EmailConfirmed` para falso e exige nova verificação.

## 1. Verificação de titularidade do e-mail

- **Mecanismo reutilizável:** a verificação é uma operação interna, `SolicitarVerificacaoEmail(userId)`, que só enfileira um job `VerificacaoEmail`. O consumo não depende de quem pediu. O registro aberto, aprovado por Gabriel com contrato próprio, deve chamar a mesma operação e consumir o mesmo link, sem mudar esta seção.
- **Gatilho neste recorte:** a pessoa autenticada pede em Minha conta. Não há verificação automática no login nem na migration. Outros gatilhos (como a criação de conta pelo registro) pertencem aos contratos que os criam.
- **Link:** finalidade nova `verificacao`, validade de 24 horas, uso único, mesmo hash e mesmo controle de `SecurityStamp`. Pedido novo expira o link de verificação anterior e não toca links de outras finalidades. O limite por conta da seção 2 vale para pedidos de verificação: 3 por hora, com 60 segundos de intervalo, qualquer que seja o gatilho.
- **Consumo:** `POST /api/acesso/verificar-email` com `{token}` no corpo, público e limitado pela política `login`. Em Serializable, revalida hash, validade, uso, `AccessEnabled` e `SecurityStamp`. Define `EmailConfirmed=true` e audita `EmailVerificado`. Não muda senha, não muda `SecurityStamp`, não autentica e não revoga sessões. O consumo não exige sessão nem login anterior, então serve para conta que ainda não pode entrar.
- **Login:** este recorte não exige `EmailConfirmed=true` para entrar. Um contrato que exija verificação antes do uso (como o registro aberto) define essa regra para as contas que ele cria, sem mudar o link nem o consumo.
- **Contas existentes:** continuam com `EmailConfirmed=false` e continuam entrando normalmente. A interface mostra o estado "e-mail não verificado" e oferece a verificação. A recuperação administrativa (tela e CLI) não muda.
- **Contas pendentes de convite:** não pedem verificação, porque não entram. Depois de ativadas, seguem a regra das contas existentes. Link de convite compartilhado manualmente continua sem provar titularidade.
- **Erro:** link inválido, usado, vencido ou de conta bloqueada recebe a mesma resposta genérica de [contas e sessões](../contratos/contas-e-sessoes.md).

## 2. Esqueci a senha

- **Pedido:** `POST /api/acesso/recuperar-senha` com `{email}`, público. A resposta é sempre `202` com o mesmo corpo e os mesmos cabeçalhos, exista ou não a conta. O pedido só grava job; nenhuma chamada ao provedor acontece no caminho da requisição.
- **Elegibilidade:** conta existente, `AccessEnabled=true`, `PendingInvitation=false` e `EmailConfirmed=true`. Fora disso, nada é enfileirado e a resposta é a mesma. Conta não verificada recupera acesso somente pelo administrador, porque um endereço digitado errado entregaria a conta a outra pessoa.
- **Limite por IP:** política nova `password-recovery`, 5 pedidos por 15 minutos por IP, sem fila. Excesso retorna `429 TENTATIVAS_EXCEDIDAS` com `Retry-After`. O consumo do link continua na política `login`.
- **Limite por conta:** no máximo 3 jobs `RecuperacaoSenha` por conta em 60 minutos e intervalo mínimo de 60 segundos. A contagem usa `AccountMessageJobs` dentro da transação Serializable, então vale com várias instâncias. Excesso responde o mesmo `202`, sem job novo.
- **Pré-requisito do limite por IP:** configurar proxies confiáveis (`ForwardedHeaders`) antes de publicar. Sem isso, todos os pedidos parecem vir do mesmo IP e o limite vira um bloqueio global.
- **Link:** finalidade `recuperacao`, validade de 30 minutos, igual à recuperação administrativa. O segredo nasce no despacho, não no pedido (ver seção 3). Link novo expira os links `recuperacao` anteriores ainda não usados da conta.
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
| `AttemptCount`, `NextAttemptAtUtc`, `LeaseUntilUtc` | Tentativas e reserva do despacho. |
| `FailureCode`, `ProviderMessageId` | Código técnico seguro e ID devolvido pelo provedor; nunca corpo, e-mail ou mensagem de exceção. |
| `CreatedAtUtc`, `SentAtUtc` | `timestamp with time zone`. |

O job não guarda destinatário, assunto, corpo, IP nem segredo. O destinatário é lido da conta no despacho. O texto vem de um modelo fixo por `Kind`.

### Despacho

1. **Reserva:** transação Serializable com `FOR UPDATE SKIP LOCKED` pega um job `Queued` vencido. Revalida a elegibilidade da seção 2 ou 1. Se ela caiu, marca `Cancelled`. Senão cria o `AccountLink` (somente hash), expira os anteriores da mesma finalidade, marca `Sending` com `LeaseUntilUtc` e faz commit.
2. **Envio:** fora da transação, o segredo existe somente em memória. O worker monta a mensagem e chama o transporte.
3. **Resultado:** nova transação marca `Sent` ou `Captured`. Em falha, marca o link criado como expirado e agenda nova tentativa após 1 e 5 minutos; na terceira falha, `Failed`.
4. **Queda do processo:** job em `Sending` com `LeaseUntilUtc` vencido volta para `Queued`. Cada tentativa gera segredo novo e invalida o anterior, porque o segredo não é guardado.

Transação nunca fica aberta durante a chamada externa. Os conflitos `40001`/`40P01` seguem a regra do SDD de comunicação: desfazem e voltam no próximo ciclo, sem consumir tentativa.

### Interface de transporte

`IEmailTransport.SendAsync(EmailMessage, CancellationToken)` devolve aceito com `ProviderMessageId` ou falha com código seguro. Implementações:

- **`local`** (padrão em todos os ambientes): grava a captura em caixa de testes persistida. Para mensagens de conta, o corpo capturado substitui o link por `[link omitido]`. A caixa nunca guarda segredo.
- **`provider`**: adaptador do provedor escolhido (D-1). Chave de API só em variável de ambiente. Startup falha se `Email__Transport=provider` e a configuração estiver incompleta.
- **Testes:** os testes de integração substituem o transporte por captura em memória e leem o link dali. Não há endpoint de teste para ler links.

`ILocalNotificationSink` e `NotificationJobs` passam a usar a mesma interface. A chave `Email__ExternalCategories` escolhe quais categorias saem pelo provedor; o valor padrão é nenhuma. Enquanto isso, tudo continua na caixa local, que fica mantida para QA e CI.

### Texto na interface

`Sent` significa "aceito pelo provedor". A interface nunca diz "entregue". `Captured` continua "capturado na caixa de testes".

## 4. Critérios de aceite

1. `recuperar-senha` devolve o mesmo status, corpo e cabeçalhos para e-mail desconhecido, conta pendente, bloqueada, não verificada e verificada. Somente a última cria job.
2. Limite por conta vale sob concorrência real e com duas instâncias. Limite por IP devolve 429 com `Retry-After`.
3. Link de recuperação é de uso único, vence em 30 minutos e é invalidado por pedido novo. O consumo revoga todas as sessões e JWT anteriores, zera o bloqueio e enfileira `SenhaAlterada`.
4. Verificação define `EmailConfirmed=true` sem revogar sessões. Contas existentes ficam com falso depois da migration.
5. Nenhum fluxo empresarial ou self-service gera link de senha para conta ativa que chegue a outra pessoa. Contas pendentes não usam recuperação.
6. Nenhum segredo, link, corpo ou e-mail aparece em `AccountMessageJobs`, caixa local, auditoria ou logs.
7. Duas instâncias não enviam o mesmo job. Falha do transporte segue 1 min, 5 min e `Failed`; cada tentativa gera link novo e o anterior para de funcionar.
8. Com o transporte padrão, nada sai da aplicação. Nenhum custo novo antes de D-1 e D-2.

## 5. Testes previstos

**PostgreSQL e HTTP** (`Agendamentos.IntegrationTests`, banco real, relógio controlado):

- Matriz de elegibilidade do pedido de recuperação, comparando respostas byte a byte.
- Disputa com barreira e conexões distintas: N pedidos simultâneos para a mesma conta criam no máximo 3 jobs.
- Ciclo do link: uso único, expiração de 30 minutos, invalidação por pedido novo, `SecurityStamp` alterado.
- Revogação: JWT antigo e cookie `AgendaSession` antigo recebem 401 depois do consumo; lockout zerado.
- Verificação: 24 horas, uso único, sessões preservadas, inválida após troca de senha.
- Regressões: convite empresarial para conta ativa, conta pendente administrativa e conta pendente empresarial.
- Despacho: dois workers e transporte falso contando chamadas; falhas e backoff; lease vencido; segredo novo por tentativa.
- Ausência de segredo: varredura das tabelas de jobs, caixa local, auditoria e do log de teste.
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

**Contratos relacionados, fora desta proposta:** o registro aberto (conta gratuita, e-mail verificado antes do uso) tem contrato próprio e reutiliza a seção 1 sem mudanças. Planos e contratação manual também têm contrato próprio.

## 8. Ordem sugerida depois das decisões

1. Revisão Codex e aprovação deste contrato.
2. Proxies confiáveis e política `password-recovery`.
3. Fila `AccountMessageJobs` e transporte `local`; verificação e recuperação completas na caixa de testes.
4. Decisões D-1 a D-4, compra do domínio (seção 6) e autorização do gate "e-mail externo".
5. Adaptador `provider`, DNS do domínio e ativação por categoria, com ensaio em ambiente de teste antes de produção.
