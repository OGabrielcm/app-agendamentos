# Exportação pessoal gratuita: interface e verificação

Estado em 01/10/2026: backend/interface implementados e verificados localmente, incluindo download com API/PostgreSQL reais em desktop/celular. Sem integração ou publicação. Contrato normativo: [SDD de exportação pessoal](../contratos/privacidade/sdd-v2-exportacao-pessoal.md); [commits/gates da retomada](retomada-rodada-noturna-2026-10-01.md). O registro mockado abaixo preserva sua data e limitações.

## Fluxo na Minha conta

O cartão **Exportar dados pessoais** informa que o arquivo contém perfil, cadastros e agenda particular, inclui contatos dos clientes e deve ser guardado em segurança. Também informa o limite de escopo: dados da empresa e relatórios financeiros não estão incluídos. Nenhuma cobrança ou assinatura é exigida na interface.

O clique explícito em **Baixar meus dados pessoais** consulta `GET /api/v2/minha-conta/exportacao` por meio da instância autenticada de `Api` já usada pela página. O JSON recebido é serializado em um Blob `application/json` e baixado com o nome constante `dados-pessoais-agenda.json`. Nenhum nome, e-mail ou credencial é colocado no URL ou nome do arquivo. A interface preserva o documento completo recebido, incluindo o escopo `personal-basic`, versão 1, perfil, preferências e coleções; não usa listagens temporais da agenda para montar uma exportação parcial.

Durante a consulta, o botão de exportação fica desabilitado e um status anuncia a preparação do arquivo. O formulário de senha continua disponível. Falha da API apresenta `ErrorBox`, reabilita o botão e não cria Blob nem inicia download. Uma nova tentativa remove o erro anterior. Cliques repetidos durante a mesma consulta não criam requisições paralelas.

Uma requisição recebe `AbortSignal` e é abortada na desmontagem ou mudança da instância autenticada de `Api`. Antes de criar o Blob, o componente também verifica o sinal, a requisição atual e a identidade da `Api`. A instância é identificada pelo usuário na Minha conta; o aplicativo desmonta o espaço de trabalho ao encerrar ou trocar a sessão. Resposta antiga não inicia download para outra conta. O link temporário é removido e o URL de objeto é revogado em `finally` depois de iniciar o download.

## Evidências locais da interface

Runtime: Node **22.23.3** e Chromium do Playwright **1.63.0**, portáteis já disponíveis na rodada. Massa de teste exclusivamente sintética.

| Critério | Evidência |
| --- | --- |
| Ação explícita e exportação integral em desktop/celular | Dois testes em 1440px e 390px: nenhuma requisição antes do clique; download JSON com igualdade integral ao documento recebido, incluindo perfil com `emailConfirmed:false`, cliente/serviço inativos e atendimento histórico. |
| Nome fixo, tipo JSON, repetição e limpeza | Cada teste baixa duas vezes; arquivo com nome constante; Blob `application/json`; cada URL criado é revogado; botão retorna ao estado disponível. |
| Erro recuperável sem arquivo | Teste com 413, 409 e 500: zero downloads/Blobs durante as falhas, mensagem visível, senha disponível e nova tentativa bem-sucedida. |
| Descarte após logout e troca de conta | Requisição atrasada da conta A; logout e login da conta B; resposta anterior não cria Blob/download; nova requisição usa a credencial sintética B e baixa o perfil B. |
| Layout e escopo visíveis | Capturas `personal-export.png` em ambos os tamanhos, com animações finalizadas; conferência visual e ausência de rolagem horizontal. |

Comandos executados em `frontend/`:

- `npm run test:mock -- personal-data-export.spec.ts`: **4/4 aprovados**, um worker, zero retries, execução final em **10,6 segundos**.
- `npm run build`: TypeScript e Vite aprovados.
- `npm test`: os oito testes puros existentes aprovados.
- `npm run format:check`: aprovado com a configuração padrão, incluindo o arquivo da jornada real preparada.
- `git diff --check -- frontend/src/pages/MyAccountPage.tsx`: aprovado; o diff da página contém somente a importação e inclusão do componente.

A configuração mock existente usa loopback exclusivo, `envDir:false`, sessão/API sintéticas e nenhum proxy para a API real. Não foram consultados arquivos `.env`, sessões ou dados de pessoas reais. Capturas e JSONs baixados são evidências locais em `work/qa/customer-duplicates-mocked/`, diretório de saída da configuração existente.

Esses testes comprovam o comportamento do navegador com o contrato simulado. Isolamento, completude, limites, consistência de snapshot, revogação de credenciais e ausência de escrita no backend são verificados pelo recorte de API e seus testes PostgreSQL; não são conclusões derivadas dos mocks da interface.

## Jornada contra a API real de QA: executada

`frontend/e2e/continuity-real.spec.ts` define dois casos, desktop e celular, usando a configuração de E2E existente e nenhum `route.fulfill` ou interceptador. Exige `QA_ENV_FILE` explícito com `uiUrl`, `apiUrl`, `container`, `agendaAiEnabled:false` e `accounts.staff.email/password`. As duas URLs precisam ser loopback; o container precisa começar com `agendamentos-ui-qa-`. O manifesto contém apenas a conta sintética da instalação descartável. Credenciais são usadas em memória e nunca impressas pelo teste.

Cada caso faz login real, cria cliente e serviço particulares sintéticos por API, cadastra outro contato pela interface após o aviso de duplicidade, comprova resposta 503 do assistente desativado e cria um atendimento manual. A data é futura e um intervalo livre é obtido na agenda autorizada. Nomes e contatos usam identificadores únicos da execução. O download final verifica perfil ativo, versão/escopo e os IDs do cliente original, duplicado, serviço e atendimento criados. Capturas e arquivo baixado contêm somente massa sintética do QA.

A mesma jornada prepara a regressão **G3** do catálogo existente: depois da reserva, altera nome, preço e duração do serviço por `PUT /api/v2/particular/servicos/{id}`, acrescentando `active:false`, conforme [contrato de serviços](../contratos/agenda/sdd-v2-servicos-contextuais.md). A exportação precisa apresentar os valores atuais do serviço inativo e conservar os valores originais de nome/preço/duração no atendimento. Uma tentativa posterior de usar o serviço inativo deve receber 409 `CADASTRO_INATIVO`, conforme a validação existente. Este é um teste de preservação de catálogo/histórico, sem implementar financeiro.

Essa jornada passou na retomada: **2/2 cenários em 11,1 segundos**, um worker, zero retries, com Chromium e API/PostgreSQL reais, sem `route.fulfill`. Casos de 1440px e 390px verificaram cadastro duplicado explícito, reserva manual depois de 503 do assistente, serviço atualizado/inativo, snapshot original no atendimento e exportação pelo navegador. Sem rolagem horizontal. Manifesto e capturas sintéticas em `work/qa/recovery-real-final-20261001/`; resultado sanitizado em `work/evidence/recovery-real-results.json` e log em `work/evidence/recovery-real.log`. O QA foi encerrado preservando evidências. IA estava desativada; nenhuma chamada ao modelo real ocorreu.

Gates completos da retomada: 30 unitários/173 integrações PostgreSQL, 8 testes Node, 12 jornadas Chromium mockadas (20,0s), 3 testes do avaliador, build e formatters aprovados. A primeira rodada mockada encerrou lentamente por restrição de cleanup do sandbox; a passagem final com acesso aos próprios processos encerrou normalmente, sem retries. As 14 jornadas históricas não foram repetidas; não somá-las a esta prova.

## Arquivos e limites

- `frontend/src/components/PersonalDataExport.tsx`;
- `frontend/src/pages/MyAccountPage.tsx`;
- `frontend/e2e-mocked/personal-data-export.spec.ts`;
- `frontend/e2e/continuity-real.spec.ts`.

A interface não cria um importador/restaurador, relatórios financeiros ou exportação empresarial. A exportação pessoal V1 não conclui os demais direitos e recortes de privacidade. A documentação e o estado de integração/publicação da rodada serão reconciliados no fechamento conjunto.
