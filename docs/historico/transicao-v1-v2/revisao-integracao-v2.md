Fonte histórica: [a92f7ff / docs/revisao-integracao-v2.md](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/docs/revisao-integracao-v2.md). Texto/evidências pertencem ao contexto de origem; produto e procedimentos atuais estão no [índice](../../README.md). Os endereços locais foram reconciliados sem renovar o aceite da origem.

# Revisão de integração da v2 inicial — PR #17

**Registro histórico de 24/09/2026.** A PR #17 foi integrada à `main` no commit `016444f`. A decisão posterior de retirar o protótipo v1 e seus dados fictícios está no [blueprint do corte](blueprint-cutover-v2.md); os estados “aberta” e “pendente” abaixo descrevem o momento desta revisão, não a situação atual.

Revisão técnica executada em 24/09/2026 conforme `astra-review-prompt.md`. Base examinada: `main` em `1d93d4a`; ponta inicial da revisão: `4aea516`, na branch `feat/gabriel-v2-integracao-main`. As correções abaixo integram esta branch. A [PR #17](https://github.com/emmanuelulb/app-agendamentos/pull/17) permanece aberta até a decisão explícita de Gabriel. Esta revisão não publica a v2 nem autoriza migração na base real.

## Escopo e método

Examinados os controladores v2, autenticação e serviços de empresa/vínculo/permissão, convites, clientes, serviços, agendas, séries, calendário e links públicos; fluxos React de seleção de contexto, criação, confirmação, falha e navegação; métodos `Up` das migrations, configuração EF e testes correspondentes. A revisão contrapôs as regras aprovadas em `PRD-v2.md` e SDDs ao código e às evidências, sem presumir aprovação pelo CI anterior.

A revisão de segurança conferiu origem da identidade na sessão, filtro por pessoa/empresa/recurso, leitura das permissões atuais, acesso de profissionais a clientes/agenda, proteção dos links e ausência de credenciais no diff. Não foi um pentest nem prova de ausência universal de falhas.

## Achados confirmados e corrigidos nesta rodada

| Prioridade | Local principal | Gatilho e consequência antes da correção | Correção e prova |
| --- | --- | --- | --- |
| P1 | `Contexts/ContextBooking.cs:91`; `ContextBookingService.cs:272`; `CompanyBookingService.cs:340` | Cancelamento público lê o horário, a equipe remarca, cancelamento retoma e retorna 200, cancelando o novo horário com a validação antiga | Início/fim UTC participam da concorrência EF; alteração efetiva invalida o link anterior. Teste com interceptor pausa a escrita, remarca e verifica 409, novo horário ainda agendado e ausência de auditoria de cancelamento |
| P1 | `Contexts/ContextBooking.cs:91`; `ContextBookingService.cs:306` | Conclusão valida um atendimento iniciado, remarcação muda para o futuro e a conclusão antiga grava `Concluido` | Teste controlado falhou com 200 antes e passou com 409 depois; o futuro permanece agendado. A configuração é compartilhada pelas agendas particular e empresarial |
| P2 | `Companies/CompanyInvitationService.cs:47` | POST com `periods:[null]` causava 500 | Validar elemento nulo antes de acessar propriedades; regressão HTTP verifica 400 e nenhum convite persistido |
| P2 | `frontend/src/styles.css:412`, `.sidebar` | Em 1280×720, Sair ficava abaixo da janela; rolar a página não o alcançava porque o menu permanecia fixo | Rolagem vertical própria no desktop, layout móvel preservado. Teste falhou antes e passou duas vezes depois, incluindo navegação e logout |

As reproduções HTTP/PostgreSQL novas ficam em `ReschedulingConcurrencyTests`, `CompanyInvitationTests` e `CustomerBookingLinkTests`. O cenário UI06 em `frontend/e2e/workflows.spec.ts` protege o caso da janela baixa, reutilizando a sessão já aberta para o teste de acessibilidade. Nenhuma asserção existente foi removida ou afrouxada.

A correção da agenda invalida links somente quando o intervalo muda; reenviar o mesmo horário preserva o link. Depois de remarcar pela API, a equipe precisa emitir e compartilhar outro. O link cancelado continua consultável até o fim do atendimento, como antes. Ainda não existe remarcação pela interface da equipe; sua futura implementação precisa respeitar a comunicação ao cliente.

## Autorizações e invariantes verificadas

- Rotas privadas exigem autenticação e extraem o ator de `sub`; IDs recebidos no corpo não substituem essa identidade. Consultas particulares filtram o proprietário; operações empresariais verificam empresa, vínculo ativo, função e recurso.
- Concessões e revogações são lidas no banco. Correções anteriores desta PR permitem revogar funções padrão do atendente, aplicam `EspacosGerir` e impedem cadastro de cliente após revogação de `ClientesGerir`. A leitura geral de agenda não concede automaticamente gestão de atendimentos ou edição de serviços.
- Catálogos particular, empresarial e legado permanecem separados. O profissional lê clientes associados aos seus atendimentos e cadastros próprios ainda sem atendimento, sem abrir os demais clientes da empresa. O calendário pessoal filtra a identidade profissional.
- Criação e remarcação revalidam horários, cota, vínculo e conflitos no servidor. Séries são gravadas integralmente ou rejeitadas. Transações serializáveis e exclusões GiST continuam protegendo profissional/espaço e a regra de cliente simultâneo.
- Links usam segredo aleatório de 256 bits, somente hash armazenado, token no corpo da chamada e fragmento do navegador, resposta sem cache e limite por IP. Cancelamento exige confirmação visível; a API não atribui ao cliente uma conta inexistente na auditoria.
- A conta ligada a prestador legado permanece impedida de iniciar agenda particular ou contratar agenda empresarial v2 sem conciliação. Os registros existentes não recebem titular v2 presumido.

## Corridas históricas: resultado e risco residual

Há uma ocorrência registrada de 500 na disputa particular e uma de zero criações na disputa pelo quinto espaço. Os diagnósticos originais não capturaram os detalhes necessários para demonstrar a causa; o denominador de todas as execuções históricas não foi consolidado. A [repetição do CI do quinto espaço](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35957274252/attempts/2) passou. Não classificamos essas falhas como resolvidas por essa repetição.

Os TRX locais anteriores comprovam 40 repetições focadas de cada corrida sem falha. Nesta rodada, mais cinco de cada passaram com PostgreSQL descartável, totalizando 45 observações focadas bem-sucedidas por cenário. As duas requisições são disparadas concorrentemente, mas esses testes históricos não forçam todas as intercalações possíveis. Não foi possível reproduzir a causa original. Os testes novos de remarcação usam pausa controlada e demonstram defeitos distintos, sem atribuí-los às falhas antigas.

Mitigações já presentes na PR: tradução de `40001` e `40P01` em 409 nas escritas serializáveis; testes de erro no commit que comprovam rollback; respostas individuais e diagnóstico de tipo/SQLSTATE nos testes de corrida; uma classe de integração por vez, mantendo a concorrência interna dos testes. A injeção de erro confirma o tratamento, não a causa das falhas históricas.

Uma suíte anterior também registrou `Prepared=0` na corrida legada e outra registrou timeout de conexão na inicialização da fixture. Isso comprova falha de inicialização naquela execução. Pressão de recursos é hipótese, não causa demonstrada para qualquer uma das corridas. A suíte completa desta rodada passou.

Risco residual: resposta inesperada ou instabilidade intermitente sem causa identificada. Não houve reprodução de dupla reserva, ultrapassagem de capacidade ou perda de dados. Se voltar a falhar, preservar TRX, status/corpo das duas respostas, tipo/SQLSTATE, fase da falha (inicialização, leitura, gravação ou commit), logs seguros do PostgreSQL e contagem persistida. Esses dados distinguem erro de aplicação, serialização/deadlock e indisponibilidade do ambiente; não aumentar retries nem enfraquecer asserções para ocultá-lo.

## Migrações e compatibilidade

As nove migrations v2 com DDL são aditivas em `Up`. A décima, `TrackBookingScheduleConcurrency`, registra somente metadados de concorrência: seu SQL acrescenta apenas a entrada no histórico EF. Nenhuma migration já aplicada foi editada. O modelo atual não tem mudanças pendentes.

Ensaio desta rodada em cópia local descartável do backup verificado: 17 tabelas iniciais, 27 finais; histórico de cinco para quinze migrations. Todos os valores das colunas preexistentes das 16 tabelas de dados foram preservados. A segunda aplicação foi idempotente. Backup de origem com SHA-256 `fb468c159969c6c6b1fbcbd7a938cea0fe8af38ed598de4a6e2881e8d4e03e6b`. O container do ensaio foi removido; nenhuma escrita na base publicada. `Down` não é procedimento de retorno de produção, pois remove as tabelas v2.

## Verificações da rodada

- Backend: build e publish Release sem avisos/erros, formatação, 37 testes unitários e 193 de integração aprovados, sem testes ignorados; modelo EF sem diferença pendente.
- Regressões focadas: seis testes HTTP/PostgreSQL aprovados; cinco repetições adicionais de cada corrida histórica aprovadas.
- Frontend: formatação, build, regressão de navegação em duas passagens e 13 cenários da suíte consolidada aprovados em Chromium; um cenário de IA real ignorado por exigir ambiente específico. Parte dos cenários v2 simula respostas para verificar a interface; a prova do servidor vem dos testes HTTP/PostgreSQL. CI da ponta enviada deve aprovar antes da decisão de merge.
- Evidências locais ignoradas pelo Git: `work/astra-review-20260924/`, com TRX, resultados Playwright, capturas, SQL da migration, ensaio e estado da revisão. Não contêm credenciais nos relatórios; manifests de QA ficam fora do versionamento.

O primeiro CI desta rodada aprovou o backend, mas o login adicional do teste isolado de navegação levou a suíte ao limite de autenticação por minuto: UI09 recebeu 429. A regressão de menu foi incorporada ao UI06, com todas as suas asserções e logout, reaproveitando a sessão existente. O limite de segurança, a asserção de login 200 e o UI09 foram preservados; não foi acrescentado retry. A nova ponta deve ser verificada pelo CI.

## Decisão de integração e limites

Após o CI aprovar a ponta enviada, a recomendação técnica é integrar o código da PR #17, apresentando a Gabriel o risco residual das corridas. Os achados reproduzidos foram corrigidos. A autorização explícita de merge é exigida pelo próprio prompt; não criar uma aprovação fictícia no GitHub nem considerar revisão documental como execução de testes.

O merge reúne a cadeia das PRs #3–#16 em `main`; as PRs menores só devem ser encerradas como substituídas depois de confirmado o merge. `staging` e branches remotas não são removidas nesta revisão.

A futura publicação ainda exige classificar os registros legados e definir/verificar conflitos entre agendas legada e contextual. O backup contém três contas, três clientes, três prestadores, quatro serviços e quatro agendamentos legados, sem classificação automática entre real e teste. Isso é decisão de ativação da v2, separada da integração do código.

Continuam fora desta entrega: e-mail automático, lembretes, avisos internos, propostas de remarcação, financeiro, assinatura paga, retenção operacional v2 e IA redesenhada. Testes humanos em telefone físico e recebimento visual do alerta no Mac seguem adiados, não aprovados. O teste antigo de IA real da navegação exige ambiente específico e não deve ser apresentado como validado por mocks. Nenhum consumo pago de IA, contratação, deploy ou migração de produção foi realizado nesta revisão.
