# Estado de trabalho do app-agendamentos

Atualização documental em **08/10/2026, America/Fortaleza**. Esta é a síntese corrente; evidências datadas, contratos e checkpoints conservam suas fontes. Não há promessa de acompanhamento fora da execução ativa.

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

## Contrato em revisão — identidade persistente de clientes

Em 08/10/2026, a continuação Dev #01 começou na base `b61e147241795fabebc3a62e5cfb6d7632cb4a73`. A main mais recente agora é `1de69afdc54674824ec46502759270a3a6813620`, integração da PR #57; a branch anterior e a base do checkout foram preservadas sem merge/rebase. A primeira versão do contrato [unificação persistente de identidade](docs/contratos/agenda/contrato-unificacao-identidade-cliente-2026-10-08.md) recebeu uma aprovação técnica inicial, mas a revisão seguinte encontrou que `excl_v2_cliente_empresa` cobre estados terminais e `excl_proposta_cliente_empresa` cobre propostas expiradas que continuam `Pending`. A v0.2 documentou pré-validação dos predicados completos e `409` sem mutação de fatos em colisão, aprovada na fonte `6f901677548375ef231e8206d596fa4569179b6d`. A leitura das superfícies React/export e dos escritores de status encontrou lacunas adicionais: nulidade dos campos de decisão em exports, leitura de decisão para reconciliar resultado incerto, auditoria explícita, serialização de expiração/revogação/invalidação de propostas e semântica de `AllowCustomerOverlap`. A v0.3 publicou essas definições em `fae8f2b2166e3e6af84b57bc8a2c8556d9148c39`; a CI documental `37850627781` passou. Leituras seguintes fecharam estados de recuperação React, nome único de digest e atomicidade de conclusão/falta com invalidação de holds. A v0.4 foi aprovada por revisores de identidade, backend e UI/export na fonte `2e0648feb49a2131df4f7af2208e88a8fd0cf1f8`; a CI documental `37850959660` passou. As invocações dos reviewers foram configuradas via ferramenta com `gpt-6-luna`/`max`; identidade interna do runtime não verificável.

O contrato conserva `CustomerId`/referências originais em reservas, propostas, avisos e links; define survivor e fonte de cada campo por escolha explícita; não grava nos recebimentos F1, snapshots ou auditoria financeira. Atualiza contratos de exportação nos schemas pessoais 3/empresariais 2 quando o código entrar. Grupo acima de duas identidades, revisão pendente conflitante e horários conflitantes não são resolvidos implicitamente.

PR #62 está aberta contra `main` `1de69afdc54674824ec46502759270a3a6813620`; o contrato v0.4 foi aprovado no HEAD `2e0648feb49a2131df4f7af2208e88a8fd0cf1f8`, com CI documental `37850959660`. Comentários, reviews formais e linhas da PR estavam vazios na consulta posterior; as revisões técnicas independentes aprovaram o contrato. As validações locais da v0.4 registraram 270 documentos sem erro, 42 testes e `git diff --check`. A implementação começa agora nesta branch preservada; dotnet e PostgreSQL local não estão disponíveis, então CI será necessário para testes reais. O teste amplo de scripts teve 53/54 aprovações na rodada anterior: o único caso pendente depende do socket Docker fora da sandbox.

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

## Evidências anteriores

O [snapshot integral de PROGRESS](docs/historico/continuidade/2026-10-08/PROGRESS.md) preserva todos os registros anteriores e suas autorizações datadas; o [índice documental](docs/README.md) organiza snapshots e evidências. Histórico das primeiras fases continua em [PROGRESS-historico-2026-09-08](docs/historico/v1/PROGRESS-historico-2026-09-08.md). ADR/KNOWLEDGE não são reescritos por esta reconciliação.
