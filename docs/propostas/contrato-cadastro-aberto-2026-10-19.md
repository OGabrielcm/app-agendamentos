# Cadastro aberto, entrada e "esqueci minha senha" — proposta de contrato v0.1

19/10/2026. Maturidade: **contrato aprovado; implementação em revisão nas PRs #103–#106**. Base inicial consultada: main `f6b74e1`. Atende a [ADR-76](../../ADR.md#adr-76--registro-aberto-exige-contrato-próprio): Gabriel aprovou registro aberto para qualquer pessoa, com contrato próprio. Assunto de autenticação e privacidade: exige revisão e aprovação Codex antes do código ([ADR-72](../../ADR.md#adr-72--ritmo-de-entrega-proporcional-ao-risco)). O gate "e-mail externo" de [AGENTS](../../AGENTS.md#ritmo-de-entrega--decisão-de-17102026) continua fechado. Correções das revisões do orquestrador nos SHAs `3f80360`, `a046d7f` e `5077997` e decisões D-C1 a D-C3 aplicadas nesta mesma versão. Este documento não cria rota, tabela, migration nem tela, e não muda a tela de login publicada.

Atualização de maturidade em 20/10: aprovado e integrado na [PR #102](https://github.com/OGabrielcm/app-agendamentos/pull/102), main `685a859`. Regras desta v0.1 preservadas. [PROGRESS](../../PROGRESS.md) distingue a implementação em revisão, os gates e a ausência de publicação desta frente.

## Ponto de partida em 19/10/2026

- Hoje não há cadastro público ([auth](../contratos/auth.md)). Contas nascem pelo CLI, pelo convite do gestor ou pelo [convite empresarial](../contratos/empresas/sdd-v2-cadastro-pelo-convite.md), que cria conta pendente e link `empresa`.
- `Usuario` tem `Nome`, `AccessEnabled`, `CanManageUsers` e `PendingInvitation`, além dos campos do Identity. E-mail normalizado é único. `EmailConfirmed` é falso em todas as contas.
- Links de conta seguem [contas e sessões](../contratos/contas-e-sessoes.md): segredo de 256 bits no fragmento da URL, hash SHA256 no banco, `SecurityStamp`, finalidade, validade e uso único sob Serializable. `ValidPurpose` recusa finalidade desconhecida.
- A tela de login mostra e-mail, senha, "Entrar na agenda" e o texto "Precisa de acesso ou esqueceu a senha? Fale com o responsável pela sua conta."
- A fila de mensagens de conta, as tentativas com cercamento, a captura local sem corpo e a recuperação self-service está no contrato de [e-mail, verificação e recuperação](contrato-email-verificacao-recuperacao-2026-10-19.md) (PR #96), aprovado e integrado na main em `945cdd6`. Este contrato depende dele e não o altera: as guardas de `PendingSignup` nascem aqui.

## Escopo

Entra: tela e rota de cadastro; conta pendente de cadastro e sua limpeza; link de confirmação do cadastro; limites contra abuso; dados coletados; a entrada e o "esqueci minha senha" do ponto de vista de quem usa; o que fica desligado enquanto o e-mail externo estiver fechado.

Fica fora: provedor, domínio, retenção e categorias de envio (D-1 a D-4 da #96); planos e cobrança ([ADR-75](../../ADR.md#adr-75--planos-mensais-e-contratação-manual)); login social; CAPTCHA de terceiros; troca do próprio e-mail; exclusão de conta ativa; MFA.

## 1. Modelo aprovado: o link do e-mail vem antes da senha

**D-C1 decidida por Gabriel em 20/10/2026: caminho A.** O formulário pede dados provisórios e e-mail. O link enviado ao e-mail leva à página de definição de senha. A conta só passa a ser usável quando quem controla o e-mail define a senha e confirma seus dados. A verificação acontece por construção, sem estado "entrou mas não verificou". O caminho B (senha no formulário, verificação depois) foi descartado: permitia pré-tomada de conta por quem cadastrasse o e-mail de outra pessoa com senha própria.

## 2. Cadastro

### Tela "Criar conta"

Rota do frontend `#/cadastro`, alcançada pelo link "Criar conta" da tela de login (seção 5). Campos:

| Campo | Regra |
| --- | --- |
| Nome | Obrigatório, 2 a 120 caracteres depois de `trim`, mesmo limite de `Nome` hoje. |
| E-mail | Obrigatório, até 256 caracteres, formato validado no servidor; normalizado como no Identity. |
| Aviso de privacidade e termos | Caixa obrigatória, desmarcada por padrão, com link para os textos vigentes (D-C4). Só impede envio sem a caixa marcada; não é prova de aceite (seção 3). |

Nome e caixa de aceite deste formulário são **provisórios**: vêm de um pedido anônimo, que pode ser de terceiro. Os dados finais nascem na confirmação. Não pede senha, telefone, CPF, data de nascimento nem endereço. Botão "Criar conta". Depois do envio, a tela mostra sempre a mesma mensagem: "Se esse e-mail puder ser usado, enviaremos um link em alguns minutos. Abra o link para escolher sua senha. Ele vale 24 horas." Com um link "Voltar para entrar".

### Rota

`POST /api/acesso/cadastro` com `{nome, email, aceiteVersao}`, público, `RequestSizeLimit(8192)`, política de limite `signup` (seção 4). Resposta sempre `202` com o mesmo corpo e os mesmos cabeçalhos, exista ou não conta com o e-mail. Nenhuma chamada ao provedor no caminho da requisição. Erros de formato (`400 DADOS_INVALIDOS`) dependem só do corpo enviado, nunca do banco. `aceiteVersao` só é conferido contra a versão vigente e não é gravado.

Em uma transação Serializable, conforme o estado do e-mail:

| Estado encontrado | Efeito | Resposta |
| --- | --- | --- |
| Sem conta, cota global livre | Cria conta pendente de cadastro (abaixo) e enfileira `ConfirmacaoCadastro`. | `202` |
| Sem conta, cota global cheia (seção 4) | Nada é criado: nem conta nem job. | `202` |
| Conta pendente de cadastro | Atualiza o nome provisório para o do pedido mais recente, renova `SignupRequestedAtUtc` e enfileira `ConfirmacaoCadastro`, respeitando os limites por conta e independentemente da cota global. O titular confirma ou corrige o nome na confirmação. | `202` |
| Conta ativa com `EmailConfirmed=true` | Nada muda na conta. Enfileira `AvisoCadastroExistente`, sem link: "Alguém tentou criar uma conta com este e-mail. Se foi você, entre ou use Esqueci minha senha." | `202` |
| Conta ativa não verificada, bloqueada ou pendente de convite (administrativo ou empresarial) | Nada muda e nada é enfileirado. O convite continua sendo o caminho dessas contas. | `202` |

### Extensão da fila da #96

Este contrato estende, sem regra concorrente, o modelo de [#96](https://github.com/OGabrielcm/app-agendamentos/pull/96) §3:

| `Kind` novo | Elegibilidade revalidada na reserva | Link (`AccountMessageAttempts.AccountLinkId`) |
| --- | --- | --- |
| `ConfirmacaoCadastro` | `PendingSignup=true`, `AccessEnabled=true`, `PendingInvitation=false` e prazo do cadastro válido (`now < SignupRequestedAtUtc + 7 dias`). Prazo vencido cai no caso "elegibilidade caiu" da #96: a tentativa com lease vencido já foi substituída e teve o link expirado, e o job vira `Cancelled` sem tentativa nem link novos. | Finalidade `cadastro`; `ExpiresAt` é o menor entre 24 horas e o fim do prazo do cadastro. |
| `AvisoCadastroExistente` | `PendingSignup=false`, `PendingInvitation=false`, `AccessEnabled=true`, `EmailConfirmed=true`. | Nenhum, como `SenhaAlterada`. |

- A check constraint de `Kind` ganha os dois valores. A check de tentativa passa a exigir `AccountLinkId` nulo exatamente para `SenhaAlterada` e `AvisoCadastroExistente`.
- Orçamento de 3 reservas por job, contagem no commit da reserva, `ORCAMENTO_ESGOTADO`, lease, cercamento do resultado e invalidação do link da tentativa substituída são os da #96, sem alteração.
- Limite por conta igual ao da #96: 3 jobs por hora, 60 segundos de intervalo, no máximo um `Queued` por conta e `Kind`.
- **Guarda `PendingSignup` (extensão desta proposta, não da #96).** A #96 não conhece `PendingSignup` e não exige `EmailConfirmed=true` para `VerificacaoEmail`. O campo e a guarda nascem juntos nesta proposta:
  - A elegibilidade revalidada na reserva de `VerificacaoEmail` e de `RecuperacaoSenha` passa a exigir também `PendingSignup=false`. Job desses `Kind` para conta pendente é marcado `Cancelled` na reserva, sem criar tentativa nem link.
  - O consumo de links `verificacao` (`verificar-email`) e `recuperacao` (`definir-senha`) passa a exigir `PendingSignup=false`, além das regras da #96 e do código atual. Para conta pendente, resposta genérica de link inválido, sem `UsedAt` nem alteração da conta.
  - `SolicitarVerificacaoEmail` e `recuperar-senha` não criam job para conta pendente; `recuperar-senha` responde o mesmo `202`.
  - Conta `PendingSignup` só é ativada por link `cadastro`. Links `convite` e `empresa` já exigem `PendingInvitation=true`, que é incompatível com `PendingSignup` pela check constraint.

  | Para conta `PendingSignup` | Pedido / job | Link |
  | --- | --- | --- |
  | `VerificacaoEmail` | Pedido não cria job; job existente vira `Cancelled` na reserva, sem link. | `verificacao` não é emitido; se existir, não é aceito. |
  | `RecuperacaoSenha` | Pedido responde `202` sem job; job existente vira `Cancelled` na reserva, sem link. | `recuperacao` não é emitido; se existir, não é aceito. |
  | `ConfirmacaoCadastro` | Único `Kind` elegível. | `cadastro`, único que ativa. |

### Conta pendente de cadastro

- Coluna nova `PendingSignup` em `Usuario`, com check `NOT ("PendingInvitation" AND "PendingSignup")`, e `SignupRequestedAtUtc` (`timestamp with time zone`, nulo fora desse estado). Não reaproveita `PendingInvitation`, porque o fluxo empresarial já tem regras próprias para contas pendentes de convite.
- A conta pendente não tem senha, `AccessEnabled=true`, `CanManageUsers=false`, nenhuma empresa e nenhum vínculo. Sem senha, o login devolve o mesmo `401 CREDENCIAIS_INVALIDAS` de hoje: nenhum estado novo aparece na entrada.
- Gestor de contas: a conta aparece na lista como "cadastro pendente". `POST /api/contas/{id}/link` responde `409 CADASTRO_PENDENTE`; o gestor não emite link de senha para endereço não comprovado.
- Convite empresarial para esse e-mail: o e-mail já tem conta, então o proprietário envia o convite comum, sem link, como para conta existente. A criação do convite grava `CompanyInvitation.InviteeId` (FK restritiva) e a auditoria `ConviteEmpresa.Criado`. Portanto uma conta pendente de cadastro **pode ter histórico empresarial**, mesmo sem nunca ter entrado. A pessoa vê o convite depois de concluir o cadastro.

### Limpeza de pendentes

**D-C2 decidida por Gabriel em 20/10/2026: 7 dias.** Cadastro nunca confirmado expira 7 dias depois de `SignupRequestedAtUtc`. Ao vencer, uma rotina diária expira o cadastro e remove somente o que pode ser apagado com segurança; convites, histórico empresarial, auditoria e FKs ficam preservados, e contas já ativadas ficam fora. A decisão não autoriza apagar história referenciada nem reescrever auditoria. As condições abaixo valem para cada execução:

- **Conta com histórico não é apagada.** Conta pendente com qualquer convite empresarial como convidada (qualquer estado), qualquer evento de auditoria que a referencie como autor ou recurso, ou qualquer outra FK fora das tabelas de mensagens de conta fica fora da limpeza. Ao vencer, só o cadastro expira, numa transação Serializable que trava a conta e os jobs dela (`FOR UPDATE`, sem `SKIP LOCKED`): os links `cadastro` ainda válidos recebem `ExpiresAt = now`; jobs `Queued` de `ConfirmacaoCadastro` viram `Cancelled`; jobs `Sending` (lease vencido ou não) recebem o mesmo tratamento da reserva da #96 para tentativa substituída (tentativa `Substituida`, link dela com `ExpiresAt = now`) e viram `Cancelled`, com `CurrentAttemptId`/`LeaseUntilUtc` limpos. A conta permanece `PendingSignup`, sem senha e sem acesso, com nome e e-mail que as FKs referenciam, e `SignupRequestedAtUtc` não muda. As FKs não são relaxadas, nada empresarial é apagado e a auditoria não é reescrita.
- **Prazo vencido não reabre o cadastro.** A rotina diária é limpeza; a garantia está no prazo conferido em três pontos, cada um na própria transação Serializable e contra `now` do banco: elegibilidade da reserva (seção "Extensão da fila"), consulta e consumo do link (seção "Confirmação"). Resultado tardio da tentativa cancelada encontra zero linhas no cercamento da #96 (`CurrentAttemptId` limpo, `Status = Cancelled`) e só grava o `Outcome` da própria tentativa. Retomada de lease não acontece, porque a reserva só pega `Queued` ou `Sending`; e, se a reserva vencer a expiração, revalida o prazo e cancela. Somente um pedido novo de cadastro para esse e-mail renova `SignupRequestedAtUtc` e volta a enviar confirmação; links antigos continuam mortos, porque seu `ExpiresAt` foi limitado ao prazo anterior.
- **Só conta sem histórico é elegível**, e só com todos os jobs dela em estado final (`Sent`, `Captured`, `Failed`, `Cancelled`); job `Queued` ou `Sending`, com lease vencido ou não, bloqueia a limpeza naquele ciclo.
- **Atomicidade:** uma transação Serializable trava a linha da conta (`FOR UPDATE`, sem `SKIP LOCKED`) e as linhas dos jobs dela, revalida `PendingSignup=true`, o prazo de 7 dias, a ausência de histórico e os jobs finais, e só então remove capturas, tentativas, jobs, links e a conta, nessa ordem. Conflito `40001`/`40P01` desfaz tudo e a conta é reavaliada no próximo ciclo.
- **Disputas**, todas resolvidas pela mesma transação:
  1. *Confirmação × limpeza:* o consumo do link atualiza a mesma linha da conta. Se a confirmação vence, a limpeza revalida e encontra `PendingSignup=false`: não apaga. Se a limpeza vence, o link não existe mais e a confirmação recebe a resposta genérica. Nunca há conta ativada apagada.
  2. *Novo convite empresarial × limpeza:* o convite insere linha com FK para a conta. Se o convite vence, a limpeza encontra histórico e não apaga. Se a limpeza vence, o convite revalida, não encontra conta e segue o fluxo já existente de e-mail sem conta.
  3. *Despacho × limpeza:* a reserva da #96 e a limpeza travam a mesma linha de job. Se a reserva vence, o job fica `Sending` e a limpeza não apaga naquele ciclo. Se a limpeza vence, o job some e a reserva não o encontra.
  4. *Resultado tardio de worker × limpeza:* a limpeza só corre com jobs finais, então não existe tentativa vigente. Um resultado tardio de tentativa substituída encontra zero linhas no job e na própria tentativa (já removidas), não recria nada e só registra código técnico em log, sem identificadores pessoais.
  5. *Expiração de conta com histórico × reserva ou resultado tardio:* expiração e reserva travam a mesma linha de job. Se a expiração vence, o job fica `Cancelled` e a reserva não o pega; o resultado tardio cai no cercamento e não altera job nem link. Se a reserva vence, ela confere o prazo, cancela o job e não cria link. Se o resultado tardio vence a expiração, o job termina `Sent` ou `Captured`, mas o link já nasceu com `ExpiresAt` no fim do prazo, e a expiração não tem o que reabrir.
- Pedido novo de cadastro para conta pendente também atualiza a linha da conta e segue a mesma serialização.

### Confirmação

- **Link:** finalidade nova `cadastro`, validade de 24 horas, uso único, criado no despacho do job como na #96 (o segredo existe só em memória; só o link da tentativa vigente funciona). Link novo expira o `cadastro` anterior da mesma conta.
- **Consulta antes do consumo:** a página existente de definição de senha (`#/ativar`, segredo no fragmento) chama `POST /api/acesso/cadastro/consultar` com `{token}` (política `login`, sem consumir). Para link `cadastro` válido de conta com prazo do cadastro válido (`now < SignupRequestedAtUtc + 7 dias`), devolve o nome provisório e a versão vigente do aviso e dos termos; em qualquer outro caso, a resposta genérica de link inválido.
- **Confirmação dos dados:** a página mostra o nome provisório num campo editável, a caixa de aceite da versão vigente (desmarcada) e os campos de senha. Texto: "Confira seu nome. Ele pode ter sido digitado por outra pessoa."
- **Consumo:** `POST /api/acesso/definir-senha` com `{token, senha, nome, aceiteVersao}` para links `cadastro` (`nome` e `aceiteVersao` são obrigatórios só nessa finalidade). `ValidPurpose` ganha o caso `cadastro`, válido somente com `PendingSignup=true`, `PendingInvitation=false`, `CompanyInvitationId IS NULL` e prazo do cadastro válido, revalidados na mesma transação Serializable que trava a conta antes de consumir. Prazo vencido responde o link inválido genérico, sem `UsedAt` e sem alterar a conta. `aceiteVersao` diferente da versão vigente responde `409 AVISO_DESATUALIZADO` com a versão atual, sem consumir o link nem mudar nada. Na mesma transação Serializable do consumo atual: define a senha, grava o `Nome` enviado, `PrivacyNoticeVersion`, `PrivacyAcceptedAtUtc`, `PendingSignup=false`, `SignupRequestedAtUtc=null`, `EmailConfirmed=true`, `UsedAt` e a auditoria `CadastroConcluido`. Qualquer falha desfaz tudo. A prova de aceite nasce aqui, autenticada pelo segredo, e não no pedido anônimo.
- **Sentido inverso:** link `cadastro` em `POST /api/acesso/verificar-email` (#96) não é encontrado, porque aquela busca exige `Purpose = 'verificacao'`. Links `convite`, `empresa`, `recuperacao` e `verificacao` não concluem cadastro. `recuperacao` passa a exigir também `PendingSignup=false`.
- **Depois do consumo:** a página mostra "Conta criada. Entre com seu e-mail e a senha escolhida." e leva ao login, como faz hoje com o convite. A conta começa como qualquer conta sem convite: atuação particular no plano gratuito ([regras §2.1](../produto/regras-negocio-v2.md#21-autônomo)), sem empresa, sem `CanManageUsers`.

## 3. Privacidade

- **Dados coletados:** nome, e-mail, versão do aviso aceito (`PrivacyNoticeVersion`) e instante do aceite (`PrivacyAcceptedAtUtc`), gravados na conta. Nome final, versão e instante vêm do POST de confirmação. A senha só existe como hash do Identity, depois do link. IP, navegador e agente do usuário não são gravados.
- **Antes da confirmação:** e-mail e nome provisório podem ser de terceiro, porque nada foi provado. Por isso a conta pendente não aparece em nenhuma tela pública, não recebe convite com link, não tem aceite gravado e o pedido de cadastro não gera auditoria. Depois de 7 dias sem confirmação, seguem a limpeza da seção 2.
- **Auditoria:** somente `CadastroConcluido`, com `ResourceId` da conta e sem e-mail, nome, IP ou segredo. Pedido de cadastro não gera auditoria.
- **Mensagens:** mesmas regras da #96: job, tentativa e captura não guardam destinatário, corpo nem segredo; `AvisoCadastroExistente` não tem link.
- **Enumeração:** status, corpo, cabeçalhos e tempo de resposta do cadastro não dependem da existência da conta. O trabalho dependente do estado acontece na mesma transação curta para todos os casos; nenhum envio acontece na requisição.
- **Textos legais (D-C4):** o aviso de privacidade e os termos de uso precisam existir, com versão, antes de abrir cadastro com dados reais. Redigir ou revisar esses textos não é tarefa técnica deste contrato.
- **Exclusão:** conta criada pelo cadastro segue as mesmas regras de exclusão das demais ([privacidade](../contratos/privacidade/contrato-paralelo-privacidade-2026-10-05.md)); este contrato não cria exclusão nova.

## 4. Limites contra abuso

| Limite | Valor proposto | Onde vale |
| --- | --- | --- |
| Por IP, política `signup` | 5 pedidos por hora, sem fila; excesso `429 TENTATIVAS_EXCEDIDAS` com `Retry-After`. | Por instância, em memória, como na #96. Exige proxies confiáveis (`ForwardedHeaders`) antes de publicar. |
| Por conta (e-mail) | 3 jobs por hora, 60 segundos de intervalo, um `Queued` por `Kind`; excesso responde o mesmo `202` sem job. | Global, contado no banco sob Serializable. |
| Global de cadastros novos | 50 contas pendentes novas por hora em toda a aplicação (D-C3, decidida por Gabriel em 20/10/2026). Com a cota cheia, pedido para endereço sem conta não cria conta nem job e responde o mesmo `202` genérico de todos os casos. Contas existentes (pendentes, ativas, bloqueadas, de convite) seguem a tabela da seção 2 e os próprios limites, sem consultar a cota. Separado dos limites por IP e por conta; não limita o login de contas existentes nem reenvios para pendentes já criadas. | Global, contado no banco na mesma transação Serializable do pedido. Protege custo e reputação do remetente. Revisão só por nova decisão, com uso ou abuso observado. |
| Conta pendente | Expira 7 dias depois do último pedido (D-C2); remoção só sem histórico, conforme seção 2. | Rotina diária. |

O limite global não revela nada sobre o e-mail: com a cota cheia, endereço novo, pendente e ativo recebem a mesma resposta, e a diferença fica só nos efeitos internos. Um `503` só para endereço novo revelaria quem já tem conta; um `503` para todos bloquearia reenvios, contra D-C3. Por isso não há status próprio de cota cheia. Efeito colateral aceito: quem pede cadastro com a cota cheia não recebe e-mail e precisa pedir de novo mais tarde. Este rascunho não inclui CAPTCHA, lista de domínios descartáveis nem campo-isca; se houver abuso observado, a escolha volta para revisão. A cota do plano gratuito (30 agendamentos particulares por mês) continua limitando o uso de cada conta.

## 5. Entrada e "esqueci minha senha" (visão de quem usa)

### Tela de login

Enquanto os recursos estiverem desligados (seção 6), **a tela não muda**: e-mail, senha, "Entrar na agenda" e o texto atual de ajuda. Isso preserva o teste em andamento no staging.

Quando cada recurso for ligado, a tela ganha somente:

- abaixo do campo de senha, o link "Esqueci minha senha" (se a recuperação estiver ligada);
- no rodapé do formulário, "Não tem conta? Criar conta" (se o cadastro estiver ligado);
- o texto de ajuda passa a ser "Entrou por convite e ainda não confirmou seu e-mail? Fale com o responsável pela sua conta." quando a recuperação estiver ligada.

A interface sabe o que mostrar por `GET /api/acesso/recursos`, público e sem dados pessoais: `{cadastro: bool, recuperacaoSenha: bool}`. Falha dessa consulta mostra a tela atual, sem links novos. Erros de login continuam iguais: `CREDENCIAIS_INVALIDAS` para e-mail desconhecido, senha errada, conta bloqueada ou cadastro não concluído.

### Esqueci minha senha

1. Rota `#/esqueci-senha`. Um campo, "E-mail", e o botão "Enviar link".
2. Depois do envio, sempre: "Se houver uma conta com e-mail confirmado, enviaremos um link em alguns minutos. Ele vale 30 minutos. Contas que entraram por convite e não confirmaram o e-mail recuperam o acesso com o responsável." Com `429`, mostra "Muitas tentativas. Tente de novo em alguns minutos."
3. O link abre a página existente de definição de senha. Ao concluir: "Senha alterada. Por segurança, você saiu de todos os aparelhos. Entre com a senha nova." Regras de elegibilidade, link e revogação são as da #96, seção 2.
4. Link vencido, usado ou trocado mostra a mensagem genérica atual, com o link "Pedir outro link" para `#/esqueci-senha`.

### Criar conta

1. "Criar conta" leva a `#/cadastro` (seção 2).
2. Mensagem única depois do envio; o e-mail chega com "Confirme seu e-mail e escolha sua senha".
3. O link abre a definição de senha; ao concluir, a pessoa entra pelo login normal.
4. Quem já tem conta e tenta cadastrar recebe, no e-mail, o aviso `AvisoCadastroExistente` apontando para entrar ou para "Esqueci minha senha".

## 6. O que fica bloqueado enquanto o e-mail externo estiver fechado

Sem envio externo, nenhum link chega a ninguém. Pela [#96](https://github.com/OGabrielcm/app-agendamentos/pull/96), a captura local não guarda o link. Portanto:

- `Signup__Enabled=false` e `Email__AccountMessages=false` são o padrão em todos os ambientes. Desligados, `POST /api/acesso/cadastro` e `POST /api/acesso/recuperar-senha` respondem `404` sem criar conta ou job, e `GET /api/acesso/recursos` devolve `false` para os dois.
- A tela de login fica como está, inclusive no staging sintético usado pelos testadores.
- Em desenvolvimento e CI, o cadastro pode ser ligado com transporte em memória para os testes de integração. No staging sintético, ligar só depois de decisão explícita de Gabriel; mesmo ligado, o ciclo não se completa manualmente porque o link não aparece na caixa local.
- Em ambiente com dados reais, ligar exige: aprovação Codex deste contrato e da #96, D-1 a D-4 decididas, domínio próprio com SPF/DKIM/DMARC, gate de e-mail externo aberto, D-C4 decidida e proxies confiáveis configurados.

## 7. Critérios de aceite

1. `POST /api/acesso/cadastro` devolve o mesmo status, corpo e cabeçalhos para e-mail novo, pendente de cadastro, ativo verificado, ativo não verificado, bloqueado, pendente de convite administrativo e pendente de convite empresarial. Somente os efeitos da tabela da seção 2 acontecem.
2. Conta pendente de cadastro não entra (`401 CREDENCIAIS_INVALIDAS`), não recebe link do gestor (`409 CADASTRO_PENDENTE`), não recebe `VerificacaoEmail` nem `RecuperacaoSenha` e só é ativada por link `cadastro`.
3. Link `cadastro` é de uso único, vale 24 horas e só conclui cadastro de conta `PendingSignup`. Senha, nome confirmado, aceite da versão vigente, `EmailConfirmed=true`, fim do estado pendente, `UsedAt` e auditoria são gravados juntos ou nenhum deles. Versão desatualizada responde `409 AVISO_DESATUALIZADO` sem consumir.
4. Links `convite`, `empresa`, `recuperacao` e `verificacao` não concluem cadastro; link `cadastro` não verifica e-mail pela rota da #96 e não redefine senha de conta ativa.
5. Convite empresarial para e-mail com cadastro pendente não emite link `empresa`.
6. Limites por IP (por instância), por conta e global se comportam como a seção 4, inclusive sob concorrência real para os dois limites no banco. Com a cota global cheia, endereço novo, pendente de cadastro e ativo verificado recebem respostas idênticas byte a byte; o endereço novo não ganha conta nem job, e pendente e ativo seguem a tabela da seção 2. Não existe `503` no cadastro.
7. Nenhum IP, segredo, link ou corpo aparece em conta, jobs, tentativas, capturas, auditoria ou logs. Pedido de cadastro não gera auditoria.
8. A limpeza de 7 dias nunca apaga conta ativada nem conta com convite ou auditoria (que só tem o cadastro expirado), e nenhum resultado de worker recria dados depois da remoção.
9. Conta `PendingSignup` não recebe nem consome `verificacao` ou `recuperacao`; jobs desses `Kind` para ela terminam `Cancelled` sem link.
10. Os `Kind` novos seguem orçamento, contagem na reserva e cercamento da #96, sem regra própria.
11. Com as chaves no padrão, as rotas novas respondem 404, `recursos` devolve `false` e a tela de login renderiza igual à atual.
12. Depois de `SignupRequestedAtUtc + 7 dias`, nenhuma reserva cria link `cadastro`, a consulta e o consumo respondem link inválido genérico sem `UsedAt` nem ativação, e nem resultado tardio nem retomada de lease reabrem o cadastro. Só um pedido novo renova o prazo.

## 8. Testes previstos

- **PostgreSQL e HTTP** (`Agendamentos.IntegrationTests`, banco real, relógio controlado, transporte em memória): matriz da seção 2 com respostas comparadas byte a byte; corrida com barreira de N cadastros simultâneos para o mesmo e-mail (uma conta, no máximo 3 jobs); corrida entre cadastro e convite empresarial para o mesmo e-mail; ciclo do link `cadastro` com uso único, expiração e rollback forçado; matriz de finalidades cruzadas; limite global; chaves desligadas.
- **Cota global cheia** (PostgreSQL e HTTP): com 50 pendentes novas na janela, pedidos para endereço novo, pendente de cadastro e ativo verificado; status, corpo e cabeçalhos comparados byte a byte; contagem de contas e de jobs antes e depois (endereço novo: zero conta e zero job; pendente: um `ConfirmacaoCadastro`; ativo: um `AvisoCadastroExistente`). Login de conta existente continua funcionando com a cota cheia.
- **Dados provisórios** (PostgreSQL e HTTP): pedido de terceiro com nome falso seguido de confirmação pelo titular com nome corrigido (fica o nome do POST de confirmação); repetição do pedido trocando o nome enquanto o titular usa link anterior (a consulta mostra o mais recente, o gravado é o enviado no consumo); mudança de versão do aviso entre pedido e consumo (`409 AVISO_DESATUALIZADO`, link intacto, depois sucesso com a versão nova); nenhum aceite gravado antes do consumo.
- **Limpeza com barreiras** (PostgreSQL, duas conexões, condições da seção 2 com prazo de teste): confirmação × limpeza nas duas ordens; novo convite empresarial × limpeza nas duas ordens; reserva de despacho × limpeza nas duas ordens; resultado tardio de tentativa substituída depois da remoção. Em todos: nenhuma conta ativada apagada, nenhum convite ou auditoria perdido, nenhuma linha recriada. Conta com convite ou auditoria nunca é elegível.
- **Alinhamento com a #96:** os testes de orçamento, quedas e cercamento da #96 rodam também para `ConfirmacaoCadastro`; `AvisoCadastroExistente` não cria link.
- **Guarda `PendingSignup`** (PostgreSQL e HTTP): matriz negativa de job e link para `VerificacaoEmail`/`verificacao` e `RecuperacaoSenha`/`recuperacao` em conta pendente: pedido sem job; job inserido diretamente em `Queued` termina `Cancelled` na reserva, sem tentativa, sem `AccountLink` novo e sem chamada ao transporte; link `verificacao` ou `recuperacao` inserido diretamente para conta pendente recebe resposta genérica e fica sem `UsedAt`. Expiração aos 7 dias de conta com convite: links expirados, conta, convite e auditoria intactos.
- **Prazo de 7 dias com histórico** (PostgreSQL, relógio controlado, barreiras): conta pendente com convite preservado e job `ConfirmacaoCadastro` em `Sending` na fronteira do prazo; expiração × retomada de lease vencido nas duas ordens; expiração × resultado tardio da tentativa nas duas ordens. Em todos: nenhum link `cadastro` novo depois do prazo; consulta e consumo do link da tentativa respondem link inválido genérico, sem `UsedAt`, sem senha e sem `PendingSignup=false`; conta, convite e auditoria intactos. Prazo vencido sem a rotina ter rodado: reserva cancela e consumo rejeita. Pedido novo depois: prazo renovado, link antigo continua rejeitado e o link novo funciona.
- **Frontend:** tela de login idêntica com recursos desligados (comparação do DOM ou captura); links novos só com `recursos` ligados; formulários de cadastro e de esqueci a senha com mensagem única e tratamento de `429`; página de definição de senha com as mensagens novas. Mocks, sem ler links reais.
- **Gates:** `/security-review` antes de fechar a implementação; CI padrão; revisão Codex deste contrato e da #96.

## 9. Decisões abertas (Gabriel)

- **D-C1 Verificação antes do uso:** decidida em 20/10/2026, caminho A (seção 1).
- **D-C2 Prazo da conta pendente:** decidida em 20/10/2026, 7 dias; remoção só do que é seguro, histórico preservado (seção 2).
- **D-C3 Limite global:** decidida em 20/10/2026, 50 novos cadastros pendentes por hora (seção 4).
- **D-C4 Textos legais:** aviso de privacidade e termos de uso, com versão, antes de abrir para dados reais.

## 10. Ordem sugerida depois das aprovações

1. Revisão Codex e aprovação da #96 e deste contrato.
2. Implementação da #96 (fila, tentativas, transporte `local`).
3. Cadastro com chave desligada: migration aditiva, guarda `PendingSignup`, rota, consulta e confirmação, limpeza de 7 dias, `recursos`, telas escondidas, testes.
4. Abertura do gate de e-mail externo e D-C4.
5. Ligar recuperação e cadastro em ambiente de teste com provedor real e, depois, em produção, por decisão de Gabriel.
