# Operação e publicação

O estado operacional abaixo é o último verificado em 29/09/2026. O registro da integração em 30/09 não inclui nova inspeção de produção nem publicação.

## Arquitetura de hospedagem

Interface React/Vite e API .NET na mesma imagem Docker no Railway (a Vercel foi retirada em 23/10/2026: projeto apagado e `vercel.json` removido); hoje só o staging publica essa imagem, e a produção da Railway ainda roda apenas a API até o corte autorizado; PostgreSQL 18.6 em serviço privado com volume persistente. Não há porta pública do banco. Configuração parcial da API em .railway/railway.ts usa o SDK Railway; ela preserva banco/volume existentes. Segredos são configurados no provedor, nunca no repositório.

A base v2 `5614a97` foi publicada para teste interno em 28/09/2026. A implantação foi conferida por UI, API, SQL e restauração de backup; ver [relatório de entrega](../evidencias/entrega-v2-interna.md). O piloto, a [gestão empresarial](../evidencias/entrega-gestao-empresarial.md), o [cadastro por convite](../evidencias/entrega-cadastro-pelo-convite.md), a [comunicação local](../evidencias/entrega-comunicacao-local.md), a [proposta de horário](../evidencias/entrega-propostas-atendimento.md) e a [transferência empresarial](../evidencias/entrega-transferencia-atendimento.md) foram publicados depois. A alteração da escala está integrada em `c4f7328`, mas **não foi publicada**; [estado e recuperação](publicacao-acordo-horarios-pendente.md). As migrations de links, comunicação e propostas bloqueiam `Down` para preservar autorização e histórico. O roteiro de corte abaixo permanece como histórico operacional. Novas migrations seguem revisão própria e não devem reativar migração automática indiscriminadamente.

**Guarda antes da próxima janela:** confirmar que o Railway está aceitando novos uploads/deploys antes de parar a API. Na tentativa de 29/09, a plataforma recusou o upload com `Deploys have been paused temporarily` depois da parada; o esquema permaneceu anterior e a imagem saudável foi recuperada por rollback elegível. Não contratar plano para contornar a pausa sem decisão de Gabriel. Em falha **antes** da migration, retirar o preDeploy, confirmar esquema e elegibilidade `canRollback` da imagem anterior, recuperar e verificar `/health/ready`/monitor. Depois de migrar, não executar `Down` nem subir API incompatível: corrigir para frente ou ensaiar restauração isolada. [Registro exato](publicacao-acordo-horarios-pendente.md).

**Saída do vínculo integrada, ainda não publicada:** merge `fc7eb0b` da [PR #33](https://github.com/emmanuelulb/app-agendamentos/pull/33) em 30/09/2026. Conforme ADR-47, `MembershipExitWorker` da própria API verifica a cada minuto pedidos **aprovados** cuja data no fuso da agenda chegou e conclui automaticamente, sem novo clique, somente após resolução explícita de todos os atendimentos afetados. Um atendimento `Agendado` com data igual ou posterior à saída permanece pendente mesmo depois de terminar seu horário; proposta de mudança pendente também não resolve o original. Conclusão/falta, cancelamento ou remarcação/transferência aceita para destino compatível retiram a pendência. Pedido sem resposta após sete dias nunca é aprovado pelo worker.

O worker filtra pedidos com vínculo profissional ativo e sem pendências **antes** de limitar o lote a 100, para que pedidos bloqueados não impeçam os seguintes. Usa transação serializável, `FOR UPDATE OF r SKIP LOCKED`, revalidação e auditoria; conflito desfaz o lote e o próximo ciclo usa outro contexto. A política de saída protege reservas, séries e propostas no servidor. A migration de `SolicitacoesSaidaVinculo` bloqueia `Down` para preservar histórico; não iniciar esta API sobre banco sem a migration. Ver [contrato e limites](../contratos/empresas/sdd-v2-saida-vinculo.md). Nenhum serviço externo ou nova variável é exigido. Publicação está fora desta rodada; a escala anterior permanece com publicação pendente.

## Migração de hospedagem em preparação

O [procedimento Vercel → Railway de 15/10](migracao-vercel-railway-2026-10-15.md) prepara frontend e API numa imagem, preservando PostgreSQL privado. As instruções Vercel e os deployments abaixo conservam sua data: não comprovam que o corte já ocorreu. Configuração live, patch staged, domínio, compatibilidade de schema e links antigos precisam ser reconciliados antes da publicação.

## Configuração da API

- ConnectionStrings__Default: conexão à rede privada do PostgreSQL.
- Agenda__TimeZoneId: fuso IANA da unidade (instalação atual: America/Fortaleza).
- Jwt__Key, Jwt__Issuer, Jwt__Audience: chave aleatória e identificadores da autenticação.
- Cors__AllowedOrigins__0: origem HTTPS exata da interface, sem barra final.
- AllowedHosts: domínio da API e healthcheck.railway.app, além de localhost para diagnóstico interno.
- PORT: porta exposta pela plataforma. A aplicação a respeita e não depende de porta local fixa.
- Session__SecureCookie: `true` na publicação HTTPS; `false` apenas em QA local HTTP.
- Companies__Enabled: ausente ou `false` (padrão, [ADR-100](../../ADR.md#adr-100--módulo-de-empresa-desligado-no-servidor-por-padrão)); `true` só no QA local que exercita empresa.

CORS não aceita wildcard, origem HTTP externa ou caminho e só permite credenciais de origens exatas. Interface e `/api` saem da mesma origem, sem proxy. O JWT fica em memória; o cookie `AgendaSession` é HttpOnly, Secure e SameSite=Strict e restaura a sessão após recarga. A própria API aplica CSP, bloqueio de frames, HSTS, nosniff, Referrer-Policy e Permissions-Policy ([host estático](../../backend/Agendamentos.Api/Configuration/FrontendHosting.cs)). Proxies confiáveis e limites devem ser revistos se o tráfego ou a topologia crescerem; o limitador de login usa o endereço da conexão e não confia em cabeçalho enviado diretamente pelo cliente. Ver [contas e sessões](../contratos/contas-e-sessoes.md).

## Corte da v1 e publicação da v2

1. Revisar a PR e CI da ponta final. Executar build, testes de backend/PostgreSQL, migration, interface e regressões de sessão e autorização. Confirmar a decisão de publicação da nova IA e da ativação empresarial antes de chamar a v2 de produto completo.
2. Obter backup atualizado do serviço e comprovar restauração em banco isolado. No Mac configurado, `python3 scripts/rehearse-cutover.py` ensaia a migration `RetireLegacyPrototype` numa cópia descartável do último backup verificado e grava `work/cutover/migration-rehearsal.json`. Conferir remoção das cinco tabelas fictícias, preservação de contas/sessões e reaplicação idempotente. `Down` é bloqueado explicitamente antes de produzir DDL (ADR-37): dados eliminados não ressurgem. A pasta do relatório é criada no primeiro uso.
3. Planejar janela de manutenção. Impedir que a API antiga receba novas escritas e aguardar requisições ativas terminarem **antes** da mudança de schema. A configuração versionada da Railway deixa de usar migration automática em *pre-deploy*: ela poderia modificar as tabelas enquanto a instância v1 ainda atende. Revisar `npm run infra:plan` antes de aplicar configuração; não confirmar mudanças em volume/banco não previstas.
4. Executar `dotnet Agendamentos.Api.dll migrate` a partir da imagem nova em execução controlada na rede privada, com a API antiga parada. Validar o plano exato desse comando no ambiente Railway antes de usá-lo; a ordem importa mais que um comando presumido. Só então liberar a API nova e confirmar `/health/ready` 200.
5. Publicar a interface com `VITE_API_BASE_URL` ausente ou vazio para usar `/api` na mesma origem; a imagem única já compila a interface assim. Usar Node 22 e o lockfile. Não colocar JWT, chave ou conexão em variáveis VITE_.
6. No domínio canônico, validar login, restauração após recarga, logout, permissões por empresa, cadastro particular, agendamentos particular/empresarial, proteção de conflitos, cancelamento por link e inexistência das rotas antigas. Atualizar o agente de backup do Mac para a validação por versão antes de depender do monitoramento pós-corte.

O corte de dados antigos não exige atribuição de clientes ou reservas fictícios a uma pessoa/empresa. A conta do Identity é compartilhada e permanece. O [ADR-36](../../ADR.md) registra a decisão do responsável; este guia só é executável depois do ensaio e da revisão da ordem operacional real.

## Contas

Provisionar e recuperar contas conforme docs/auth.md. No ambiente remoto, executar a CLI dentro do serviço da API usando Railway SSH. A senha é enviada pela entrada oculta/stdin, sem argumento nem log. A conta inicial usa o e-mail fornecido pelo responsável e senha gerada entregue separadamente, fora do Git.

## Exclusão de conta a pedido

Segue o [contrato de exclusão de conta pessoal](../propostas/contrato-exclusao-conta-pessoal-2026-11-11.md) e a seção 9 dos termos 1.0. Prazo: até 15 dias depois do pedido.

1. Confira se o pedido chegou ao contato@atendaly.com a partir do e-mail da conta. Se veio de outro endereço, peça confirmação pelo e-mail da conta antes de seguir.
2. Abra **Contas → Excluir conta**. Se aparecer um impedimento, responda à pessoa explicando o que falta. Por exemplo: cancelar ou concluir os atendimentos futuros.
3. Se houver plano pago vigente, faça a devolução proporcional pelo mesmo meio do pagamento antes de excluir e marque a confirmação no formulário.
4. Informe a data em que o pedido chegou, redigite o e-mail da conta e digite `EXCLUIR`.
5. Copie a resposta pronta da tela e responda ao pedido pelo contato@atendaly.com.

O app guarda por 5 anos os ciclos pagos e um registro do pedido (e-mail, data do pedido e data da exclusão). A conta vira "Conta excluída", sem nome, e-mail, telefone nem senha. Contas com empresa, vínculo ou convite de empresa ainda não podem ser excluídas por esta tela.

## Massa de dados da apresentação

Comando único da [ADR-99](../../ADR.md#adr-99--massa-de-dados-da-apresentação-em-conta-demo-de-produção): preenche uma conta demo comum com uma barbearia fictícia (40 clientes com e-mail `@demo.atendaly.invalid`, 8 serviços, 6 meses de histórico, despesas e 3 semanas de agenda). Antes: a conta demo se cadastra pelo site, confirma o e-mail e recebe o plano pago pelo administrador com a referência contendo `conta-demo` (ex.: `Cortesia-conta-demo`; a referência aceita só letras, números, ponto, hífen ou sublinhado, então o espaço não vale); sem essa marca o comando recusa. Rodar pelo Railway SSH no serviço da API. Rodar no serviço da API de produção, com autorização de Gabriel:

```bash
dotnet Agendamentos.Api.dll seed-presentation-demo <e-mail da conta demo> --confirm-presentation-demo
```

O comando recusa conta de administrador, sem plano pago, sem e-mail confirmado ou com clientes, serviços ou despesas de outra origem. Rodar de novo só completa o que falta até o dia; rodar na véspera da apresentação deixa a agenda do dia cheia. Cliente, serviço ou despesa criado à mão na conta demo durante ensaios faz a nova execução recusar; apague-os antes. Para apagar a massa, exclui-se a conta demo pelo procedimento de exclusão.

## Logs e saúde

/health/live confirma processo; /health/ready confirma conexão e migrations. O health check do Railway é uma barreira de publicação, não um monitor contínuo. Consultar logs com a CLI vinculada ao serviço correto. Nunca habilitar log de dados sensíveis nem publicar tokens, connection strings ou dumps em logs/artefatos de CI.

Uma falha interna registra apenas o tipo da exceção e o SQLSTATE do PostgreSQL, se houver. Para investigar um 500 de concorrência, compare esses campos com as respostas e o estado do banco; a mensagem bruta da exceção não deve aparecer no log nem na resposta ao cliente. Esta instrumentação ainda precisa de validação após publicar o corte.

**Comunicação local publicada:** `AddLocalCommunicationOutbox` foi aplicada em 29/09/2026. O worker da API busca jobs vencidos a cada 30 segundos e os captura somente em `LocalInboxEntries`. Não há variável de provedor nem envio externo. Se a captura falhar três vezes, o job permanece `Failed` para reenvio ou correção pela tela autorizada; o log contém só o tipo de falha do lote. Monitorar a contagem de pendências pela interface/API do contexto, sem consultar ou imprimir e-mail/corpo em logs. O `Down` da migration é bloqueado para preservar histórico. A publicação ensaiou 18→19 no backup restaurado, retirou a API antiga, verificou captura no domínio e restaurou o backup posterior. [Entrega e IDs](../evidencias/entrega-comunicacao-local.md).

**Proposta de horário publicada:** as migrations 19→21 criaram histórico de propostas e vínculo opcional do aviso local, com `Down` bloqueado. O worker expira propostas vencidas; a equipe pode revogar pendência pela interface. O antigo `PUT .../reagendar` responde 409, sem escrita: integrações externas precisam usar proposta e aceite pelo link. A API antiga foi retirada antes da migration; o preDeploy temporário já está vazio. Backup, smoke público, operação no Mac e limites estão em [entrega](../evidencias/entrega-propostas-atendimento.md).

## Backup e recuperação

**Ensaio sintético local do esquema atual:** `scripts/tests/test_backup_restore.py` preserva fases antigas e restaura também a última migration do projeto, com histórico completo, cinco registros relacionados, inventário/fingerprints idênticos e três exclusões contextuais. Rejeita checksum incorreto e proteção ausente. Transporte/leitura SQL usam UTF-8 explícito no Windows. Executar com `python -m unittest discover -s scripts/tests -p test_backup_restore.py -v`, depois de build Release/ferramenta EF declarada/Docker disponíveis; não instala runtimes. [Resultado e limites](../evidencias/ensaio-restauracao-v2-atual.md). Exclusivamente banco descartável: não substitui verificar backup real antes de uma publicação autorizada.

O verificador lê o histórico EF do banco restaurado: exige as duas constraints antigas antes da v2, acrescenta as contextuais durante coexistência e exige somente as três contextuais depois do corte. A ausência de uma proteção exigida continua invalidando o backup, mesmo com inventário idêntico. `python3 scripts/verify-backup.py` reutiliza o snapshot consistente e a mesma restauração isolada do monitor: grava um pacote privado `.tar` com dump/inventário e `work/deploy/backup-verification.json`. Requer a configuração SSH local já existente; não modifica produção.

Usar pg_dump em formato custom no serviço PostgreSQL e baixar o arquivo por canal autenticado. Guardar com acesso restrito, checksum e data. Validar pg_restore em banco descartável antes de depender do backup. Não restaurar sobre a base ativa sem uma decisão explícita de recuperação.

Comandos de referência dentro do serviço: `pg_dump -U agendamentos -d agendamentos -Fc -f /tmp/agendamentos-backup.dump`. Para restauração em banco isolado: `pg_restore --exit-on-error --no-owner --no-privileges -U agendamentos -d BANCO_DESCARTAVEL backup.dump`.

A atualização normal não apaga volume. Voltar a uma imagem anterior só é seguro quando compatível com o schema atual; não executar Down de migration em produção como tentativa automática. Se o schema for incompatível, corrigir para frente ou restaurar backup em ambiente separado e validar antes de trocar tráfego.

**Cadastro pelo convite publicado para teste interno:** `AddCompanyOnboardingLinks` adicionou uma referência opcional em `AccountLinks`. A migration 17→18 foi ensaiada em backup restaurado, executada no preDeploy temporário da nova imagem e verificada por `/health/ready`, leitura agregada do banco e backup pós-publicação. A API antiga ficou `REMOVED` antes de liberar a interface; o preDeploy foi retirado e conferido vazio. Depois da primeira emissão de link empresarial, a API anterior não verifica revogação do convite e **não é retorno seguro**. O `Down` é bloqueado. [Entrega, IDs e limites](../evidencias/entrega-cadastro-pelo-convite.md).

Evidências de publicação, backup e restauração serão registradas no relatório final após execução efetiva.


## Instalação verificada

Os IDs abaixo documentam a primeira publicação do MVP em 08/09/2026. A publicação posterior da evolução E1–E4, no commit de aplicação `2424497`, e seus IDs de deploy estão em [entrega da evolução](../historico/v1/entrega-evolucao.md). A implantação v2 posterior está registrada no relatório de entrega citado acima.

- Interface: https://app-agendamentos-alpha.vercel.app (retirada em 23/10/2026 junto com o projeto Vercel)
- API: https://api-production-ef992.up.railway.app
- Projeto Railway app-agendamentos; PostgreSQL 18.6 privado, volume de 500 MB, sem TCP público.
- Aplicação no commit f245898: API deployment 939a8f92-486a-4f2b-823c-4121044080ed; frontend deployment dpl_mAaJLyU6AxYxMBW5TzU6y691UCdd.
- Health 200, login público, fluxo UI e permissões confirmados; backup de 08/09/2026 restaurado em banco isolado com inventário de sete tabelas idêntico e duas constraints presentes. A base ativa não foi sobrescrita.
- Chave administrativa dedicada registrada na conta do responsável; material privado e configuração ficam fora do Git. Para outra máquina, registrar uma chave própria e usar Railway SSH, sem copiar segredos para o repositório.
- Registros de publicação com prefixo QA foram preservados para auditoria; reservas finais canceladas e catálogos do fluxo final inativos. Uma conta de prestador QA também foi mantida. A lista de IDs está no relatório privado de execução.

A imagem usa autenticação de banco por senha na rede privada. Um aviso de biblioteca GSS/Kerberos apareceu no comando administrativo, sem impedir a operação; Kerberos não é utilizado por este projeto. Não desabilitar validação de certificados para contornar configuração de ferramentas locais.

## Piloto empresarial publicado para teste interno

A gestão empresarial da PR #21 foi publicada no mesmo serviço: API Railway `ecd8de18-aca1-49f3-a8a5-98bc591c9414` e interface Vercel `dpl_EqaoYdeaH3779jmDWrNiC92YdHFF`. Não houve migration. O backup anterior `agenda-20260928T231323Z-bebdd036.tar` e o posterior `agenda-20260928T232051Z-a06e7e40.tar` foram restaurados e verificados; o monitor ficou sem falhas. A [entrega](../evidencias/entrega-gestao-empresarial.md) registra a jornada pública sintética e as limitações.

Executar no ambiente administrativo da API, com acesso de infraestrutura já autorizado:

```bash
dotnet Agendamentos.Api.dll set-company-pilot --company-id UUID --enabled true --reason "Teste interno autorizado"
```

Usar `--enabled false` para desativar. O comando exige empresa existente e motivo de até 500 caracteres; não inserir dados pessoais ou segredos no motivo. Não modifica assinatura, cobrança ou capacidade. Não há endpoint HTTP de ativação. Repetição não gera novo evento. A coluna nova e o motivo da auditoria exigem `AddCompanyPilotAccess`; a base publicada já recebeu essa migration na versão 5aefd41. Ative somente a empresa interna autorizada e registre o motivo.
