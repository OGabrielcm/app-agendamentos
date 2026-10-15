# Estado de trabalho do app-agendamentos

Último checkpoint acrescentado em **15/10/2026, UTC**; seções anteriores conservam suas datas. Esta é a síntese corrente; evidências datadas, contratos e checkpoints conservam suas fontes. Não há promessa de acompanhamento fora da execução ativa.

## Migração Vercel → Railway — preparação de 15/10/2026

Gabriel pediu a migração completa e escolheu inicialmente `https://api-production-ef992.up.railway.app`. Branch própria `feat/railway-unified-hosting-2026-10-15`, sobre #76/`e64aab1`; [procedimento, inventário, gates e retorno](docs/operacao/migracao-vercel-railway-2026-10-15.md), ADR-70. Frontend compilado na imagem ASP.NET existente, host estático com fallback público restrito, headers/cache, fontes em arquivos e gate adicional de imagem. Sem migration ou dependência de produção nova. Implementação local em revisão; main continua `574255d` pela API, nenhuma integração/publicação executada.

Verificação desta árvore: build Release sem avisos/erros, format, EF sem drift, 30 unitários, 14 casos novos de hospedagem; nove testes PostgreSQL de sessão/saúde passaram aqui e na base `e64aab1`. Node 22.23.3: instalação locked, format, 25 testes e build aprovados. Chromium com Kestrel/dist, PostgreSQL e conta sintéticos passou navegação/login/recarga/restauração/logout, zero CSP e tráfego externo bloqueado. Ensaio proporcional, sem IA real, e-mail externo ou QA global. SDK Docker bloqueado por Forbidden; imagem final e CI completo ainda pendentes do runner, sem bypass. Revisão de segurança corrigiu a rota pública sem liberar backend e retirou fontes inline sem afrouxar CSP; JWT/guard, schema e locks preservados. Gate documental: 42 testes/272 Markdown/zero defeitos/18 snapshots; diff sem erros.

MCP Railway somente leitura confirmou configuração live sem source Git e patch STAGED `62fc9e15-d4d7-4912-a94b-337ca74807ad` com repo/main/checkSuites, preservado. Último deployment SUCCESS `d3d74e83-9546-4127-8013-b25ce8becda4`, sem commitHash na metadata; não prova SHA/schema. Não aplicar patch/deploy para testar o vínculo Git. A guarda Vercel #76 e identidade #64 continuam drafts nas pontas `e64aab1`/`678ca09`, CI aguardando runner; respeitar sua revisão/integração e pós-merge antes de compor a migração. A fila #72–#75/legada e os três chats externos permanecem preservados, sem autorização de implementação adicional.

Publicada [PR #77](https://github.com/OGabrielcm/app-agendamentos/pull/77), draft sobre #76, fonte de aplicação `1fccbee869c8f2265a4ea060ad7a2490d3cf92df`. CI dessa fonte enfileirado: PR [backend 38741092589](https://github.com/OGabrielcm/app-agendamentos/actions/runs/38741092589)/[docs 38741092881](https://github.com/OGabrielcm/app-agendamentos/actions/runs/38741092881), push [backend 38741017793](https://github.com/OGabrielcm/app-agendamentos/actions/runs/38741017793)/[docs 38741018009](https://github.com/OGabrielcm/app-agendamentos/actions/runs/38741018009). Reviews e comentários de linha vazios na consulta; o bot Vercel informou preview automático Ready, preservado e distinto de produção. Sem deploy manual ou corte de produção. Este registro seguinte é documental e exige seus próprios gates remotos; testes locais referem-se à árvore de aplicação preservada.

Próximos gates: CI/imagem e composição final, versão/schema e backup restaurável, configuração exata da origem, política dos links vercel.app e janela de produção. O domínio antigo não pode ser transferido por DNS; redirect provisório ainda depende da Vercel. Não declarar retirada completa enquanto essa dependência existir.

## Continuação retomada — Luna/Max e três chats preservados

Gabriel pediu manter **Luna/Max** nos Devs/auxiliares e reutilizar os três chats cloud existentes após a documentação acadêmica. [AGENTS](AGENTS.md), [padrão](padroes/agentes.md), [plano](docs/planejamento/orquestracao-cloud-2026-10-05.md#retomada-vigente--08102026-americasao_paulo) e notas afetadas do vault registram a preferência, distinguindo solicitação de runtime verificado. XHigh do orquestrador continua solicitado, sem confirmação técnica.

Git read/fetch e API do repositório funcionaram com autenticação existente nesta consulta; pull/push/admin expostos, nenhuma PR aberta antes desta publicação. Main remota `b61e147241795fabebc3a62e5cfb6d7632cb4a73`; CI documental dessa fonte [37779558013](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37779558013) aprovada. Runtime running, spec/observed 2/2, rede unrestricted com enforcement unknown; operações verificadas não provam acesso irrestrito geral.

Na preparação, os três chats Dev #01/#02/#03 estavam `idle`. Gabriel encaminhou as orientações e, na nova consulta, os três receberam os pedidos e estavam `active`, com turnos `inProgress`: Dev #01 `01a11d67-c6d1-74bb-9f5e-081d4e81c987`, Dev #02 `01a11d67-e3f1-738b-91af-0f5db4b2d29e`, Dev #03 `01a11d67-f9e6-70cf-9da8-1e56244bb5e8`. Títulos L/Max não comprovam configuração efetiva; as mensagens registram a preferência solicitada. Ferramentas permitem leitura, sem envio de comando aos chats. Auxiliares Luna/Max existentes revisaram os recortes somente por leitura.

A [primeira rodada](docs/planejamento/roadmap-execucao-v2.md#primeira-rodada-de-continuação) prioriza unificação com referências F1 reais, contrato produtor financeiro e inventário readonly consumidor. Recebimentos imutáveis não serão reescritos; contrato revisado precede escrita. React segue vigente com refatoração por recorte. [Parada explícita](docs/planejamento/roadmap-execucao-v2.md#parada-antes-do-fechamento) antes de IA real, e-mail externo e QA global; testes por PR continuam.

Escopo da [PR #57](https://github.com/OGabrielcm/app-agendamentos/pull/57): somente documentação e instruções de retomada; sem aplicação, schema ou produção alterados. Verificação: diff sem erros de whitespace; validador documental com 269 Markdown e zero defeitos correntes, preservação dos 18 snapshots confirmada. CI documental da fonte `7959ef7cb2036e9b8f550e8edab643e82ec7db50` aprovada por [push](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37846418597) e [PR](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37846483914). O registro posterior da retomada exige CI próprio da ponta final antes do merge; CI de aplicação não é acionado pelo diff somente documental.

## Organização documental #53 — concluída e integrada

Gabriel autorizou planejar e aplicar a [demanda #53](https://github.com/OGabrielcm/app-agendamentos/issues/53). A [PR #55](https://github.com/OGabrielcm/app-agendamentos/pull/55), fonte `7b7c897ac1255edd2275a205498a95717fb15fd7`, foi integrada em `f43bbd9fbb38fc56a51276fb82d35c24f64f2974`, sobre a base documental `a92f7ff`. Pais e árvore do merge idêntica à fonte aprovada foram conferidos. O CI completo e documental pós-merge passaram; o fechamento documental registra essas fontes e a issue conserva o protocolo de encerramento.

| Ideia implementada | Resultado verificável |
| --- | --- |
| Entradas e continuidade | README/AGENTS/CLAUDE/PROGRESS/vault 00/01 têm papéis distintos; seis entradas 88,2% menores na fonte publicada, dentro dos budgets. Gates e autorizações preservados; 18 snapshots integrais com caminho/SHA/hash de origem. |
| Catálogo e navegação por finalidade/domínio | 140 documentos organizados com 69 atalhos e fragmentos conhecidos; propostas/contratos parciais conservam limites. [Índice](docs/README.md), [catálogo](docs/documentation-contract.json), [arquitetura](ARCHITECTURE.md) e [scripts](scripts/README.md). |
| Manutenção e CI documental | Validador stdlib com 42 testes e CI próprio em PR/push. 269 Markdown catalogados, zero defeitos correntes, baseline com 24 destinos ausentes/um fragmento inválido demonstrado. Guias locais reconciliados com v2. |

[Revisão e evidências](docs/evidencias/organizacao-repositorio-2026-10-08.md) registram fonte/runs/limites. CIs push/PR na ponta exata aprovadas: backend/frontend [37774878533](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37774878533)/[37774942411](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37774942411), documental [37774878675](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37774878675)/[37774942396](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37774942396). Pós-merge documental [37777086256](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37777086256) aprovado; backend/frontend [37777086220](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37777086220) aprovado.

ADR/KNOWLEDGE e os 396 arquivos originais não Markdown seguem byte a byte. Aplicação, testes de aplicação, schema/migrations, locks, executáveis operacionais e trabalho externo não foram alterados. O fechamento passa pelo gate documental da sua própria ponta; resultados pertencem às fontes indicadas e não comprovam produção, IA real, e-mail externo ou aceite humano.

## Base funcional integrada — evidência de 07/10/2026

Main funcional `a06938567466d0b11daa0e560e58a12a7cb123eb`: as três frentes foram revisadas, corrigidas e integradas na ordem #51 → #50 → #49. O fechamento documental posterior não atribui novos testes ou publicação a commits somente documentais.

| Frente | Integração confirmada | Escopo e evidências |
| --- | --- | --- |
| Auditoria profissional #51 | `c078a1391c45c2ea4ddda9c20bd0aa77e61b5b67` | Consulta profissional readonly parcial pela raiz atual. Teto indevido 128/129 corrigido, sem remover proteção contra ciclos/referências incoerentes. [Contrato v1](docs/contratos/auditoria/contrato-auditoria-profissional-2026-10-07.md), [revisão](docs/evidencias/revisao-pr51-orquestrador-2026-10-07.md), [entrega](docs/evidencias/entrega-auditoria-profissional-2026-10-07.md). |
| F1 #50 | `3007222d32818d74f6fde9dac500005ead930465` | Primeiro recebimento manual integral, positivo e após conclusão; idempotência/reconciliação, snapshot monetário e auditoria atômica. Rejeição definitiva não conserva comando incerto. [Contrato v1.2](docs/contratos/financeiro/contrato-f1-recebimento-manual-2026-10-07.md), [revisão](docs/evidencias/revisao-pr50-orquestrador-2026-10-07.md), [entrega](docs/evidencias/entrega-f1-recebimento-manual-2026-10-07.md). |
| M2 #49 | `a06938567466d0b11daa0e560e58a12a7cb123eb` | Opções/prévia reais readonly, sem proposta, reserva, hold, aviso ou fato persistente. Composição preserva helper do Dev e regressões de ambos os autores. [Contrato v0.1](docs/contratos/agenda/contrato-m2-excecao-pontual-2026-10-07.md), [revisão](docs/evidencias/revisao-pr49-orquestrador-2026-10-07.md), [entrega](docs/evidencias/entrega-m2-excecao-pontual-2026-10-07.md). |

CIs exatas e pós-merges das três frentes aprovadas. CI final da main [37646462722](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37646462722) passou na tentativa 2: verify original preservado, somente frontend reexecutado na mesma fonte após limite total do job. Fonte composta `bc302d76f7ad6d99854324593462dd9436ead7b7`: **744 PostgreSQL/30 unitários, 150 mocks, 57 reais e quatro skips existentes separados**; árvores/artefatos conferidos. A íntegra de runs, fontes, correções e limites está no [checkpoint](docs/planejamento/checkpoint-orquestracao-2026-10-05.md) e nas revisões próprias.

ADR-58 auditoria, ADR-59 F1 e ADR-60 M2 conservam decisões distintas. As integrações anteriores #42/#44 e o HOLD histórico de merge estão superados quanto à integração; publicação/schema permanecem separados, sem nova autorização de produção.

## Fila de contratos e decisões de produto

| Próximo recorte | Condições pendentes e fonte |
| --- | --- |
| Escrita M2 | Rever contrato; decidir expiração, desistência após primeiro consentimento e hold. Duplo consentimento explícito e revalidação serializável final permanecem necessários. Autoridade empresarial/delegação não são concedidas pela prévia. [Contrato M2](docs/contratos/agenda/contrato-m2-excecao-pontual-2026-10-07.md). |
| Preço zero, correção/reconfirmação e devolução F1 | Preço zero continua pendente. Decidir direitos sobre outro autor, saída/fim do ciclo, reconfirmação, valor/limite, parcialidade, titular/recebedor e autoridade após encerramento. F1 atual não libera estes fluxos; qualquer transferência aceita, inclusive A→B→A, bloqueia o recorte inicial conforme contrato. [Preparação F1/F2](docs/propostas/preparacao-f1-correcao-devolucao-f2-2026-10-07.md). |
| F2 e acertos | F2 exige contrato de categoria/data, pagamento, alteração/correção, idempotência, consulta histórica e comprovante. Previsão não reduz saldo realizado; dias de corte dos acertos continuam pendentes. Profissional recebedor direto empresarial usa financeiro pessoal pago, decisão já aprovada. [Contrato financeiro](docs/contratos/financeiro/contrato-paralelo-financeiro-planos-2026-10-05.md), preparação F1/F2. |
| Novos fatos de auditoria profissional | Whitelist atual não absorve M2/F1 automaticamente. Cada classe exige ação/recurso/contexto, pessoa afetada e raiz de cada participante no instante causal, prova imutável e atomicidade em contrato consumidor/produtor revisado; sem ActorId como prova isolada ou backfill inventado. Saída retira acesso; reentrada exige nova raiz. [Contrato de auditoria](docs/contratos/auditoria/contrato-auditoria-profissional-2026-10-07.md). |
| M3 e transferência de propriedade | Propostas documentais, sem implementação antecipada nem promoção a regra aprovada. [M3](docs/propostas/contrato-m3-ausencias-2026-10-07.md), [propriedade](docs/propostas/contrato-transferencia-propriedade-2026-10-07.md). |

Demais recortes, dependências e pendências ficam no [roadmap de execução v2](docs/planejamento/roadmap-execucao-v2.md), sem serem declarados encerrados por esta reorganização. Ausência de recebimento, financeiro desconhecido e assinatura encerrada não comprovam dívida zero.

## Ambiente e produção — última inspeção registrada

O [checkpoint de 07/10](docs/planejamento/checkpoint-orquestracao-2026-10-05.md) registra runtime conectado/em execução, revisions spec/observed 2/2, observações atuais naquela consulta, modo unrestricted e enforcement unknown. Draft revision 2 preservado; Git/API funcionaram com autenticação existente, sem exposição/substituição de credenciais. Configuração salva e runtime observado são evidências distintas, não uma inspeção nova desta tarefa.

QA integrado sintético de fonte `bc302d7`, com árvore idêntica à main funcional, respondeu API/UI 200 e tinha **28 migrations**, última `20261007133522_AddManualBookingReceipts`; IA/assistente false. Manifesto privado em `work/ui-qa-orchestrator-integrated/environment.json`; startup reutilizou sessão saudável. Isso prova prontidão do bootstrap/schema observado, não uma campanha funcional global. QA global local continua adiado; CI padrão completa permanece exigida quando aplicável.

Hooks/deployments retornaram **403** na última consulta registrada: não existe prova nova de ausência/pausa de acionamento dos provedores. Constatações de instalações em #42/#44 são datadas; CI versionada não executa deploy. Produção/schema exigem janela própria, backup final, imagem/delta e migration antes do startup. Nenhum deploy/migration/startup manual de produção, custo, credencial, dependência de produção ou dado real foi alterado por esta organização.

Autorizações e restrições vigentes estão em [AGENTS](AGENTS.md); responsabilidades e retomada em [plano](docs/planejamento/orquestracao-cloud-2026-10-05.md) e [protocolo](docs/planejamento/protocolo-revisao-cloud-2026-10-05.md). Comentários não retomam chats; próxima rodada precisa de acionamento efetivo, sem monitoramento futuro prometido.

## CI em runner self-hosted — 14/10

Franquia Actions esgotada; jobs hospedados falham antes dos steps. Gabriel aprovou runner próprio em container Linux na máquina dele ([ADR-64](ADR.md#adr-64--ci-usa-runner-self-hosted-enquanto-a-franquia-actions-estiver-bloqueada), [procedimento](docs/operacao/ci-runner-self-hosted.md)); workflows passam a `agendamentos-ci`, com os mesmos steps/gates. Sem custo, contratação ou mudança de plano.

## Evidências anteriores

O [snapshot integral de PROGRESS](docs/historico/continuidade/2026-10-08/PROGRESS.md) preserva todos os registros anteriores e suas autorizações datadas; o [índice documental](docs/README.md) organiza snapshots e evidências. Histórico das primeiras fases continua em [PROGRESS-historico-2026-09-08](docs/historico/v1/PROGRESS-historico-2026-09-08.md). ADR/KNOWLEDGE não são reescritos por esta reconciliação.

## Guarda Vercel antes da integração — 14/10

Imagens atuais: Vercel conectado ao repositório e main com Production Deployment automático. Railway source main/production, Auto deploy unavailable por falta de acesso GitHub de membro, Wait for CI ligado na captura mais recente. [Guarda específica](docs/operacao/vercel-main-git-deploy-guard-2026-10-14.md)/ADR-68 prepara apenas git.deploymentEnabled.main=false, preservando todos os demais campos; Root Directory da Vercel ainda precisa ser informado antes de depender do efeito. #64 `4ef414c` verify/frontend/documentation success; merge/pós-merge pendentes. [#72](https://github.com/OGabrielcm/app-agendamentos/pull/72) e [#73–#75](https://github.com/OGabrielcm/app-agendamentos/pull/75) preparam regras/contratos, sem implementação. Guard exige CI/review próprios, integração antes de #64 e nova composição/checks da ponta efetiva; não autoriza publicação/migration/startup de produção. Validação JSON/diff, preservação dos campos e gates documentais locais registrados na PR. Nenhum merge ou deploy de teste executado.

## Retomada de 15/10 — root efetivo e nova ponta da guarda

Git/API: main `574255d`, #64 `6485495`, #76 `8bd9fad`; checks dessas fontes concluídos success, sem merge. Captura atual de Gabriel confirma Root Directory Vercel `/`, Project Settings Other e Production Overrides Vite. #76 corrigida: vercel.json raiz só com git.deploymentEnabled.main=false; frontend/configuração/painéis preservados. Filtros CI incluem o JSON raiz, sem alterar runner/steps/timeouts. ADR-69 complementa ADR-68; gates documentais/JSON e CI da nova ponta são exigidos antes do merge. Após guarda/pós-merge, compor #64 e validar sua ponta. #72–#75 CIs documentais verdes nas fontes publicadas; fila restante e parada obrigatória preservadas. Runtime agora spec/observed 22/22, observações atuais, rede restricted/package_managers enforced; sem alterar configuração. Sem deploy de teste ou produção manual.
