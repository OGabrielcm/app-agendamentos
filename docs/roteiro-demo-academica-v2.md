# Roteiro de demonstração acadêmica - app-agendamentos v2

**Massa multicontexto e roteiro curto executáveis:** [Demo local Alfa/Beta](demo-multicontexto-local.md), plano `565ed84`, duas contas fictícias/papéis distintos, guardas de ambiente/reexecução e aviso UI de teste/IA desligada. Quatro jornadas reais finais e segunda sessão1/1 aprovados. Prepara D01/D02/D07/D14 conforme funções presentes, sem declarar ensaio integral ou IA real.

Demonstração adicional local M4.1: dono entra em Empresas, escolhe data e consulta impacto; mostra snapshots/séries, já iniciado, propostas dos atendimentos e propostas entrando de outro dia, fuso/instante e vazio. Confirmar que os originais permanecem na data atual e que não existe ação de confirmar fechamento nesta fatia. Duas jornadas novas API/PostgreSQL reais desktop/celular aprovadas; [contrato/evidências](entrega-previa-fechamento-data.md), [consolidado](relatorio-consolidado-rodada-noturna-2026-10-01.md). Não demonstrar fechamento persistente ou inferência real como entregues.


Ensaio adicional executado: [G1.1](entrega-cancelamento-series.md), duas jornadas UI/API/PostgreSQL reais desktop/celular. Criar três datas, abrir a segunda, conferir duas futuras e confirmar; mostrar por API que a primeira segue agendada. Voltar sem escrita/409 exigindo prévia comprovados por UI simulada e backend PostgreSQL. Duas outras jornadas reais repetem duplicidade/agendamento com IA desligada/exportação. Não comprova roteiro inteiro ou inferência real/AV2.


Estado em 01/10/2026: fechamento local verificado no [relatório da rodada](fechamento-rodada-noturna-2026-10-01.md), e roteiro de ensaio com dados sintéticos, **não executado integralmente por este autor e sem aceite AV2**. Referências: [matriz RF/RNF/F01-F18](matriz-entrega-academica-v2.md), [plano completo](plano-rodada-noturna-2026-10-01.md), [roadmap](roadmap-execucao-v2.md), [PRD](../PRD-v2.md), [regras](regras-negocio-v2.md), [arquitetura](../ARCHITECTURE.md) e [ADRs](../ADR.md).

O guia foi fornecido e lido pelo coordenador, que confirmou **solução funcional com escopo prometido e integração interdisciplinar, IA real integrada, documentação/evidências organizadas e demonstração/defesa**. Contexto: ADS/Tópicos Integradores, Joseph Donald, AV2, guia de 11 páginas e até três integrantes. Este autor não fez leitura direta do original; usa os critérios confirmados, sem tratar sua disponibilidade como bloqueio de implementar. Prazo exato, pesos e timing não foram informados. Deploy público não é exigido: este roteiro usa ambiente local isolado.

## 1. Versão escolhida e o que pode ser afirmado

O coordenador informou baseline `main 78891ef` com Release zero warnings, 11 unitários/150 integrações. A árvore local fechou com **Release zero warnings/erros, format verify exit0, 30 unitários completos (19 novos), 161 integrações completas (11 novas), drift e publish local `work/qa/publish-noturno` aprovados**, integrações em 1m46. Frontend: **8 unitários, build/format e 8 jornadas Chromium mockadas (4 IA + 4 duplicidades)**, um worker, zero retries, 19,1s. Avaliador Node: sintaxe e 3 testes aprovados, incluindo 8 casos HTTP mockados/sanitização. Correção `sid` comprovada para revogação/expiração de cookie/bearer e JWT sem `sid` expirado; duas revisões aprovadas. Registrar versão/diff e artefato de cada prova: mocks e publish local não comprovam inferência real, publicação ou aceite AV2.

| Parte | Estado que deve ser dito na demonstração |
| --- | --- |
| Agenda v2, piloto/gestão, convites, comunicação local, propostas/transferência | Publicação anterior registrada nos relatórios; executar neste ensaio com massa local e declarar o ambiente de cada prova. Não alegar inspeção atual da produção. |
| Escala/saída | Integradas e testadas nas fontes, não publicadas; mostrar localmente apenas após preparar ambiente/gates. Saída segue ADR-47, sem novo clique depois da data e zero pendências. |
| Aviso de duplicidade | Parcial local, somente alerta: 8 testes puros/build/format e 4 jornadas Chromium mockadas aprovados sem retry, segundo coordenador. Não implementa pendência persistente/unificação; mocks não comprovam integração real ou publicação. |
| Nova IA local | Código/API verificados localmente, correção `sid` comprovada e gates de fechamento aprovados; 4 jornadas IA Chromium mockadas. Inferência real não executada e fase empresarial aberta; não confundir UI mockada com chamada ao modelo real. |
| Financeiro/planos completos, privacidade/propriedade, ausência/fechamento, próximos da série | Promessas mantidas no roadmap, com gaps explicitados na matriz. Não simular telas/lançamentos inexistentes como entregas. |

SDK portátil `10.0.400`/Node `22.23.3` e engine Docker acessível com escalonamento foram confirmados pelo coordenador. O modelo da colaboração `gpt-6.1-sol/high` aceito no lançamento não é o modelo IA do aplicativo. Não confundir geração destes documentos com inferência do produto.

## 2. Preparação do ensaio

Preparar a massa no QA descartável por procedimento existente e operador autorizado, sem usar contas ou dados reais e sem mudanças de permissões de produção. Nesta rodada, push/PR/merge/deploy, migrações de produção, custos, novas credenciais/alterações de permissões e mensagens externas permanecem fora da autorização. Leitura/exposição de segredos é proibida; helper Git existente está autorizado para autenticação no repositório do projeto, sem inspecionar seus segredos. Nenhuma senha, token, link privado ou dump deve entrar em slides, capturas ou repositório.

| Massa sintética | Uso |
| --- | --- |
| Pessoa A, proprietária/profissional; pessoa B, profissional; pessoa C, atendente | Testar uma identidade com atuações, vínculos e funções distintas. Estas são personas de teste, não nomes/divisão da equipe acadêmica. |
| Empresa QA Alfa e QA Beta; dois espaços distintos na Alfa | Isolamento, horário paralelo e limites. Piloto deve ser previamente preparado no QA por operador autorizado; rascunho não opera e piloto não significa assinatura paga. |
| Cliente QA Particular e cliente QA Alfa; serviço particular/centralizado | Comparar contextos, snapshot e reserva. Contatos fictícios que não chegam a pessoas reais; envio só na caixa local. |
| Acordo vigente e convite pendente da Alfa | Diferenciar reserva provisória de espaço de bloqueio particular após aceite; intervalos sem conflitos pré-existentes. |
| Reserva futura singular, série curta e reserva sintética passada | Criação/proposta/cancelamento; série/prévia; resultado manual sem manipular data no banco real. Data passada deve ser fixture de QA existente/preparada, não escrita improvisada na produção. |
| Candidato de duplicidade visível/inativo e contexto sem candidato | Aviso parcial; comparar e-mail/trim e celular exato, sem inferir identidade ou cruzar contextos. |

Preparar data futura relativa ao relógio/fuso da aplicação, sem fixar uma data que expire antes da apresentação. Verificar períodos contratados e reservas temporárias antes de escolher horário particular; não confundir `HORARIO_CONTRATADO` esperado com defeito do teste. Usar sessões/perfis de navegador separados por identidade e janela anônima para link sintético do cliente.

Antes de iniciar: conferir versão/estado, iniciar QA conforme scripts atuais, confirmar saúde do banco/API/UI, verificar que o ambiente não aponta para produção, abrir evidências sanitizadas e testar o roteiro escolhido. [Verificação](../padroes/verificacao.md), [scripts QA](../scripts/start-ui-qa.py) e [workflow](../.github/workflows/ci.yml) orientam comandos; não executar avaliador/comandos históricos da IA v1.

## 3. Sequência prática D00-D14

Executar apenas itens cujo gate estiver pronto. Ao interromper um item, registrar esperado, observado, erro sanitizado e pendência; não trocar resultado real por um mock sem anunciar a mudança de ambiente. A seleção para caber no tempo não remove as demais promessas da matriz.

| ID | Ação prática | O que observar e registrar | Requisitos/fontes |
| --- | --- | --- | --- |
| D00 - contexto e versão | Explicar o problema de uma pessoa com particular e empresas; mostrar commit/diff e arquitetura React/API/PostgreSQL do ambiente local. | Público, identidade/contexto, hipótese de valor, versão/ambiente e limites. Não inventar métricas de receita/conversão. | PRD/regras; RNF05/06; disciplinas propostas na matriz. |
| D01 - sessão/contexto | Entrar com pessoa A, recarregar, abrir particular e empresa Alfa; com pessoa B, comparar recursos que ela pode consultar; sair e confirmar necessidade de login. | Mesma identidade em contextos, sessão conservada sem renovação infinita, dados não misturados. Mostrar ausência de acesso por conta diferente através do teste negativo/QA. | RF07/09/17; F01-F04/F10-F12/F15; [sessões](contas-e-sessoes.md). |
| D02 - cadastros/snapshots | Em Atuações, criar cliente/serviço particulares; repetir na Alfa com cadastro distinto. Alterar catálogo permitido após reserva preparada e comparar snapshot. | Nome/e-mail/celular obrigatórios, contexto explícito, serviço/duração/preço próprios; reserva antiga conserva condições. | RF02/03/08/11/12; [clientes](sdd-v2-clientes-contextuais.md)/[serviços](sdd-v2-servicos-contextuais.md). |
| D03 - empresa/vínculo/espaço | Mostrar rascunho sem operação; no QA com piloto preparado, pessoa A propõe/aceita atuação própria; pessoa B revisa/aceita convite ou define senha em identidade QA pendente e aceita separadamente. | Dono também atende com acordo explícito; cadeira continua uma por turnos; nenhuma senha de conta existente redefinida pelo convite; dados empresariais isolados. | RF01/14; F03/F05/F06; [gestão](entrega-gestao-empresarial.md)/[cadastro](entrega-cadastro-pelo-convite.md). |
| D04 - reserva e calendário | Criar reserva particular fora do acordo empresarial; criar empresarial dentro do período aceito e espaço escolhido. Conferir calendário e filtros. | Fim/preço, dono/contexto, profissional/espaço, persistência; horário fora do acordo é recusado pelo servidor. Opção exibida não garante vaga. | RF04/07/08; RNF03/09; [agenda](sdd-v2-agenda-empresa.md). |
| D05 - conflito real | Tentar sobreposição da mesma pessoa/espaço; mostrar teste de duas requisições concorrentes e TRX da baseline. | Nenhuma dupla reserva incompatível; erro legível. Paralelo somente em pessoas/espaços distintos. Se exceção de cliente estiver habilitada no QA, mostrar confirmação explícita sem flexibilizar profissional/espaço. | RF05; RNF01/04/07/08; [ContextBookingTests](../backend/Agendamentos.IntegrationTests/ContextBookingTests.cs). |
| D06 - série e resultado | Criar série curta pela prévia; ajustar/remover ocorrência conflitante com escolha explícita; na fixture passada marcar conclusão/falta e na futura mostrar negativa. | Frequências/quantidade/término e cota; gravação integral; passagem do horário não conclui automaticamente. “Este e próximos” não está entregue como pacote. | RF13; regras §8; [série](sdd-v2-recorrencia-particular.md). |
| D07 - cliente/proposta | Gerar link sintético; equipe propõe alternativa/transferência na mesma empresa com catálogo compatível. Comparar antes/depois no link, recusar e depois aceitar em casos separados; cancelar a ocorrência aberta. | Original válido até aceite, ID/preço/duração preservados, destino revalidado, link antigo invalidado e cancelamento libera horário. Não exibir segredo do link em evidência pública. | RF06; RNF03; [proposta](entrega-propostas-atendimento.md)/[transferência](entrega-transferencia-atendimento.md). |
| D08 - permissões/contas/auditoria | Usar personas QA com funções previamente preparadas; mostrar negativa de acesso a outro contexto e teste de concessão/revogação/último gestor. Se autorizado no QA, exercer a mudança e comparar antes/depois. | Servidor consulta função atual, não apenas visibilidade do botão; `CanManageUsers` separado do dono empresarial; histórico auditado sem dados sensíveis. Não realizar mudanças reais nesta rodada. | RF10/16/17; F07-F16; [fundação](../backend/Agendamentos.IntegrationTests/CompanyFoundationTests.cs)/[contas](../backend/Agendamentos.IntegrationTests/AccountManagementTests.cs). |
| D09 - escala local | No recorte integrado local, propor nova escala removendo período de uma reserva futura; mostrar impacto, resolver reserva com decisão explícita e aceitar com pessoa B. | Acordo antigo vale até resolução/aceite; nenhum atendimento confirmado desaparece. Não apresentar escala como publicada. | RF12; RNF10; [SDD da escala](sdd-v2-alteracao-acordo-horarios.md). |
| D10 - saída local | Pessoa B solicita saída; dono aprova data; mostrar bloqueio de novas reservas a partir dela e impacto das existentes. Exibir casos de worker/data/pendências em teste controlado. | Sem resposta por sete dias não encerra; `Agendado` passado continua pendente; proposta pendente não resolve. Worker conclui na data ou depois somente com zero pendências explicitamente resolvidas, sem novo clique. | RF01/11/13; ADR-47; [SDD](sdd-v2-saida-vinculo.md)/[revisão](revisao-saida-vinculo.md). |
| D11 - duplicidade parcial | Após gate frontend, digitar contato igual ao cliente visível; observar aviso, usar “Revisar os clientes neste contexto”, alterar contato e comparar sem candidato. | E-mail ignora caixa/espaços externos; celular apenas trim/comparação exata; inativos considerados, foco/anúncio a validar. Novo cadastro permanece possível; não há prova sobre cadastros ocultos. | RF03; §6.1; [entrega parcial](entrega-alerta-duplicidades-visiveis.md). |
| D12 - IA local | Usar o ramo de execução descrito na seção 4; somente após implementação/testes e serviço real disponíveis, consultar resumo e lacunas da própria agenda com janela/duração explícitas. | Chamada real, fatos autorizados, resposta grounded e nenhuma escrita; erro recuperável quando desligada. Hoje inferência real permanece pendente. | RF15 com sucessor; [novo SDD](sdd-v2-assistente-agenda-local.md). |
| D13 - comunicação e gaps | Criar/cancelar reserva QA, abrir Comunicação e observar confirmação/aviso capturados; apresentar matriz dos pacotes ainda não entregues. | Captura local não é e-mail enviado; WhatsApp manual não comprova leitura/aceite. Financeiro, cobrança, retenção, propriedade, ausência/fechamento e próximos da série continuam explícitos. | [comunicação](entrega-comunicacao-local.md), regras §§9-14; gaps na matriz. |
| D14 - engenharia/defesa | Abrir arquitetura/ADRs, exemplos de código/teste, TRXs e comparações de schema sintético. Relacionar a decisão técnica ao requisito e sua limitação. | Transação/GiST/autorização, migração/backup/retorno, desempenho medido ou pendente, contribuição real de cada integrante e assistência de IA. | RNF01-RNF10; F17/F18; [backup test](../scripts/tests/test_backup_restore.py), [SchemaTests](../backend/Agendamentos.IntegrationTests/SchemaTests.cs). |

Para D13, confirmar lembretes 24h/1h somente quando futuros; não esperar horas durante a defesa: mostrar teste de relógio controlado/evidência e o fluxo local disponível. Para D09/D10, usar fixtures/testes para passagem de data, sem falsificar relógio de produção. TRX mostra execução de testes, não prova uso em aparelho físico.

## 4. Gate e limites da IA real

O [contrato atual em worktree](sdd-v2-assistente-agenda-local.md) restringe a primeira fase à própria agenda: resumo ou lacunas particulares, até sete dias, janela diária/duração explícitas, fuso da aplicação e dados mínimos. Não aceita seleção empresarial ou texto livre nesta fase. A aplicação calcula fatos e blocos; o modelo organiza referências opacas em JSON, com frases compostas a partir dos fatos verificados. Essa verbalização controlada é o escopo desta primeira fase, não uma conversa aberta nem criação automática de atendimento.

| Condição na hora do ensaio | Ramo de execução e declaração honesta |
| --- | --- |
| Código novo ainda não passou testes/build/UI | Mostrar contrato e lacuna. Não chamar a baseline de validação do novo assistente. |
| Serviço local/modelo ausente | Demonstrar indisponibilidade recuperável somente quando o código tiver sido validado. Declarar “inferência real não comprovada”; seguir agenda manual. Não exibir saída pré-gravada como inferência ao vivo. |
| API/modelo real prontos e avaliados | Registrar runtime/modelo/versão, adaptador, dataset sintético, comando e duração; executar resumo/lacunas via o mesmo caminho da aplicação. |
| Interface testada com respostas simuladas | Identificar como teste de UI/contrato; não comprova inferência real, autorização de banco ou integração PostgreSQL. |

Na avaliação real: comparar o resultado com calendário/cálculo determinístico; incluir vazio, agenda ocupada, blocos contratuais, propostas reservadas, mudanças durante inferência, erro do modelo e tentativas de acesso fora da própria identidade. Provar contagens/estados antes/depois sem escrita. Revalidar fatos/permissões depois da inferência; consulta não mantém transação aberta durante HTTP. Não mostrar nomes/contatos/preços/links ao modelo nem registrá-los nos logs.

“Período livre” não garante cota, cliente, catálogo, espaço empresarial ou confirmação de reserva; criação existente revalida tudo. As fases empresarial, ausência/fechamento e avaliação de utilidade/latência permanecem com seus gates. Não reutilizar o resultado 19/20 do assistente histórico v1 para o novo produto. Meta de utilidade deve ser definida antes da avaliação, não depois de observar resultados.

## 5. Perguntas para a defesa

| Pergunta provável | Evidência e resposta que a equipe deve preparar |
| --- | --- |
| Por que uma conta serve a várias empresas sem misturar dados? | Identidade única, recursos com dono/contexto e vínculo/permissão consultados no servidor; caso negativo com ID conhecido. |
| Por que validar no backend e também no banco? | UI pode estar desatualizada; corrida real requer transação/revalidação e exclusões GiST. Mostrar um caso cujo conflito é recusado. |
| Por que o profissional pode escrever na v2 se RF10 diz leitura? | Requisito v1 é histórico; regras v2 autorizam próprios atendimentos e funções granulares. Mostrar fonte/ADR, sem apagar rastreabilidade. |
| Por que não recriar reserva ao reagendar? | ADR-43 mantém original/ID/histórico até aceite; proposta reserva destino e revalida. RF06 antigo tem sucessor explícito. |
| O que ocorre se a pessoa sair com reservas futuras? | Pedido precisa decisão; bloqueio de novas e resolução das existentes; ADR-47 define worker/data/zero pendências. Horário passado não basta. |
| Que parte usa IA e como sabemos que não inventou horário? | Modelo local real organiza referências; cálculo e autorização geram fatos; rejeição de saída inconsistente e revalidação. Hoje inferência real está pendente, se não houver evidência posterior. |
| Isso poderia ser feito sem IA? | Cálculo deve ser determinístico; avaliar se organização/explicação pelo modelo ajuda o usuário. Se utilidade não for demonstrada, registrar limitação sem atribuir vantagem por hipótese. |
| Foi enviado e-mail ou feita cobrança? | Caixa local apenas captura; piloto não simula assinatura. Nenhum envio/cobrança real comprovado nesta rodada. |
| O alerta unifica cadastros e identifica todas as duplicidades? | Não: compara só clientes visíveis, contato igual não prova identidade; pendências persistentes/unificação são gaps aprovados. |
| Como medir desempenho e recuperar uma migration? | Versão/massa/latência registradas, sem SLA inventado; backup restaurado/ensaio isolado. `Down` bloqueado não é procedimento de recuperação; sintético não é backup real. |
| O programa já está completo? | Mostrar matriz de estados e todos os gaps de financeiro/planos/privacidade/IA/manutenção; não marcar pronto enquanto DoD/aceite exigidos faltarem. |
| Qual é a contribuição interdisciplinar? | Associar requisitos a arquitetura, programação/web, banco, segurança, IA, medição e UX conforme o critério interdisciplinar confirmado; conceitos são propostas, sem inventar disciplinas exatas ou pesos. |

## 6. Participação da equipe e assistência de IA

Até três integrantes, conforme resumo recebido. Não atribuir nomes, percentuais ou módulos sem evidência. Preencher o registro a seguir com participantes reais e trabalho que cada pessoa consegue explicar; integrantes podem compartilhar um mesmo recorte.

| Campo de registro | Preencher com fato verificável |
| --- | --- |
| Integrante e recortes reais | Nome autorizado, requisito/decisão/arquivo/caso de teste em que contribuiu; não confundir persona QA com integrante. |
| Artefato e versão | Commit, documento, código, teste, caso de avaliação ou ensaio de apresentação correspondente. |
| Verificação/conhecimento | Comando que executou/revisão que fez e decisão que consegue defender; revisão humana somente quando ocorreu. |
| Uso de assistência | Qual proposta foi produzida por IA, como foi adaptada e qual evidência comprova validação; ausência de validação permanece registrada. |

Formulação factual para adaptar ao encerramento: “Usamos assistência de IA/Codex para planejar, redigir documentação e apoiar os recortes identificados. A matriz distingue propostas e código em andamento de funcionalidades testadas. As decisões de produto aprovadas e os resultados executados estão ligados às fontes; verificações humanas são registradas quando realizadas.” Não alegar autoria exclusivamente manual, revisão humana integral ou conhecimento compartilhado que não tenham ocorrido.

A IA que auxiliou a equipe a desenvolver/documentar o projeto e a IA local do produto têm propósitos e evidências diferentes. A primeira não prova que a segunda está instalada, funcionando ou útil. Cada integrante deve explicar a regra e sua verificação com entendimento próprio, incluindo falhas/limitações e motivos das decisões.

## 7. Evidência do ensaio e encerramento

Retomada de 01/10: a [jornada automatizada real](retomada-rodada-noturna-2026-10-01.md) passou em desktop/celular para duplicidade, reserva manual com IA desligada, preservação de snapshot e download pessoal. Para demonstrar privacidade, abrir Minha conta e explicar o escopo `personal-basic` antes do clique. O arquivo sintético deve conter o catálogo atualizado e o atendimento com preço/duração combinados. Essa prova não é ensaio humano integral, inferência real ou defesa concluída; manter D12 pendente até a chamada real avaliada.

Para cada Dxx executado: **data/fuso, versão/diff, ambiente, persona sintética, pré-condição, passos, resultado esperado, resultado observado, comando/teste/artefato sanitizado, responsável, limitação**. Abrir capturas para QA visual; captura mobile automatizada não equivale a aparelho físico. Não publicar credenciais/links de cliente nem usar resultados de outro commit como se fossem atuais.

Depois do ensaio, preencher resultados reais e corrigir defeitos sem relaxar testes. O coordenador atualiza `PROGRESS.md`, changelog, README e vault quando afetados; este roteiro não altera esses arquivos nem autoriza publicação. Os critérios do guia estão confirmados pelo coordenador e orientam implementação; conformidade/aceite acadêmico exige atendimento dos itens obrigatórios e avaliação humana. Não presumir aprovação AV2 pelo documento ou pelo total de testes.

## Evidência adicional local para D14

[Ensaio de restauração v2 atual](ensaio-restauracao-v2-atual.md), sobre plano `b45642b`: 24 migrations/26 tabelas/cinco registros sintéticos restaurados com inventário idêntico e três exclusões contextuais; checksum inválido/proteção ausente rejeitados. Usar o log sanitizado e o teste como evidência de engenharia/recuperação; não apresentar como backup real, inferência IA, publicação ou demo inteira concluída.
