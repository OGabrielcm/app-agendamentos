# Entrada por convite empresarial para pessoa sem conta

**Estado:** implementado na PR #23 e publicado para teste interno em `main 681e9e5`; [entrega e validação](../../evidencias/entrega-cadastro-pelo-convite.md). Regras de origem: [negócio v2](../../produto/regras-negocio-v2.md) §5 e [roadmap de execução](../../planejamento/roadmap-execucao-v2.md). Envio do link é manual nesta etapa; e-mail real fica no pacote de comunicação.

## Resultado observável

O proprietário informa nome, e-mail, papel e períodos para convidar alguém que ainda não tem conta. A interface devolve um link de uso único que ele compartilha manualmente. Quem abre o link vê empresa, papel, espaços, dias/horários e validade **antes** de criar a senha. A criação ativa uma conta pessoal gratuita, mas **não aceita o vínculo**. Após entrar, a pessoa revê o convite em Empresas e decide aceitar ou recusar; o aceite usa as verificações de conflitos já existentes. Nenhuma assinatura pessoal é exigida ou ativada.

## Modelo e segurança

- O cadastro de conta pendente, o convite empresarial e o link nascem na mesma transação serializável. A conta pendente não faz login nem ganha `CanManageUsers`; recebe senha aleatória inicial que ninguém conhece. A identidade de destinatário vem do e-mail normalizado e único do Identity.
- `AccountLink` ganha `CompanyInvitationId` anulável, com FK restritiva para `CompanyInvitation`. Links administrativos antigos permanecem com valor nulo. Links empresariais usam finalidade própria `empresa`, hash SHA-256 do segredo aleatório existente, `SecurityStamp` e expiração igual à do convite. O segredo nunca entra em URL de requisição, log ou banco em claro; o navegador o guarda apenas no fragmento `#/convite-empresa?token=...`.
- Criar esse link é permitido **somente para e-mail ainda sem conta**. Se a conta já está ativa, o proprietário usa o convite comum, que não emite link de senha. Conta pendente de convite administrativo ou de outra empresa não pode ser tomada por esse fluxo. Uma renovação da mesma empresa é permitida apenas ao proprietário que detém o convite vinculado, com nova verificação de períodos/espaços e invalidação dos links anteriores.
- Consulta pública exige o segredo no corpo de POST, aplica limite de tentativas e retorna apenas o acordo necessário para revisão. Link revogado, usado, vencido, de conta já ativada ou cujo convite acabou recebe erro indistinguível. A definição de senha revalida o mesmo vínculo/finalidade em transação antes de consumir o link; não pode redefinir senha de uma conta existente.
- Revogar o convite impede a utilização do link, sem apagar conta pendente ou histórico. Expiração libera o espaço pelas regras existentes. A renovação de convite expirado revalida o estado antes de reservar novamente, cria novo segredo e audita a ação.
- Nesta etapa interna, **a posse do link não comprova a titularidade do e-mail**. O proprietário deve confirmar o destinatário no compartilhamento manual; a página mostra nome/e-mail para a pessoa interromper um convite errado. `EmailConfirmed` permanece falso. Uso externo amplo exige verificação real do endereço no pacote de comunicação antes de depender dessa identidade.

## Contratos propostos

| Método e rota | Acesso | Entrada / saída |
| --- | --- | --- |
| `POST /api/v2/convites-empresa/empresa/{id}/nova-conta` | Proprietário | `{nome,email,role,periods}` → convite pendente + `token` e `expiresAtUtc` para compartilhamento manual. |
| `POST /api/v2/convites-empresa/empresa/{id}/{invitationId}/renovar-link` | Proprietário | Sem corpo → novo token, validade e acordo revalidado; link anterior inutilizado. Só para conta ainda pendente criada neste contexto. |
| `POST /api/v2/convites-empresa/entrada/consultar` | Público com token | `{token}` → empresa, nome/e-mail do destinatário, papel, períodos/espaços e validade. Sem IDs de terceiros ou dados financeiros. |
| `POST /api/acesso/definir-senha` | Público com token | Contrato existente; para finalidade `empresa`, requer convite ainda pendente/vigente e conta pendente. Consome apenas o link de ativação, sem aceitar o vínculo. |
| `POST /api/v2/convites-empresa/{id}/aceitar` ou `/recusar` | Pessoa autenticada | Contrato existente após login; revalida conflito/estado no servidor. |

Respostas de link inválido/expirado não distinguem a causa. Erros de duplicidade de conta no endpoint autenticado não incluem dados de outra empresa. A API não envia e-mail nesta etapa; o dono copia o link em tela e deve compartilhá-lo por canal apropriado.

## Critérios de aceite e prova

1. Nova pessoa revisa o acordo, define senha, entra e aceita; só após o aceite aparece nas opções profissionais e seus períodos bloqueiam a atuação particular.
2. E-mail de conta ativa, pendente administrativa ou pendente de outra empresa nunca produz link capaz de trocar sua senha. Identidade, papel, empresa e período não podem ser forjados pelo portador do link.
3. Convite revogado/vencido, link usado/reemitido, conta bloqueada, senha inválida, período indisponível e acesso cruzado retornam erro seguro, sem criação parcial. Renovação após expiração revalida reserva de espaço.
4. Duas criações concorrentes para o mesmo e-mail resultam em no máximo uma conta/convite/link válidos. O banco mantém FKs, unicidade e auditoria; nenhuma migration destrutiva.
5. Interface apresenta estados de carregamento/falha, preserva dados do formulário, evita copiar link incerto e não promete envio de e-mail. QA cobre API, persistência, navegador e regressão da ativação administrativa de contas.

Antes de publicar: CI, ensaio da migration aditiva sobre backup restaurado, backup pré-publicação, migração controlada compatível com a API antiga, API e interface na mesma versão, jornada sintética no domínio, backup pós-publicação restaurado e vault atualizado. Nenhuma credencial ou link de QA entra no Git.

**Compatibilidade de implantação:** a coluna opcional pode ser aplicada enquanto a API anterior ainda atende, desde que não exista link empresarial novo. Após o primeiro link `empresa`, a versão antiga da API não é retorno seguro: ela não verifica o vínculo antes de consumir um link. Confirmar que todas as instâncias antigas saíram antes de liberar o novo formulário e priorizar correção para frente em caso de falha. O `Down` dessa migration é bloqueado para não perder a referência necessária à autorização.
