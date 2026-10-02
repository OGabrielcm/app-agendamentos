# Decisões de hospedagem e IA — 02/10/2026

Estado: recomendações para escolha de Gabriel; nenhuma contratação, recurso externo, troca de provedor, publicação, migration de produção ou inferência foi executada nesta análise. A autorização desta rodada permite preparar código e PR; merge e publicação permanecem suspensos enquanto a hospedagem estiver adiada.

## Recomendação para esta decisão

Preservar os serviços existentes durante a comparação. Para operação contínua, a primeira opção é manter a topologia atual se a Railway permitir a publicação pretendida, o custo for aceito e a recuperação continuar comprovada. A alternativa prioritária é API em container no Render com PostgreSQL externo, condicionada à compatibilidade e aos limites do plano. Neon e Supabase são candidatos ao **banco**; não substituem a API .NET nem hospedam automaticamente o modelo.

Não há recomendação de contratação nesta rodada. A pausa registrada em [29/09/2026](publicacao-acordo-horarios-pendente.md) ocorreu antes da migration e foi recuperada com a imagem anterior; ela não prova pausa atual. A versão realmente implantada, a capacidade atual de deploy e o plano contratado precisam de consulta operacional autorizada. HTTP 200 isolado não identifica o commit publicado.

Para a IA, conservar a finalidade provisória de resumo da própria agenda e explicação das lacunas, somente leitura, mantendo a feature desligada até a avaliação real. Comparar o benefício do modelo com uma baseline determinística antes de definir a finalidade definitiva ou a execução hospedada. O [roteiro de avaliação](roteiro-avaliacao-ia-leitura.md) prepara essa comparação sem instalar runtime/modelo.

## Limite da pesquisa oficial

Em 02/10/2026, as 14 consultas HTTPS da tabela de fontes foram recusadas pelo proxy com `Tunnel connection failed: 403 Forbidden`. Não houve bypass, alteração de rede ou tentativa de contratar um plano. A recusa ocorreu antes de obter a página: nem o conteúdo atual nem a existência final desses caminhos foi confirmada.

Assim, **preços e limites gratuitos atuais não estão verificados**. Suspensão por inatividade/consumo, expiração de banco ou crédito, persistência, retenção de backups, restauração, limites de conexões/armazenamento/egress e cobrança automática continuam pendentes para cada provedor. Não usar números lembrados ou condições históricas como se fossem consulta oficial atual. Salvar adições de domínios em um draft não comprova aplicação de rede no runtime; só repetir consultas após mudança de estado ou diagnóstico significativo.

## Separação dos componentes

| Componente | Implementação inspecionada                                                                                                                              | Consequência para escolher hospedagem                                                                                                                                              |
| ---------- | ------------------------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Interface  | React/Vite estático; Vercel com encaminhamento `/api` e cabeçalhos de segurança em [vercel.json](../frontend/vercel.json).                              | Pode continuar separada. Outra hospedagem estática precisa reproduzir encaminhamento, políticas de cache e proteção; não presumir equivalência de plano gratuito.                  |
| API        | ASP.NET Core/.NET 10; [Dockerfile](../Dockerfile) fixa SDK 10.0.400 e runtime 10.0.11; [Program](../backend/Agendamentos.Api/Program.cs) aceita `PORT`. | Container é o caminho existente; confirmar suporte do host, recursos, build, health check e operação contínua. Não exigir runtime .NET nativo do provedor se Docker for suportado. |
| Banco      | PostgreSQL 18.6 no [compose](../docker-compose.yml) e nos registros operacionais; EF/Npgsql, `btree_gist` e exclusões GiST nas migrations.              | Confirmar major e extensão disponíveis, permissão para instalá-la, transações/locks e restauração. Banco SQL genérico ou major inferior não é substituto já validado.              |
| Modelo     | Ollama por `http://127.0.0.1`, somente `qwen3:4b`; runtime/modelo ausentes da imagem de produção atual.                                                 | Exige capacidade e runtime no mesmo namespace de rede da API. Serviço separado ou computador do usuário não atende esse loopback automaticamente.                                  |

## Requisitos e compatibilidades

As verificações abaixo são leitura de fontes do repositório, não prova de um destino provisionado.

| Requisito do app           | Evidência local                                                                                                                                                | Verificação externa antes de aceitar o destino                                                                                                                                                                               |
| -------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Persistência e PostgreSQL  | [Migrations](../backend/Agendamentos.Api/Data/Migrations), sessões, fila e histórico estão no banco.                                                           | Major compatível com o backup de origem, volume/storage durável, extensão `btree_gist`, exclusões GiST, quotas e política de expiração. Não presumir restauração suportada de PostgreSQL 18 em major inferior.               |
| Concorrência               | Exclusões e transações serializáveis; `FOR UPDATE ... SKIP LOCKED` nos workers.                                                                                | Executar regressões reais de disputa e restauração no destino; validar conexão direta/pooled escolhida, sem substituir teste PostgreSQL por mock.                                                                            |
| Migrations controladas     | `dotnet Agendamentos.Api.dll migrate`; startup HTTP não altera o schema.                                                                                       | Acesso administrativo restrito e execução controlada; impedir migration automática enquanto API incompatível continua escrevendo.                                                                                            |
| Processos em segundo plano | Notificações e expiração de propostas: ciclos de 30s; saída do vínculo: 60s, dentro da API.                                                                    | Uma API suspensa deixa de executar ciclos. Verificar disponibilidade, retomada de pendências e tolerância a atraso; não presumir worker gratuito separado.                                                                   |
| Banco serverless           | Os workers consultam o banco repetidamente enquanto a API está ativa.                                                                                          | Medir se o polling impede suspensão e consome cota/crédito. Suspensão gratuita anunciada não prova economia neste workload.                                                                                                  |
| Sessões e navegador        | Cookie opaco `AgendaSession`, hash em `BrowserSessions`, `SecurityStamp` e JWT; cookie `/api`, Secure, HttpOnly, SameSite=Strict.                              | Preservar tabelas e configuração JWT por fluxo seguro, mesma origem pública e encaminhamento `/api`; testar login/recarga/logout/revogação. Mudança de domínio pode exigir novo login. Não alterar credenciais nesta rodada. |
| Backup e recuperação       | [Ensaio v2 atual](ensaio-restauracao-v2-atual.md) e [operação](operacao.md).                                                                                   | Retenção, frequência, exportação, proteção, recuperação e custos do plano; comprovar restauração isolada do backup pertinente. Backup listado no painel não é ensaio aprovado.                                               |
| Modelo local               | Endpoint/modelo validados em [AgendaAssistantOptions](../backend/Agendamentos.Api/AI/AgendaAssistantOptions.cs); uma inferência simultânea e cotas em memória. | Memória, licença, digest, latência e persistência do modelo. Reinício zera cotas; múltiplas réplicas não formam uma cota global.                                                                                             |

## Comparação provisória de alternativas

| Alternativa                                                   | O que aproveita                                                      | Principal condição/risco                                                                                                                                                         | Recomendação nesta rodada                                                                                      |
| ------------------------------------------------------------- | -------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------- |
| Railway: API + PostgreSQL atuais; frontend Vercel             | Topologia e recuperação já registradas, sem novo movimento de dados. | Situação atual de deploy, custo/consumo, persistência e backups precisam de verificação; a pausa histórica não determina o presente.                                             | Primeira opção se disponibilidade e orçamento forem aceitos. Preservar os recursos enquanto se decide.         |
| Render API + Neon                                             | Imagem .NET existente; separação API/banco.                          | Confirmar plano da API sem suspensão para os workers; PostgreSQL/`btree_gist`, compute, conexões, storage, egress e recuperação no Neon.                                         | Candidato prioritário a ensaio sintético se manter Railway deixar de atender orçamento/operação.               |
| Render API + Supabase                                         | Mesma imagem; PostgreSQL externo.                                    | Confirmar major oferecido e extensão; política de inatividade, backups/exportação, recursos e cobrança. Recursos adicionais do Supabase não substituem as regras/sessões da API. | Segunda opção de banco, subordinada à compatibilidade; não migrar para major inferior presumindo equivalência. |
| Host de containers/VPS + PostgreSQL 18                        | Permite controlar runtime, banco e eventual loopback do modelo.      | Operação de TLS, atualizações, disponibilidade, capacidade e recuperação passa ao responsável; preço não verificado.                                                             | Alternativa técnica quando esse trabalho operacional for aceito, não recomendação automática de economia.      |
| Frontend Vercel ou alternativa estática como Cloudflare Pages | Build Vite pode permanecer independente da API/banco.                | Confirmar termos do plano, limites, encaminhamento `/api`, cookies, cache e cabeçalhos.                                                                                          | Manter Vercel durante a decisão; mudança opcional não resolve banco/API/modelo.                                |

Um arranjo gratuito que suspenda serviços pode servir à demonstração com atraso explicitamente aceito. Não considerá-lo operação contínua equivalente enquanto os contratos de workers e recuperação não forem demonstrados. Sem consulta oficial atual, nenhuma alternativa foi classificada como gratuita permanente ou protegida contra cobrança.

Antes de escolher um plano, registrar em uma mesma planilha: mensalidade mínima, créditos temporários, cobrança excedente/automática, mecanismo de limite de gasto, compute/RAM, armazenamento/backup, conexões/egress, suspensão, expiração/exclusão e procedimento de exportação. Todos esses valores permanecem **não verificados** nesta análise. Limite configurável, quando existir, deve ser validado no plano escolhido, não presumido como teto de cobrança.

## Transição e recuperação futuras

Este é um procedimento condicional para uma rodada posteriormente autorizada; não executa ações em produção.

1. Confirmar destino, orçamento e janela; inventariar commit/imagem efetivamente implantados, schema, major do banco, volume, domínio, workers e configuração, sem imprimir segredos. Confirmar se o provedor aceita o deploy candidato **antes** de parar a API existente.
2. Em recursos de teste autorizados, restaurar backup pertinente num banco isolado compatível; validar inventário, constraints, histórico e aplicação idempotente das migrations do pacote exato. Exercitar persistência/concorrência, sessões e os três workers. O ensaio sintético existente não comprova restauração atual da produção.
3. Preparar configuração pelo mecanismo seguro do provedor, preservando bindings necessários; nenhuma credencial deve passar por chat, Git ou relatório. Preparar a mesma origem `/api`, CORS, cache e cabeçalhos; manter IA desligada. Não deixar duas APIs de versões incompatíveis escreverem no mesmo banco.
4. Na janela aprovada, impedir novas escritas e aguardar requisições ativas; gerar backup final e comprovar sua restauração. Aplicar migrations controladas com a imagem candidata; validar schema/readiness e liberar tráfego somente após a prova prevista. Não habilitar preDeploy presumindo que ele elimina a instância antiga antes da migration.
5. Validar identidade da versão, jornada sintética no domínio, login/recarga/logout/revogação, constraints e retomada dos workers; obter backup posterior restaurado. Manter a origem anterior preservada durante a janela de recuperação definida; excluir recursos/dados exige autorização própria.

Se falhar **antes** de alterar o schema, retirar comandos temporários de migration, confirmar banco intacto e elegibilidade da imagem anterior; recuperar pelo mecanismo oficial e validar versão/readiness. Não presumir que uma implantação marcada removida permite rollback.

Se falhar **depois** de alterar o schema, manter manutenção e corrigir para frente, ou ensaiar restauração isolada antes de qualquer substituição aprovada. Não executar `Down`, subir API incompatível ou simplesmente apontar de volta ao banco antigo depois que houve novas escritas: primeiro definir reconciliação e perda máxima aceitável. Registrar RPO/RTO propostos e testes; valores ainda não foram escolhidos.

## IA: finalidade e execução a escolher

O [adaptador atual](../backend/Agendamentos.Api/AI/OllamaAgendaAssistantModel.cs) organiza referências por quantidade de atendimentos/duração de lacunas; a aplicação calcula os fatos e produz o texto. Essas ordenações também são determinísticas. Correção técnica da chamada não basta para justificar inferência, memória e espera.

| Alternativa dentro do problema             | Benefício a comprovar                                                  | Consequência                                                                                                                                                                                        |
| ------------------------------------------ | ---------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Resumo/lacunas com baseline determinística | Resolver as mesmas tarefas com clareza e menor espera.                 | Candidato de comparação; não foi implementada alteração de produto neste documento. Se escolhida, revisar formalmente finalidade/requisito de IA sem apagar sua base ou declarar IA real concluída. |
| Organização atual por modelo local         | Reduzir esforço perceptível além do cálculo/ordenação determinísticos. | Preserva o contrato existente; exige avaliação real e humana antes de habilitar.                                                                                                                    |
| Futuro resumo empresarial somente leitura  | Ajudar a coordenação de uma empresa, dentro das permissões.            | Finalidade adicional depende de decisão e contrato próprio de dados/autorização; não está implementada nem autorizada por este roteiro.                                                             |

Recomenda-se começar pela comparação das duas primeiras opções. Não criar conversa livre, assistente de escrita ou arquitetura genérica de provedores antes da escolha. O modelo do agente que desenvolve o código não é o modelo executado pelo aplicativo e não comprova sua integração.

## Escolhas pendentes para Gabriel

1. **Hospedagem:** orçamento mensal máximo e tolerância à suspensão/atraso; manter Railway condicionada à verificação, ou autorizar futuramente ensaio de Render com banco externo compatível. Zero despesa nova continua a regra até essa escolha.
2. **Continuidade/recuperação:** perda máxima aceitável e prazo de recuperação, responsabilidade pelos backups/monitoramento e exportação; escolher com ensaio e condições oficiais revalidadas.
3. **IA:** benefício esperado sobre resumo/lacunas e critério de utilidade; aceitar baseline como comparação, sem presumir retirada do requisito de IA.
4. **Execução do modelo:** equipamento/local de inferência e capacidade disponíveis. Mac/Windows local, cloud e máquina do usuário têm topologias distintas; loopback da API hospedada não aponta ao computador do usuário. Serviço remoto ou modelo diferente exige decisão e revisão de contrato.

## Fontes oficiais e estado da consulta

Data de todas as tentativas: **02/10/2026**. Resultado de todas: **403 no túnel HTTPS do proxy; conteúdo não acessado**. Links são destinos para revalidação, não evidência de limites/preços atuais.

| Fonte                                                                                | Assunto a revalidar                                         |
| ------------------------------------------------------------------------------------ | ----------------------------------------------------------- |
| [Railway planos](https://docs.railway.com/reference/pricing/plans)                   | Créditos, mensalidade, consumo e condições de planos.       |
| [Railway backups](https://docs.railway.com/volumes/backups)                          | Volume, retenção, recuperação e cobrança.                   |
| [Railway suspensão](https://docs.railway.com/reference/app-sleeping)                 | Suspensão e retomada.                                       |
| [Render gratuito](https://render.com/docs/free)                                      | Quotas, suspensão, expiração e persistência por componente. |
| [Render PostgreSQL](https://render.com/docs/postgresql)                              | Versões, persistência e recuperação.                        |
| [Render Docker](https://render.com/docs/docker)                                      | Build/runtime de container e limitações.                    |
| [Neon planos](https://neon.com/docs/introduction/plans)                              | Compute, storage, conexões, créditos e cobrança.            |
| [Neon extensões](https://neon.com/docs/extensions/pg-extensions)                     | Disponibilidade/permissão de `btree_gist`.                  |
| [Neon versões](https://neon.com/docs/introduction/postgres-version-policy)           | Compatibilidade PostgreSQL e upgrade.                       |
| [Supabase billing](https://supabase.com/docs/guides/platform/billing-on-supabase)    | Planos, quotas, inatividade e cobrança.                     |
| [Supabase backups](https://supabase.com/docs/guides/platform/backups)                | Retenção, exportação e recuperação.                         |
| [Supabase upgrades](https://supabase.com/docs/guides/platform/upgrading)             | Major PostgreSQL e upgrade.                                 |
| [Vercel Hobby](https://vercel.com/docs/plans/hobby)                                  | Termos, finalidade permitida e limites da interface.        |
| [Cloudflare Pages limites](https://developers.cloudflare.com/pages/platform/limits/) | Limites e adequação da hospedagem estática.                 |

As fontes locais [operação](operacao.md), [pausa/recuperação histórica](publicacao-acordo-horarios-pendente.md), [SDD da IA](sdd-v2-assistente-agenda-local.md), [entrega da IA](entrega-assistente-agenda-local.md) e os arquivos de código vinculados sustentam somente os fatos do projeto. Não substituem documentação atual dos provedores.
