# Histórico de mudanças

## Organização documental — ainda não lançada

- Entradas de continuidade condensadas com originais integrais verificáveis; índice e catálogo por finalidade/domínio, preservando contratos, propostas e evidências.
- Links canônicos e atalhos de compatibilidade; arquitetura e guias locais reconciliados com o código v2.
- Validação documental offline em Python stdlib e CI próprio; aplicação, banco, dependências e produção sem alteração neste recorte.

## Ainda não lançado

- Teste de 30 dias do Financeiro no plano grátis (ADR-88, aguardando Codex): data de criação da conta (migration `AddUserCreatedAt`), leitura e lançamentos liberados no teste, bloqueio no servidor depois (`FINANCEIRO_BLOQUEADO`), exportação sempre liberada; aviso de dias restantes e tela de bloqueio no Financeiro.

- Roteador Haiku 5.5 na conversa (ADR-87, aguardando Codex): pacote oficial `Anthropic`, só no staging sintético com `AssistenteAnthropic__Enabled` e `ANTHROPIC_API_KEY`; o modelo vê só a mensagem e o esquema das ferramentas e cai no roteador local em qualquer falha.

- Conversa com o assistente (ADR-86, aguardando Codex): `POST /api/v2/assistente/conversa` escolhe a ferramenta MCP por um roteador local trocável, sem modelo externo; resposta sempre escrita pelo servidor.

- Ferramenta MCP `criar_atendimento` (ADR-85, aguardando Codex): prévia e código de confirmação de 10 minutos; só grava com o código; pergunta horário e nome repetido em vez de adivinhar.

- Servidor MCP interno (ADR-84, aguardando Codex): `POST /api/v2/mcp` em JSON-RPC 2.0, limitado ao usuário logado, com `resumo_financeiro` (só plano pago) e `clientes_assiduos`. Sem dependência nova nem IA externa.

- Remarcação direta do autônomo (ADR-83, aguardando Codex): `POST /api/v2/particular/agendamentos/{id}/remarcar` move o mesmo atendimento com as validações da criação, cota só ao mudar de mês, limpeza de confirmação/chegada, link e proposta anulados, avisos locais refeitos e auditoria. `PUT .../reagendar` segue 409.

- Vercel retirada em 23/10/2026: projeto apagado, `vercel.json`, `frontend/vercel.json` e `frontend/.vercelignore` removidos; o monitor local deixa de checar a interface antiga. Staging renomeado para `app-agendamento-staging.up.railway.app`.

- Backend de cadastro aberto sintético, desligado por padrão: senha e aceite só após link, cota global de 50 contas novas/hora e prazo de sete dias com limpeza que preserva histórico/FKs. Textos legais, dados reais e links na tela de login continuam bloqueados.

- Verificação e recuperação self-service sintéticas, desligadas por padrão: finalidade exata, consumo/auditoria atômicos, revogação após troca de senha e aviso local; limite por IP com suporte a proxies explicitamente confiáveis. Recuperação administrativa e login publicados preservados; envio externo fechado.

- Fila sintética de mensagens de conta: reserva serializável, orçamento de três tentativas, fencing e captura só de metadados. Transporte exclusivamente local, flags desligadas e sem endpoints novos nesta etapa; verificação, recuperação e cadastro seguem em PRs próprias.

- Hospedagem unificada preparada: React/Vite na imagem ASP.NET do Railway, fallback público restrito, headers e cache sem dependência do proxy Vercel; testes e gate de imagem. [Plano de corte e rollback](docs/operacao/migracao-vercel-railway-2026-10-15.md). Integração e publicação pendentes.

- M2 #82, em draft: prévia v0.2 com digest dos fatos de consentimento, criação Serializable com decisão/auditoria atômicas, replay e consultas de detalhe/comando/lista com visibilidade atual, filtros e paginação vinculada ao ator/contexto. Recusa/desistência e materialização de expiração/invalidação são atômicas; sem reserva/hold na criação. Worker expira em lotes serializáveis, com causal no início e registro tardio. Aceites explícitos/efetivação atômica estão em validação, com snapshot consentido e aviso apenas local; consumidor profissional e UI de escrita continuam pendentes. Sem integração/publicação. [Estado e evidências](PROGRESS.md).

- F2 candidata: despesa particular única e pagamento como fatos imutáveis, comandos recuperáveis e UI em Planos e financeiro; exclusões nominais de auditoria preservam privacidade e paginação. Composição da #83 em revisão, sem publicação. [Estado e gates](PROGRESS.md).

- A1: quatro funções financeiras já aceitas pelo servidor aparecem em Equipe e permissões, com grupos de agenda/financeiro e aviso sobre despesas/exportação empresariais ainda em preparação. Composição da #81 em revisão; sem novo backend, migration ou publicação. [Estado e gates](PROGRESS.md).

- Composição da #59 com identidade: contagem agregada F1 nas prévias de privacidade, sem valores/IDs financeiros ou elegibilidade de exclusão; testes de identidade preservados e mensagem de financeiro parcial coberta em desktop/celular. [Contrato consumidor](docs/contratos/privacidade/contrato-consumidor-f1-inventario-2026-10-08.md); CI/integração pendentes.

- Candidata de unificação persistente da PR #62: preserva IDs históricos e F1, grava escolhas explícitas e resolve a identidade corrente; exportações pessoal/empresarial passam aos schemas 3/2. Integração e publicação permanecem estados separados em [PROGRESS](PROGRESS.md).
- A resposta de confirmação usa datas realmente persistidas pelo PostgreSQL, mantendo fingerprint idêntico ao detalhe, à lista e ao replay. Acrescentadas provas de migration preenchida, decisão terminal/Down protegido e jornadas reais desktop/celular.

- M2 na PR #49: prévia real de atendimento fora do acordo habitual com escala atual, contexto, impedimentos globais e dois aceites explícitos pendentes; API/PostgreSQL readonly e UI que descarta resultados antigos. [Contrato](docs/contratos/agenda/contrato-m2-excecao-pontual-2026-10-07.md), [gates/estado/retomada](docs/evidencias/entrega-m2-excecao-pontual-2026-10-07.md). Sem reserva, proposta, hold, aviso, schema ou publicação; escrita condicionada a revisão e decisões críticas. Base efetiva `f56c94d` incorpora #42/#44; registros seguintes conservam consultas históricas.

- Integradas #47 → #46 → #45 em main `9dce9c8`, com CI final das três pontas aprovado e árvores integradas iguais às fontes testadas/revisadas. O runner reinicia somente a API QA identificada antes de cada arquivo, preservando PostgreSQL e o limite de autenticação. Correções financeiras locais preservam a política efetiva na exportação e entradas monetárias sem truncamento nativo. [Checkpoint atualizado](docs/planejamento/checkpoint-orquestracao-2026-10-05.md) distingue integrações confirmadas, pós-merges intermediários cancelados pela concorrência e gate da main final `37387488590` aprovado, pontas financeiras #42/`cd96d85` e #44/`1a9b84d` publicadas/revisadas com CIs finais PR/push aprovadas e **MERGE HOLD** factual de #42/#44; produção permanece sem verificação.

- Consulta histórica de 22:40 UTC: ciclo dos três Devs entregue, com chats `completed/idle`: #41 integrada em `367c9fa`, CI final/pós-merge aprovados e pós-merge de #39 aprovado. [Fila atual](docs/planejamento/checkpoint-orquestracao-2026-10-05.md) mantém #44/#45/#46 sem integração, QA/composições em revisão e **MERGE HOLD** de #42/#44 pelo pre-deploy/migration no Railway não confirmado. Sem alteração de limiter ou migration manual de produção.

- Retomada manual dos três Devs pelo usuário, com chats `active/inProgress` confirmados em 05/10 às 21:47 UTC (18:47 em Fortaleza). [Checkpoint atualizado](docs/planejamento/checkpoint-orquestracao-2026-10-05.md) separa tentativa 3 dos gates #41/#42/main, contratos iniciais publicados sem aprovação e escopos independentes. #42 mantém **MERGE HOLD**; nenhuma automação de envio/retomada ou mudança de decisão de produto.

- Termos monetários e snapshot implementados e verificados localmente na PR #44, dependente da fundação #42 em MERGE HOLD. Contrato publicado antes do código; calendário sem cortes, sem cobrança/lançamento automático. [Entrega](docs/evidencias/entrega-termos-monetarios-snapshot-2026-10-05.md).

- PR #45: exportação empresarial operacional básica pelo dono atual, com contatos empresariais e metadados, snapshot readonly/revalidação e limites sem truncamento. Financeiro/auditorias excluídos. [Contrato](docs/contratos/privacidade/contrato-exportacao-empresarial-operacional-2026-10-05.md) e [estado/evidências](docs/evidencias/entrega-exportacao-empresarial-operacional-2026-10-05.md); em revisão, sem publicação comprovada.

- G3 catálogo: edição de serviço historicamente próprio exige vínculo atual de profissional ativo em `PorProfissional`, salvo proprietário da empresa ou `CatalogoGerir` vigente. Retorno como atendente sem concessão recebe `canEdit:false` e PUT 404. Snapshots de reservas, propostas e histórico conservam o contrato existente após edição/inativação. [Contrato](docs/contratos/agenda/contrato-agenda-g3-catalogo-2026-10-05.md), [evidências e limites](docs/evidencias/entrega-agenda-g3-catalogo-2026-10-05.md). Fatia independente, sem migration ou publicação; não encerra G3.

- Consolidado o [checkpoint de coordenação de 05/10](docs/planejamento/checkpoint-orquestracao-2026-10-05.md): integrações #38/#40/#37, resultados de #39/#41 e CI da main, correção somente de testes de notificações e próximas retomadas. Fundação financeira #42 aprovada localmente e publicada no GitHub, com merge retido pelo processo de migrations/publicação não verificado. Nenhuma declaração de produção ou automação de retomada dos chats.

- Orquestração cloud ativada: autorização do coordenador para revisão/merge/fechamento, fila por dependências e protocolo dos três Devs para consultar contratos e revisões. Distingue consulta durante execução de retomada de chat inativo; nenhuma automação/gatilho de chat foi instalada. [Plano](docs/planejamento/orquestracao-cloud-2026-10-05.md), [protocolo](docs/planejamento/protocolo-revisao-cloud-2026-10-05.md).

- G2.2 acrescenta prévia autorizada de unificação: sobrevivente e origem explícita de nome/e-mail/celular/situação, contagem das associações e conflitos. PostgreSQL READ ONLY, sem resolver revisões, alterar clientes ou confirmar unificação; sem migration/dependência nova. [Contrato](docs/contratos/agenda/contrato-paralelo-agenda-2026-10-05.md).

- Inventário e prévias readonly da conta/encerramento empresarial definitivo, owner-only para empresa e sem execução destrutiva. Contagens incluem agenda, vínculos, comunicações/capturas, autoria e referências; elegibilidade indeterminada enquanto financeiro/resolução/política/backups não estão definidos e integrados. [Contrato](docs/contratos/privacidade/contrato-paralelo-privacidade-2026-10-05.md), [entrega/validação](docs/evidencias/entrega-privacidade-inventario-2026-10-05.md), PR #37 em rascunho. Sem migration, merge ou publicação.

- Consulta readonly/paginada em Minha conta para operações particulares existentes, com associação de ação/recurso/contexto, referências verificadas e autores nulos identificados sem inventar usuários de clientes. [Contrato V1.3](docs/contratos/auditoria/contrato-auditoria-particular-2026-10-05.md), [entrega/validação](docs/evidencias/entrega-auditoria-particular-2026-10-05.md), [PR #39 draft](https://github.com/OGabrielcm/app-agendamentos/pull/39). Não integrada/publicada.

- G3 séries: o gerador e os formulários particular/empresarial exigem quantidade inteira de 2 a 120, bloqueando frações sem arredondar. Frequências e decisões de mês ausente preservadas; API continua recebendo a lista escolhida. [Contrato e verificação](docs/contratos/agenda/contrato-agenda-g3-series-2026-10-05.md). Fatia em revisão, sem publicação.

- Fundação financeira implementada e verificada localmente: direitos por contexto/ciclo/origem, piloto separado de benefícios pagos e versões futuras de aprovação de ausência com aceite e aviso local. [Contrato da frente](docs/contratos/financeiro/contrato-paralelo-financeiro-planos-2026-10-05.md). Não representa cobrança processada, integração à main ou publicação.

- Revisão da PR #36: acrescentada regressão PostgreSQL determinística para proposta individual que vence antes do INSERT do lote; HTTP 409, rollback integral do lote e originais preservados. Autorização de integração e acionamento automático de publicação reconciliados, sem alteração da aplicação ou migration. [Revisão](docs/evidencias/revisao-pr36-2026-10-05.md).

- Continuidade cloud: G1.2 cria propostas de horário para ocorrências futuras de uma série com escolha explícita por linha, prévia sem escrita, confirmação atômica e aceite individual. Cancelamentos individuais passam a incluir leituras e invalidação de propostas em transação serializável, corrigindo disputa reproduzida em PostgreSQL.
- G2.1 persiste pares de clientes com contatos coincidentes no mesmo contexto; titular/gestor pode confirmar pessoas diferentes, conservando clientes, associações e histórico. Inclui lista paginada/histórico, guarda empresarial e recuperação de decisão incerta. Unificação/backfill seguem abertos.
- Exportação pessoal de formato 2 acrescenta revisões próprias com referências validadas. Migration aditiva G2 aplicada somente em bancos sintéticos; restauração exercita pendência/decisão. [Contratos e evidências da rodada](docs/evidencias/entrega-retomada-cloud-2026-10-02.md).
- QA de G1/G2 reutiliza sessão criada pela API em memória por ator/contexto, com login em HTTP isolado e sem afrouxar o limite de autenticação ou usar retries. Suíte completa: 26 aprovados e quatro Demo Windows ignorados; duas simuladas e uma híbrida legadas distinguidas das 23 jornadas principais com API/PostgreSQL.
- Recomendações de hospedagem e IA preparadas; fontes oficiais atuais consultadas após bloqueio inicial, com preços/limites/recuperação e compatibilidade PostgreSQL registrados; sem contratação, modelo baixado ou publicação. [Decisões](docs/propostas/decisoes-hospedagem-ia-2026-10-02.md).

- Demonstração multicontexto Windows opt-in `-Demo`: Alfa/Beta com proprietários/papéis distintos e duas contas fictícias existentes, acordos aceitos/reservas compatíveis, aviso exclusivo na UI QA e IA explicitamente desligada. Guarda de sessão readonly com identidade/portas/container/hash; jornadas reais e reexecução segura, sem alteração da API/modelo/regra de produto. [Roteiro/evidências](docs/operacao/demo-multicontexto-local.md), [plano antes do código](docs/planejamento/plano-demo-multicontexto-local.md).

- Ensaio de backup/restauração estendido ao esquema v2 atual com 24 migrations/26 tabelas, cinco registros sintéticos relacionados e três exclusões contextuais, além de checksum inválido e proteção ausente. Corrigido transporte UTF-8 do teste no Windows; aplicação/modelo/migrations preservados. [Evidências e limites](docs/evidencias/ensaio-restauracao-v2-atual.md), [plano anterior ao código](docs/planejamento/plano-ensaio-restauracao-v2-atual.md).

- Validação real dos commits locais da manhã: 222 testes PostgreSQL, oito jornadas API/UI reais, backup/restauração e modelo EF sem drift aprovados após abertura manual do Docker. Resultados pendentes nas entradas históricas seguintes foram resolvidos localmente; CI remoto novo/integração/publicação permanecem abertos. [Retomada](docs/evidencias/validacao-retomada-docker-2026-10-01.md).

- Auditoria empresarial readonly na API/Empresas para o proprietário atual, com isolamento, histórico paginado, fuso/instante e autoria explícita; nenhuma migration ou permissão global nova. Implementada localmente e em validação: oito cenários Chromium novos aprovados, 15 PostgreSQL e duas jornadas reais escritos/pendentes por Docker. [Entrega](docs/evidencias/entrega-auditoria-empresa.md), [plano prévio](docs/contratos/auditoria/plano-v1-auditoria-empresa-2026-10-01.md), [revisão](docs/evidencias/revisao-rodada-noturna-2026-10-01.md).

- Revisão da madrugada: corrigido manifesto QA no CI e IA explicitamente desligada no bootstrap Python; Node, Chromium simulado e avaliador sintético incluídos nas verificações. Prévia M4.1 passa a validar profissional do contexto sem excluir vínculos encerrados. Quatro testes PostgreSQL novos pendentes por Docker; correções somente locais, CI remoto anterior falho. [QA](docs/qualidade/qa-ui-windows.md), [M4.1](docs/evidencias/entrega-previa-fechamento-data.md).

- Prévia readonly de fechamento de uma data empresarial, exclusiva do dono: snapshots de todos os Agendado da data, séries/já iniciado e propostas entrando/saindo, fuso/instante e referências validadas em snapshot. Sem escrita/schema ou fechamento efetivo. 17 novos casos PostgreSQL, seis cenários UI simulados e duas jornadas UI/API reais; M4.2-4 planejados. [Entrega](docs/evidencias/entrega-previa-fechamento-data.md), [plano antes do código](docs/contratos/agenda/plano-m4-fechamento-data-2026-10-01.md).

- Cancelamento de “este e os próximos” em séries particulares/empresariais: prévia, permissões por ocorrência e confirmação atômica contra mudanças concorrentes, preservando histórico e reutilizando propostas/fila/cota. 13 novos casos PostgreSQL, cinco cenários UI simulados e duas jornadas UI/API reais; sem schema ou publicação. Edição futura em lote segue pendente. [Entrega](docs/evidencias/entrega-cancelamento-series.md).

- Exportação pessoal básica gratuita em JSON na Minha conta: perfil, preferências, clientes, serviços, atendimentos e propostas particulares de todo o histórico, com snapshot coerente, revalidação de credencial, limites sem truncamento e ausência de segredos/empresas. Verificada com HTTP/PostgreSQL e navegador real em desktop/celular; sem migration ou publicação. [Contrato](docs/contratos/privacidade/sdd-v2-exportacao-pessoal.md), [entrega](docs/evidencias/entrega-exportacao-pessoal.md).
- QA Windows com runtimes existentes, PostgreSQL descartável e processos em loopback; bootstrap/parada verificados. Corrigidos binding de arrays, resolução duplicada do Docker e perda de variáveis por `UseNewEnvironment`; nenhuma ACL alterada. [Procedimento](docs/qualidade/qa-ui-windows.md).

- Rodada local de 01/10: aviso não bloqueante de clientes com e-mail/celular coincidente entre cadastros visíveis do contexto; preserva formulário e payload existentes. Pendências persistentes e unificação continuam futuras. [Entrega](docs/evidencias/entrega-alerta-duplicidades-visiveis.md).
- Primeira fase da nova IA local: API/UI da própria agenda e lacunas particulares, transporte Ollama somente em loopback, fatos mínimos, saída fundamentada e revalidação de credencial/snapshot. Desabilitada por padrão; modelo real e utilidade ainda não avaliados, sem publicação. [Contrato e limites](docs/evidencias/entrega-assistente-agenda-local.md).
- Plano completo do roadmap, rastreabilidade acadêmica e roteiro de demonstração preparados sem reduzir o escopo aprovado. [Fechamento](docs/evidencias/fechamento-rodada-noturna-2026-10-01.md).

- Saída do vínculo integrada em `fc7eb0b` em 30/09/2026 pela [PR #33](https://github.com/emmanuelulb/app-agendamentos/pull/33): profissional solicita data, proprietário aprova/recusa; data aprovada bloqueia novas reservas. Decisão confirmada no ADR-47: conclusão automática na data aprovada ou depois, somente após resolução explícita de todos os atendimentos afetados. Atendimento `Agendado` nessa data ou depois permanece pendente mesmo com horário passado; proposta pendente não resolve, e transferência aceita para destino compatível resolve. Worker filtra pedidos elegíveis sem pendências antes do limite de 100, evitando que pedidos bloqueados impeçam os seguintes. Sem aprovação automática após sete dias de silêncio; histórico e atuação particular preservados. Publicação pendente, não executada e fora desta rodada. [Evidências locais](docs/evidencias/revisao-saida-vinculo.md).
- Alteração dos horários do acordo integrada em `c4f7328`: proprietário propõe nova escala semanal completa; profissional compara e aceita, com versão anterior efetiva até lá. Reservas futuras incompatíveis aparecem como pendências e bloqueiam o aceite sem movimentação automática. Condições financeiras ficam para pacote próprio. **Ainda não publicado** por pausa de deploys do Railway; a versão anterior foi restaurada sem migrar produção. [Checkpoint](docs/operacao/publicacao-acordo-horarios-pendente.md).
- Transferência empresarial publicada para teste interno em `7fad2e3`: proposta pode reservar outro profissional/espaço da mesma empresa; cliente vê origem/destino e aceita pelo link. O atendimento preserva ID, preço/duração e origem histórica. Trocar profissional requer catálogo centralizado e `AgendaGerir`; mudança de espaço com o mesmo profissional respeita seu acordo. [Entrega e limites](docs/evidencias/entrega-transferencia-atendimento.md).
- Correções da revisão #18: verificação de backup compatível com a versão do esquema; ensaio cria a pasta do relatório no primeiro uso; reversão de `RetireLegacyPrototype` bloqueada explicitamente antes de DDL. Regressões em PostgreSQL verificam cópias v1/coexistência/v2, rejeição de proteção ausente e esquema intacto após tentativa de reversão.

- Corte estrutural autorizado da v1: a agenda contextual passa a ser a única agenda de negócio; controladores, telas, serviços, modelos e testes do protótipo são retirados. Migration nova elimina cinco tabelas fictícias e os campos globais de papel/prestador, preservando Identity, sessões, auditoria e dados v2.
- Contas deixam de exigir papel global ou cadastro `Prestador`. O mesmo usuário acessa a atuação particular e recebe funções de empresa por vínculo. O assistente antigo e seus indicadores saem do produto; a nova IA v2 aguarda definição.
- QA local passa a criar atendimentos particulares e empresariais em banco descartável; verificação de backup passa a conferir as constraints v2. A publicação exige ensaio e janela de manutenção, com migration manual após parar a instância antiga.
- A agenda contextual preserva a data escolhida pela pessoa quando a configuração de fuso termina de carregar depois da interação.

## Proposta de horário publicada para teste interno — 29/09/2026

- Código `07e4298`: alternativa reservada temporariamente, aceite/recusa pelo link do cliente, revogação/expiração, aviso na caixa local e proteção de corridas com reservas comuns. O original fica confirmado até o aceite. **Mudança de contrato:** `PUT .../reagendar` responde 409 sem escrita; usar proposta e aceite. As demais mudanças do pacote permanecem pendentes. [Entrega](docs/evidencias/entrega-propostas-atendimento.md).

## Comunicação local publicada para teste interno — 29/09/2026

- Código `bb28b1f`: reserva e série enfileiram confirmação e lembretes; remarcação/cancelamento invalidam mensagens futuras. Processador durável captura na caixa local com tentativas limitadas; tela protegida lista pendências e permite reenvio/correção auditados. Nenhum e-mail é enviado ao cliente. Migration aditiva 18→19, sem `Down` destrutivo. [Entrega](docs/evidencias/entrega-comunicacao-local.md).
- Roadmap v2 passou a definir critérios e evidências para marcar cada pacote como implementado, integrado e publicado/verificado.

## Cadastro por convite publicado para teste interno — 28/09/2026

- Proprietário pode gerar link manual para pessoa sem conta, que revê o acordo antes de definir senha e aceita o vínculo após entrar. Link vinculado ao convite não redefine conta existente; reemissão revalida períodos e invalida o anterior. Migration aditiva com `Down` bloqueado. A data escolhida resiste ao carregamento tardio do fuso, e logout intencional não perde a confirmação diante de 401 tardio. [Entrega](docs/evidencias/entrega-cadastro-pelo-convite.md).

## Gestão empresarial publicada para teste interno — 28/09/2026

- O proprietário propõe períodos para atuar como profissional e precisa aceitá-los. Espaços podem ser renomeados e ativados/desativados com proteção de reservas e acordos. A interface expõe catálogo e política da agenda conforme permissão. Sem migração de banco. [Entrega e validação](docs/evidencias/entrega-gestao-empresarial.md).

## Piloto interno publicado — 28/09/2026

- Piloto 5aefd41 integrado e publicado na API/interface; jornada em empresa QA, auditoria, capacidade e backup verificados. Vault Obsidian versionado acompanha estados e decisões por recorte.

## Publicação interna — 28/09/2026

- Base v2 5614a97 publicada na Vercel/Railway; v1 retirada, dados compartilhados preservados, backups e monitor verificados. Detalhes em docs/entrega-v2-interna.md.

## Revisões anteriores preservadas no histórico

- Revisão Astra: cancelamento pelo cliente e registro de resultado não sobrescrevem uma remarcação concorrente. Remarcar invalida o link anterior; é necessário gerar outro. A migration de concorrência acrescenta somente metadados do EF, sem alterar tabelas.
- Convite empresarial com período nulo recebe 400, em vez de erro interno.
- Menu lateral permite rolagem em notebooks com pouca altura, mantendo a navegação e o botão Sair acessíveis.
- Mudanças empresariais de permissão e catálogo respondem 409 `CONCORRENCIA_REPETIR` quando o PostgreSQL detecta deadlock, sem escrita parcial.
- As classes de integração com PostgreSQL são executadas uma por vez para reduzir timeouts na criação simultânea de containers; as requisições concorrentes dentro de cada teste continuam simultâneas.
- Teste da corrida de agendamento legado inclui respostas HTTP e diagnóstico seguro quando o par de requisições falha, para investigar uma intermitência observada no CI local.
- Criação e aceite de convites empresariais respondem 409 `CONCORRENCIA_REPETIR` para deadlocks do PostgreSQL, preservando o convite e os períodos sem gravação parcial.
- Testes das corridas de espaços e agendamentos particulares incluem tipo do erro e SQLSTATE na falha, sem expor a mensagem bruta da exceção.
- Falhas internas da API registram tipo da exceção e SQLSTATE do PostgreSQL, quando disponível, sem registrar a mensagem da exceção ou dados pessoais; o cliente continua recebendo erro genérico.
- Criação de espaço empresarial responde 409 `CONCORRENCIA_REPETIR` quando o PostgreSQL detecta deadlock no commit, sem gravar o espaço; antes essa falha podia chegar como erro interno.
- Revogação de `ClientesGerir` também passa a impedir novos cadastros pelo atendente; proprietário e profissional mantêm o fluxo autorizado de criação.
- Agendas particular e empresarial v2 passam a responder conflito 409 quando o PostgreSQL detecta deadlock na escrita, coerente com a resposta de falha de serialização.
- Correção na revisão de integração: o proprietário consegue revogar e restaurar as funções padrão de cada atendente; a lista de vínculos mostra as funções efetivas. `EspacosGerir` passa a autorizar a criação de espaços. Migração aditiva preserva as concessões existentes.
- Profissional vinculado passa a consultar clientes dos próprios atendimentos empresariais mesmo quando o cadastro foi criado pelo dono ou atendente, sem abrir o restante da lista da empresa.
- Integração da aplicação funcional e das regras de negócio v2 na `main` (PRs #1 e #2), preservando as verificações do MVP.
- Início da fundação v2 em branch: plano técnico, PRD v2, ADR-22, modelos aditivos de empresa/espaço/vínculo/permissão, API e página de configuração de empresas e espaços, com testes. Esta entrada descreve trabalho em revisão, não uma publicação.
- Primeiro recorte 1B em branch empilhada: clientes v2 com proprietário pessoal ou empresarial explícito, API autorizada por contexto, tela de escolha de atuação e migração aditiva sem atribuir dados antigos por suposição. A agenda v2 ainda não está pronta.
- Segundo recorte 1B em branch empilhada: catálogo de serviços particular e empresarial isolado do MVP, modos centralizado ou por profissional, permissão delegável de gestão e tela de consulta/cadastro/edição. Nenhuma reserva v2 foi ativada.
- Recortes seguintes em revisão: agenda particular contextual com cota gratuita e proteção de conflitos; convites de empresa com períodos semanais aceitos; API inicial de agenda empresarial restrita ao acordo, com visibilidade por permissão e exceção explícita para cliente simultâneo. Ainda sem migração da aplicação publicada.
- Calendário v2 de leitura em branch empilhada: visão pessoal agregada com períodos contratados e visão empresarial de atendimentos conforme a função de cada usuário. A nova navegação não exige a agenda legada para abrir as páginas v2.
- Operação particular inicial em branch empilhada: formulário de marcação com catálogo do próprio contexto e registro confirmado de conclusão ou falta no calendário. Comunicação ao cliente e operação empresarial continuam pendentes.
- Consulta de opções para a futura marcação empresarial: profissionais e espaços aparecem apenas nos períodos aceitos do vínculo atual e dentro das permissões da pessoa que consulta. A confirmação ainda revalida a disponibilidade no servidor.
- Formulário empresarial no Calendário v2: escolha cliente, serviço, profissional, espaço e hora dentro do acordo; confirmação explícita para exceção de cliente simultâneo quando a empresa permitir, com recarga da agenda após a criação. A função de gerenciar agenda passa a permitir ler serviços dos colegas sem permitir editá-los.
- Registro de conclusão ou falta para atendimentos empresariais no calendário, inclusive na visão unificada do profissional, com ações exibidas conforme permissão por atendimento. Pagamento segue independente.
- Criação de série particular em revisão: frequências com prévia de todas as datas, ajuste de ocorrências, validação de conflito/cota e gravação integral ou nenhuma, identificada por série. Comunicação automática segue pendente.
- Criação de série empresarial em revisão: cada data é conferida contra acordo, profissional, espaço e cliente; a exceção de cliente simultâneo exige confirmação individual. A série inteira é revalidada e gravada em conjunto. Comunicação automática e edição da sequência seguem pendentes.
- Primeiro recorte de comunicação em revisão: link individual protegido para consulta e cancelamento pelo cliente sem conta, mensagem opcional e registro do cancelamento na agenda. Compartilhamento pelo WhatsApp é manual; e-mails e avisos automáticos continuam pendentes.

## Entregas anteriores

- MVP de sete fases com API .NET, PostgreSQL, interface React/Vite, CI e publicação, registrado em [entrega final](docs/historico/v1/entrega-final.md).
- Evolução E1–E5 de contas/sessões, agenda e assistência local, registrada em [entrega da evolução](docs/historico/v1/entrega-evolucao.md). Os limites de validação humana permanecem descritos ali.

Não há versão semântica nem data de release formal definida para essas entregas; os registros acima seguem os commits e relatórios existentes.

## Em revisão — auditoria profissional temporal — 07/10/2026

Consulta readonly parcial de convites/acordo atual e criação de atendimentos com associação original imutável; paginação e UI com cobertura explícita, sem reabrir acesso após saída. PR #51, sem publicação/schema novo. [Contrato](docs/contratos/auditoria/contrato-auditoria-profissional-2026-10-07.md).
