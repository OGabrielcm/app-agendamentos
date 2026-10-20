# Cadastro aberto, entrada e "esqueci minha senha" — proposta de contrato v0.1

19/10/2026. Maturidade: **rascunho para revisão, sem implementação**. Base consultada: main `f6b74e1`. Atende a [ADR-76](../../ADR.md#adr-76--registro-aberto-exige-contrato-próprio): Gabriel aprovou registro aberto para qualquer pessoa, com contrato próprio. Assunto de autenticação e privacidade: exige revisão e aprovação Codex antes do código ([ADR-72](../../ADR.md#adr-72--ritmo-de-entrega-proporcional-ao-risco)). O gate "e-mail externo" de [AGENTS](../../AGENTS.md#ritmo-de-entrega--decisão-de-17102026) continua fechado. Correções da revisão do orquestrador no SHA `3f80360` aplicadas nesta mesma versão. Este documento não cria rota, tabela, migration nem tela, e não muda a tela de login publicada.

## Ponto de partida

- Hoje não há cadastro público ([auth](../contratos/auth.md)). Contas nascem pelo CLI, pelo convite do gestor ou pelo [convite empresarial](../contratos/empresas/sdd-v2-cadastro-pelo-convite.md), que cria conta pendente e link `empresa`.
- `Usuario` tem `Nome`, `AccessEnabled`, `CanManageUsers` e `PendingInvitation`, além dos campos do Identity. E-mail normalizado é único. `EmailConfirmed` é falso em todas as contas.
- Links de conta seguem [contas e sessões](../contratos/contas-e-sessoes.md): segredo de 256 bits no fragmento da URL, hash SHA256 no banco, `SecurityStamp`, finalidade, validade e uso único sob Serializable. `ValidPurpose` recusa finalidade desconhecida.
- A tela de login mostra e-mail, senha, "Entrar na agenda" e o texto "Precisa de acesso ou esqueceu a senha? Fale com o responsável pela sua conta."
- A fila de mensagens de conta, as tentativas com cercamento, a captura local sem corpo e a recuperação self-service estão na proposta de [e-mail, verificação e recuperação (PR #96)](https://github.com/OGabrielcm/app-agendamentos/pull/96), ainda não aprovada. Este contrato depende dela e não a altera.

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
| Sem conta | Cria conta pendente de cadastro (abaixo) e enfileira `ConfirmacaoCadastro`. | `202` |
| Conta pendente de cadastro | Atualiza o nome provisório para o do pedido mais recente e enfileira `ConfirmacaoCadastro`, respeitando os limites por conta. O titular confirma ou corrige o nome na confirmação. | `202` |
| Conta ativa com `EmailConfirmed=true` | Nada muda na conta. Enfileira `AvisoCadastroExistente`, sem link: "Alguém tentou criar uma conta com este e-mail. Se foi você, entre ou use Esqueci minha senha." | `202` |
| Conta ativa não verificada, bloqueada ou pendente de convite (administrativo ou empresarial) | Nada muda e nada é enfileirado. O convite continua sendo o caminho dessas contas. | `202` |

### Extensão da fila da #96

Este contrato estende, sem regra concorrente, o modelo de [#96](https://github.com/OGabrielcm/app-agendamentos/pull/96) §3:

| `Kind` novo | Elegibilidade revalidada na reserva | Link (`AccountMessageAttempts.AccountLinkId`) |
| --- | --- | --- |
| `ConfirmacaoCadastro` | `PendingSignup=true`, `AccessEnabled=true`, `PendingInvitation=false`. | Finalidade `cadastro`, 24 horas. |
| `AvisoCadastroExistente` | `PendingSignup=false`, `PendingInvitation=false`, `AccessEnabled=true`, `EmailConfirmed=true`. | Nenhum, como `SenhaAlterada`. |

- A check constraint de `Kind` ganha os dois valores. A check de tentativa passa a exigir `AccountLinkId` nulo exatamente para `SenhaAlterada` e `AvisoCadastroExistente`.
- Orçamento de 3 reservas por job, contagem no commit da reserva, `ORCAMENTO_ESGOTADO`, lease, cercamento do resultado e invalidação do link da tentativa substituída são os da #96, sem alteração.
- Limite por conta igual ao da #96: 3 jobs por hora, 60 segundos de intervalo, no máximo um `Queued` por conta e `Kind`.
- Conta `PendingSignup` só é ativada por link `cadastro`. Não recebe jobs `VerificacaoEmail` nem `RecuperacaoSenha` (a elegibilidade da #96 já exige conta não pendente e `EmailConfirmed=true`), e os links `verificacao`, `recuperacao`, `convite` e `empresa` não a ativam.

### Conta pendente de cadastro

- Coluna nova `PendingSignup` em `Usuario`, com check `NOT ("PendingInvitation" AND "PendingSignup")`, e `SignupRequestedAtUtc` (`timestamp with time zone`, nulo fora desse estado). Não reaproveita `PendingInvitation`, porque o fluxo empresarial já tem regras próprias para contas pendentes de convite.
- A conta pendente não tem senha, `AccessEnabled=true`, `CanManageUsers=false`, nenhuma empresa e nenhum vínculo. Sem senha, o login devolve o mesmo `401 CREDENCIAIS_INVALIDAS` de hoje: nenhum estado novo aparece na entrada.
- Gestor de contas: a conta aparece na lista como "cadastro pendente". `POST /api/contas/{id}/link` responde `409 CADASTRO_PENDENTE`; o gestor não emite link de senha para endereço não comprovado.
- Convite empresarial para esse e-mail: o e-mail já tem conta, então o proprietário envia o convite comum, sem link, como para conta existente. A criação do convite grava `CompanyInvitation.InviteeId` (FK restritiva) e a auditoria `ConviteEmpresa.Criado`. Portanto uma conta pendente de cadastro **pode ter histórico empresarial**, mesmo sem nunca ter entrado. A pessoa vê o convite depois de concluir o cadastro.

### Limpeza de pendentes

**D-C2 continua aberta:** este contrato não decide prazo, exclusão nem anonimização. Até a decisão, nenhuma rotina apaga conta pendente; os links dela simplesmente vencem e um pedido novo de cadastro reenvia a confirmação. O que fica definido são as condições de segurança que qualquer rotina futura precisa cumprir:

- **Conta com histórico não é apagada.** Conta pendente com qualquer convite empresarial como convidada (qualquer estado), qualquer evento de auditoria que a referencie como autor ou recurso, ou qualquer outra FK fora das tabelas de mensagens de conta fica fora da limpeza. Ela permanece `PendingSignup`, sem senha e sem acesso. As FKs não são relaxadas e nada empresarial é apagado. O destino desse estado depois de D-C2 exige revisão própria.
- **Só conta sem histórico é elegível**, e só com todos os jobs dela em estado final (`Sent`, `Captured`, `Failed`, `Cancelled`); job `Queued` ou `Sending`, com lease vencido ou não, bloqueia a limpeza naquele ciclo.
- **Atomicidade:** uma transação Serializable trava a linha da conta (`FOR UPDATE`, sem `SKIP LOCKED`) e as linhas dos jobs dela, revalida `PendingSignup=true`, o prazo, a ausência de histórico e os jobs finais, e só então remove capturas, tentativas, jobs, links e a conta, nessa ordem. Conflito `40001`/`40P01` desfaz tudo e a conta é reavaliada no próximo ciclo.
- **Disputas**, todas resolvidas pela mesma transação:
  1. *Confirmação × limpeza:* o consumo do link atualiza a mesma linha da conta. Se a confirmação vence, a limpeza revalida e encontra `PendingSignup=false`: não apaga. Se a limpeza vence, o link não existe mais e a confirmação recebe a resposta genérica. Nunca há conta ativada apagada.
  2. *Novo convite empresarial × limpeza:* o convite insere linha com FK para a conta. Se o convite vence, a limpeza encontra histórico e não apaga. Se a limpeza vence, o convite revalida, não encontra conta e segue o fluxo já existente de e-mail sem conta.
  3. *Despacho × limpeza:* a reserva da #96 e a limpeza travam a mesma linha de job. Se a reserva vence, o job fica `Sending` e a limpeza não apaga naquele ciclo. Se a limpeza vence, o job some e a reserva não o encontra.
  4. *Resultado tardio de worker × limpeza:* a limpeza só corre com jobs finais, então não existe tentativa vigente. Um resultado tardio de tentativa substituída encontra zero linhas no job e na própria tentativa (já removidas), não recria nada e só registra código técnico em log, sem identificadores pessoais.
- Pedido novo de cadastro para conta pendente também atualiza a linha da conta e segue a mesma serialização.

### Confirmação

- **Link:** finalidade nova `cadastro`, validade de 24 horas, uso único, criado no despacho do job como na #96 (o segredo existe só em memória; só o link da tentativa vigente funciona). Link novo expira o `cadastro` anterior da mesma conta.
- **Consulta antes do consumo:** a página existente de definição de senha (`#/ativar`, segredo no fragmento) chama `POST /api/acesso/cadastro/consultar` com `{token}` (política `login`, sem consumir). Para link `cadastro` válido, devolve o nome provisório e a versão vigente do aviso e dos termos; em qualquer outro caso, a resposta genérica de link inválido.
- **Confirmação dos dados:** a página mostra o nome provisório num campo editável, a caixa de aceite da versão vigente (desmarcada) e os campos de senha. Texto: "Confira seu nome. Ele pode ter sido digitado por outra pessoa."
- **Consumo:** `POST /api/acesso/definir-senha` com `{token, senha, nome, aceiteVersao}` para links `cadastro` (`nome` e `aceiteVersao` são obrigatórios só nessa finalidade). `ValidPurpose` ganha o caso `cadastro`, válido somente com `PendingSignup=true`, `PendingInvitation=false` e `CompanyInvitationId IS NULL`. `aceiteVersao` diferente da versão vigente responde `409 AVISO_DESATUALIZADO` com a versão atual, sem consumir o link nem mudar nada. Na mesma transação Serializable do consumo atual: define a senha, grava o `Nome` enviado, `PrivacyNoticeVersion`, `PrivacyAcceptedAtUtc`, `PendingSignup=false`, `SignupRequestedAtUtc=null`, `EmailConfirmed=true`, `UsedAt` e a auditoria `CadastroConcluido`. Qualquer falha desfaz tudo. A prova de aceite nasce aqui, autenticada pelo segredo, e não no pedido anônimo.
- **Sentido inverso:** link `cadastro` em `POST /api/acesso/verificar-email` (#96) não é encontrado, porque aquela busca exige `Purpose = 'verificacao'`. Links `convite`, `empresa`, `recuperacao` e `verificacao` não concluem cadastro. `recuperacao` passa a exigir também `PendingSignup=false`.
- **Depois do consumo:** a página mostra "Conta criada. Entre com seu e-mail e a senha escolhida." e leva ao login, como faz hoje com o convite. A conta começa como qualquer conta sem convite: atuação particular no plano gratuito ([regras §2.1](../produto/regras-negocio-v2.md#21-autônomo)), sem empresa, sem `CanManageUsers`.

## 3. Privacidade

- **Dados coletados:** nome, e-mail, versão do aviso aceito (`PrivacyNoticeVersion`) e instante do aceite (`PrivacyAcceptedAtUtc`), gravados na conta. Nome final, versão e instante vêm do POST de confirmação. A senha só existe como hash do Identity, depois do link. IP, navegador e agente do usuário não são gravados.
- **Antes da confirmação:** e-mail e nome provisório podem ser de terceiro, porque nada foi provado. Por isso a conta pendente não aparece em nenhuma tela pública, não recebe convite com link, não tem aceite gravado e o pedido de cadastro não gera auditoria. O destino dessas contas é D-C2 (seção 2).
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
| Global de cadastros novos | 50 contas pendentes criadas por hora em toda a aplicação; excesso `503 CADASTRO_INDISPONIVEL`, igual para qualquer e-mail. | Global, contado no banco. Protege custo e reputação do remetente. Valor é D-C3. |
| Conta pendente | Sem limpeza até D-C2; condições de segurança na seção 2. | — |

O limite global não revela nada sobre o e-mail, porque vale igualmente para todos. Este rascunho não inclui CAPTCHA, lista de domínios descartáveis nem campo-isca; se houver abuso observado, a escolha volta para revisão. A cota do plano gratuito (30 agendamentos particulares por mês) continua limitando o uso de cada conta.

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
- Em ambiente com dados reais, ligar exige: aprovação Codex deste contrato e da #96, D-1 a D-4 decididas, domínio próprio com SPF/DKIM/DMARC, gate de e-mail externo aberto, D-C2 a D-C4 decididas e proxies confiáveis configurados.

## 7. Critérios de aceite

1. `POST /api/acesso/cadastro` devolve o mesmo status, corpo e cabeçalhos para e-mail novo, pendente de cadastro, ativo verificado, ativo não verificado, bloqueado, pendente de convite administrativo e pendente de convite empresarial. Somente os efeitos da tabela da seção 2 acontecem.
2. Conta pendente de cadastro não entra (`401 CREDENCIAIS_INVALIDAS`), não recebe link do gestor (`409 CADASTRO_PENDENTE`), não recebe `VerificacaoEmail` nem `RecuperacaoSenha` e só é ativada por link `cadastro`.
3. Link `cadastro` é de uso único, vale 24 horas e só conclui cadastro de conta `PendingSignup`. Senha, nome confirmado, aceite da versão vigente, `EmailConfirmed=true`, fim do estado pendente, `UsedAt` e auditoria são gravados juntos ou nenhum deles. Versão desatualizada responde `409 AVISO_DESATUALIZADO` sem consumir.
4. Links `convite`, `empresa`, `recuperacao` e `verificacao` não concluem cadastro; link `cadastro` não verifica e-mail pela rota da #96 e não redefine senha de conta ativa.
5. Convite empresarial para e-mail com cadastro pendente não emite link `empresa`.
6. Limites por IP (por instância), por conta e global se comportam como a seção 4, inclusive sob concorrência real para os dois limites no banco.
7. Nenhum IP, segredo, link ou corpo aparece em conta, jobs, tentativas, capturas, auditoria ou logs. Pedido de cadastro não gera auditoria.
8. Qualquer rotina de limpeza, quando D-C2 for decidida, nunca apaga conta ativada nem conta com convite ou auditoria, e nenhum resultado de worker recria dados depois da remoção.
9. Os `Kind` novos seguem orçamento, contagem na reserva e cercamento da #96, sem regra própria.
10. Com as chaves no padrão, as rotas novas respondem 404, `recursos` devolve `false` e a tela de login renderiza igual à atual.

## 8. Testes previstos

- **PostgreSQL e HTTP** (`Agendamentos.IntegrationTests`, banco real, relógio controlado, transporte em memória): matriz da seção 2 com respostas comparadas byte a byte; corrida com barreira de N cadastros simultâneos para o mesmo e-mail (uma conta, no máximo 3 jobs); corrida entre cadastro e convite empresarial para o mesmo e-mail; ciclo do link `cadastro` com uso único, expiração e rollback forçado; matriz de finalidades cruzadas; limite global; chaves desligadas.
- **Dados provisórios** (PostgreSQL e HTTP): pedido de terceiro com nome falso seguido de confirmação pelo titular com nome corrigido (fica o nome do POST de confirmação); repetição do pedido trocando o nome enquanto o titular usa link anterior (a consulta mostra o mais recente, o gravado é o enviado no consumo); mudança de versão do aviso entre pedido e consumo (`409 AVISO_DESATUALIZADO`, link intacto, depois sucesso com a versão nova); nenhum aceite gravado antes do consumo.
- **Limpeza com barreiras** (PostgreSQL, duas conexões, condições da seção 2 com prazo de teste): confirmação × limpeza nas duas ordens; novo convite empresarial × limpeza nas duas ordens; reserva de despacho × limpeza nas duas ordens; resultado tardio de tentativa substituída depois da remoção. Em todos: nenhuma conta ativada apagada, nenhum convite ou auditoria perdido, nenhuma linha recriada. Conta com convite ou auditoria nunca é elegível.
- **Alinhamento com a #96:** os testes de orçamento, quedas e cercamento da #96 rodam também para `ConfirmacaoCadastro`; `AvisoCadastroExistente` não cria link.
- **Frontend:** tela de login idêntica com recursos desligados (comparação do DOM ou captura); links novos só com `recursos` ligados; formulários de cadastro e de esqueci a senha com mensagem única e tratamento de `429` e `503`; página de definição de senha com as mensagens novas. Mocks, sem ler links reais.
- **Gates:** `/security-review` antes de fechar a implementação; CI padrão; revisão Codex deste contrato e da #96.

## 9. Decisões abertas (Gabriel)

- **D-C1 Verificação antes do uso:** decidida em 20/10/2026, caminho A (seção 1).
- **D-C2 Destino da conta pendente:** prazo e se haverá exclusão ou anonimização, inclusive para contas pendentes com histórico empresarial. Até a decisão, nenhuma limpeza roda.
- **D-C3 Limite global:** 50 cadastros pendentes por hora proposto, a revisar com o plano do provedor (D-1 da #96).
- **D-C4 Textos legais:** aviso de privacidade e termos de uso, com versão, antes de abrir para dados reais.

## 10. Ordem sugerida depois das aprovações

1. Revisão Codex e aprovação da #96 e deste contrato.
2. Implementação da #96 (fila, tentativas, transporte `local`).
3. Cadastro com chave desligada: migration aditiva, rota, consulta e confirmação, `recursos`, telas escondidas, testes. Limpeza só depois de D-C2.
4. Abertura do gate de e-mail externo e D-C2 a D-C4.
5. Ligar recuperação e cadastro em ambiente de teste com provedor real e, depois, em produção, por decisão de Gabriel.
