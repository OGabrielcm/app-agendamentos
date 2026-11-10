# Plano de lançamento do Atendaly — 10/11/2026

Plano traçado com Gabriel no chat de 10/11/2026, sobre a main `0f791c0`. É planejamento: não autoriza produção, custo novo, IA real nem envio externo. Cada autorização continua com Gabriel, conforme [AGENTS](../../AGENTS.md). O estado de execução fica nas PRs e no [PROGRESS](../../PROGRESS.md).

## Onde estamos

O produto do autônomo está implementado e integrado: agenda, clientes, serviços, financeiro, landing page, cadastro com verificação e recuperação de senha, assistente com confirmação. Tudo roda só no staging sintético. Faltam quatro coisas para alguém de fora usar e pagar:

1. **Produção não recebe versões.** O projeto `app-agendamentos` no Railway roda só a API de 14/10, sem telas e sem Git. O patch `62fc9e15` está parado há quase um mês.
2. **Cadastro desligado.** Depende do e-mail real ([#179](https://github.com/OGabrielcm/app-agendamentos/pull/179)) e dos textos legais.
3. **Não existe como registrar um plano pago pessoal.** O ciclo pago do autônomo só é criado pelo seed do staging; o endpoint administrativo existe só para empresas. Sem isso, o plano de R$ 50,00 da landing page não pode ser ativado para ninguém.
4. **O login não leva ao cadastro nem ao "esqueci a senha".** As telas existem, mas a tela de login ainda diz "fale com o responsável pela sua conta".

## Decisões de Gabriel que destravam o plano

| # | Decisão | Recomendação |
| --- | --- | --- |
| D1 | Os dados do banco de produção atual precisam ser preservados? **Decidido em 10/11: só há contas de teste; a produção começa com banco novo e o volume antigo fica como retorno.** | Se só há contas internas e de QA, começar com banco novo e guardar o volume antigo como retorno. Evita atualizar um banco cujo schema publicado ainda precisa ser conferido, passando por todas as migrations criadas desde então, várias com reversão bloqueada. Se houver gente real, fazer upgrade com ensaio em cópia do backup. |
| D2 | Textos de privacidade e termos de uso (rascunhos 0.1 na #179). **Em revisão numa sessão própria desde 10/11.** | Ler e aprovar ou pedir ajustes. É o caminho crítico do cadastro. |
| D3 | Como o autônomo contrata o plano pago no lançamento. **Gabriel pediu em 10/11 uma pesquisa de gateway de pagamento, em sessão própria; até lá, o contato é `contato@atendaly.com`.** | Manual, como na ADR-75: botão "Quero assinar" abre o WhatsApp de contato, e o administrador registra o ciclo. Definir o número de contato. |
| D4 | IA real no chat ([#151](https://github.com/OGabrielcm/app-agendamentos/pull/151)) | Aprovar só para o staging, com a cota diária que a PR já tem, e decidir a produção depois de testar. Sem ela, o chat entende apenas frases próximas dos exemplos. |
| D5 | CI automático no GitHub | Liberar minutos do GitHub Actions para um CI mínimo por PR (build, testes unitários, documentação). A suíte completa com PostgreSQL continua local antes do merge. |
| D6 | Vários serviços e foto de perfil ([#143](https://github.com/OGabrielcm/app-agendamentos/pull/143)) | Deixar para depois do lançamento. |

## Fases

Cada fase termina num estado que pode ser demonstrado. As fases 1 e 2 não dependem de decisão e podem começar já.

### Fase 1 — Fechar o fluxo de entrada (sem decisão pendente)

**Estado em 10/11:** integrada na [#185](https://github.com/OGabrielcm/app-agendamentos/pull/185). O e2e real das telas de autenticação passou (5/5). A jornada completa de cadastro no staging depende do e-mail real (Fase 3): com o transporte local, o link não chega à pessoa.

- Login com links "Criar conta" e "Esqueci minha senha", visíveis só quando `/api/acesso/recursos` diz que o recurso está ligado. Landing page como página inicial para quem não tem sessão, com os testes que entram pela raiz ajustados.
- Ligar cadastro e recuperação no **staging sintético**, com a caixa de testes local, e percorrer a jornada inteira: landing → cadastro → link → senha → agenda → esqueci a senha.
- Rodar o e2e real `auth-features-disabled-real.spec.ts`, que ainda não rodou em nenhum ambiente.

### Fase 2 — Plano pago pessoal (bloqueador de receita)

**Estado em 10/11:** integrada na [#187](https://github.com/OGabrielcm/app-agendamentos/pull/187) ([ADR-96](../../ADR.md#adr-96--ciclo-pago-pessoal-registrado-pelo-administrador)). Contratação por e-mail para `contato@atendaly.com` até o gateway da [#186](https://github.com/OGabrielcm/app-agendamentos/pull/186) (Mercado Pago, sandbox).

- Contrato curto e implementação do registro de ciclo pago pessoal pelo administrador global, espelhando o de empresas (ADR-70/75): registrar, renovar e anular, com auditoria. Gate de permissões e revisão independente (ADR-95).
- Tela administrativa simples para isso e, na conta do autônomo, "Ver planos" com o botão de contato (D3).
- Avaliar se a [#97](https://github.com/OGabrielcm/app-agendamentos/pull/97) ainda serve de base ou se é fechada como substituída.

### Fase 3 — E-mail real (depende de D2)

- Recompor a #179 sobre a main (as ADR-92 a 94 já estão reservadas), revisão de segurança, suíte completa e merge.
- Publicar os textos legais com versão e ligar o aceite do cadastro a eles.
- Limpeza automática da retenção de 90 dias.
- Ensaio no staging com destinatários do próprio Gabriel, chave só em variável do Railway.

### Fase 4 — Produção (depende de D1 e de autorização explícita)

- **Regra de promoção:** produção segue a branch `production`; promover é um PR de `main` para `production`, com checklist. Staging continua seguindo `main`.
- **Preparação:** backup verificado do banco atual; `preDeploy` com `migrate`; variáveis próprias de produção (origem, hosts, JWT, e-mail, flags); `.railway/railway.ts` atualizado; descartar o patch parado e montar um novo, revisado campo a campo.
- **Domínios:** `atendaly.com` e `app.atendaly.com` na produção, `staging.atendaly.com` no staging, pela Cloudflare.
- **Ensaio:** subir a imagem da `main` num banco restaurado do backup (ou vazio, conforme D1) fora da produção e conferir health, login e migrations.
- **Janela:** publicar, conferir a lista do [plano de corte](../operacao/migracao-vercel-railway-2026-10-15.md), registrar SHA e deployment. Retorno: imagem anterior e volume antigo preservados.
- Backup agendado e monitor de saúde antes de abrir o cadastro.

### Fase 5 — Abrir

- Ligar cadastro e e-mail na produção, criar a conta administrativa, testar a jornada com uma conta real do Gabriel e registrar o primeiro ciclo pago.
- Convidar os primeiros profissionais.

### Em paralelo, sem bloquear

- #151 no staging, se D4 for aprovada: recompor, revisar, medir custo.
- CI mínimo no GitHub, se D5 for aprovada.
- Pendências menores da revisão: preço na prévia do atendimento pelo chat e chave de comando reutilizada entre criar e pagar despesa.

## Ordem sugerida e esforço

| Ordem | Fase | Depende de | Tamanho |
| --- | --- | --- | --- |
| 1 | Fase 1 | nada | 1 PR de interface |
| 2 | Fase 2 | D3 para o texto do botão | 2 PRs (backend com gate, interface) |
| 3 | Fase 3 | D2 | 2 a 3 PRs |
| 4 | Fase 4 | D1 e autorização | 1 PR de configuração e uma janela |
| 5 | Fase 5 | fases 1 a 4 | configuração |

## Regras de execução

- PRs pequenas, integradas em até um dia; nada de PR parada. Migration nova sempre com a data do dia do merge.
- Revisão independente (ADR-95) em autenticação, permissões, dinheiro e produção. Nessas, Gabriel lê o resumo da revisão antes do merge.
- Suíte completa com PostgreSQL antes de cada merge de backend; evidência no comentário da PR.
- Produção, envio a destinatários reais, IA real e custo novo só com autorização explícita de Gabriel na hora.
