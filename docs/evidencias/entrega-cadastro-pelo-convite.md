# Cadastro por convite empresarial publicado para teste interno — 28/09/2026

**Versão:** `main` em `681e9e55ec95e4f14e153e1093c686f1b137ec0a`, [PR #23](https://github.com/emmanuelulb/app-agendamentos/pull/23). API Railway `2ef24a49-b197-40c2-a785-bcd4ea194582`; interface Vercel `dpl_F4WYZti4c4e45Bmh9fThorFE3UkD` no [domínio atual](https://app-agendamentos-alpha.vercel.app). A árvore publicada é idêntica à do merge. Não houve serviço novo nem consumo pago de IA.

## Entrega

- Proprietário cria convite para alguém sem conta e copia um link de uso único. A pessoa confere empresa, destinatário, papel, fuso e períodos antes de definir senha; depois entra e aceita ou recusa o vínculo. A senha não aceita o acordo automaticamente.
- O link tem hash e referência ao convite. Conta existente ou pendente de outro fluxo não recebe link empresarial de senha. Revogar/vencer o convite bloqueia o uso; reemitir invalida o link anterior e revalida espaços/períodos.
- `AddCompanyOnboardingLinks` adicionou apenas `AccountLinks.CompanyInvitationId` anulável, índice e FK restritiva. `Down` é bloqueado para não perder a proteção de finalidade. O calendário preserva a data escolhida quando o fuso carrega depois; logout intencional mantém sua mensagem diante de 401 tardio.

## Verificações

- [CI da ponta da PR #23](https://github.com/emmanuelulb/app-agendamentos/actions/runs/36504024400) aprovada: 11 testes unitários, 111 integrações PostgreSQL, nove jornadas de navegador, build, formatação e modelo EF sem diferenças. O cenário de QA de login respeita `Retry-After` em 429; o limite da API não foi alterado.
- Backup pré-publicação `agenda-20260929T004400Z-9a8e6c43.tar` restaurado; ensaio da migration preservou valores de 21 tabelas compartilhadas, manteve 22 tabelas, avançou 17→18 migrations e foi idempotente. A produção não foi modificada pelo ensaio.
- A nova API ficou `SUCCESS`, a anterior `REMOVED`, `/health/ready` respondeu 200 e o comando temporário de preDeploy foi retirado e conferido vazio. O domínio Vercel apontou para a interface `READY`.
- Jornada no domínio público com dados sintéticos: criação do convite, reemissão, rejeição do link anterior, revisão, senha, login e aceite passaram. Leitura agregada do PostgreSQL confirmou 18 migrations, um link empresarial consumido com convite aceito/conta ativa e uma empresa QA em rascunho sem assinatura nem piloto. Backup pós-publicação `agenda-20260929T005117Z-0e358d09.tar` restaurado: 22 tabelas, três exclusões contextuais e monitor sem falhas.

## Demonstração e limites

Entre com uma conta proprietária autorizada, abra **Empresas**, crie ou selecione uma empresa e um espaço, marque **A pessoa ainda não tem conta**, informe nome, e-mail, função e períodos e copie o link. Abra-o em outra janela: confira o acordo, defina a senha, entre e aceite em **Empresas → Convites recebidos**. A empresa continua em rascunho; reservas exigem assinatura real ou piloto administrativo conforme [operação](../operacao/operacao.md).

**O compartilhamento é manual e não verifica a titularidade do e-mail.** `EmailConfirmed` permanece falso; o proprietário deve conferir o destinatário. Envio e verificação reais aguardam o pacote de comunicação. Depois que um link empresarial for emitido, a API anterior não é retorno seguro; priorizar correção para frente e nunca executar `Down` dessa migration. O uso em aparelho físico segue sem confirmação humana. Os próximos pacotes, inclusive IA local de resumo de agenda, permanecem no [roadmap](../planejamento/roadmap-execucao-v2.md).
