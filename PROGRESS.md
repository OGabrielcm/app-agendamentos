# Estado de trabalho do app-agendamentos

Atualização documental em **08/10/2026, America/Sao_Paulo**. Esta é a síntese corrente; evidências datadas, contratos e checkpoints conservam suas fontes. Não há promessa de acompanhamento fora da execução ativa.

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

## Dev #02 — contrato produtor F1 para consumidores (PR #58)

Main foi lida pela API em b61e147241795fabebc3a62e5cfb6d7632cb4a73; a PR #57 foi integrada pelo orquestrador em 1de69afdc54674824ec46502759270a3a6813620. A comparação b61e147..1de69af contém somente sete arquivos documentais; as fontes da F1 permaneceram iguais. O git fetch local falhou porque o proxy na porta 8080 não respondeu; a leitura da main e os commits desta branch foram feitos pela API do GitHub.

A PR #58, base main 1de69af, publica contrato produtor F1 v0.1 para referências financeiras em unificação de clientes e inventários. Fonte F1: PR #50 integrada em 3007222d32818d74f6fde9dac500005ead930465; ManualBookingReceipts.CustomerId referencia ClientesContextuais.Id com Restrict, e BookingId referencia atendimento e snapshot. O contrato também registra as cinco coleções financeiras efetivamente implementadas, autoria/auditoria, imutabilidade de aplicação, limites de leitura e lacunas atuais de CustomerMergePreview/PrivacyInventoryService. Sem endpoint, escrita, schema ou regra nova.

Na primeira ponta da PR #58, documentação CI 37847712060 passou em 19017d59d839709b0fe4c87b6a89dcebcce762e4. Atualização deste estado gera novo HEAD e exige conferência CI própria. Reviews, comentários gerais e linhas da PR #58 estavam vazios na consulta após publicar. O ponto técnico foi compartilhado na PR #57; comentário não acorda chat.

Configuração enviada para a revisão auxiliar: gpt-6-luna / reasoning max. A identidade do runtime da agente raiz não é exposta. Nenhum código/teste de aplicação, migration, produção, custo ou dados reais foi alterado nesta fatia.

## Dev #02 — proposta F1 de correção/devolução (PR #60)

A PR #60 deriva da PR #58 e publica uma preparação separada para correção de declaração e devolução real; não muda o contrato F1 existente. Fonte F1 consultada na main `1de69afdc54674824ec46502759270a3a6813620`, PR #58 HEAD `29db2b6671a4065ecbef166812fdaba0624a6d75`. Origem da proposta: contrato F1 v1.2 integrado; não há coleção/endpoint de correção, devolução ou reconfirmação.

Decisões já contratadas delimitadas: recebimento/snapshot imutáveis; correção não comprova devolução; desconhecido não é zero; consulta/resolução F1 segue sua matriz existente sem preservar credencial revogada. Ator/direito, elegibilidade pós-encerramento, reconfirmação, parcial/limites, evidência, idempotência e concorrência são pendentes. Nenhuma escrita dependente dessas decisões, teste de app ou migration foi introduzida.

Primeiro commit do novo documento: `0dabe150fb4919b72540f568a480e87939d82247`; README, catálogo e PROGRESS atualizados nesta branch. A PR/CI exatos serão registrados após publicar e consultar comentários, reviews e threads da PR.

## Dev #02 — proposta F2 de despesa única (PR #61)

A PR #61 publica proposta de uma despesa individual, sem recorrência. Aprovado: apenas a representação monetária geral BRL-centavos se e quando o valor vier a ser contratado. Pendentes: contexto/titular, direito exato de leitura/criação/resolução, estado do fato, faixa e zero, data, categoria/descrição, evidência, correção, idempotência e retenção. O direito pessoal e recebimento direto de F1 não foram ampliados para despesa. Nenhuma escrita, grant, preço, provedor ou pagamento foi criado.

Fonte: direitos/planos v0.2 e termos/snapshot v1, main `1de69afdc54674824ec46502759270a3a6813620`; F1 produtor em #58 HEAD `29db2b6671a4065ecbef166812fdaba0624a6d75`. Esta branch deriva da PR #60 HEAD `a9adb69e40eed36bfb4eb2cf4f6e40d98a00e8b1`, encadeada à #58. No SHA exato de #60, run documental `37848370664` passou o teste `test_documentation_validation.py` e `validate-docs.py --root . --contract docs/documentation-contract.json`; comentários, reviews e threads estavam vazios na consulta anterior ao registro de resposta.

Documento F2 commit inicial `138ac313a5409a8a4dec2814fc74e90c111b7c35`; índice e catálogo atualizados. HEAD #61 antes desta atualização `c2a55916ea688f5131151187fd199602fefa5c00`; esta alteração exige CI documental próprio. Na última consulta, #61 não tinha comentários/reviews/threads nem execução CI visível; no final serão consultados de novo. Sem código/testes de aplicação, migration ou alteração de produção.
## Evidências anteriores

O [snapshot integral de PROGRESS](docs/historico/continuidade/2026-10-08/PROGRESS.md) preserva todos os registros anteriores e suas autorizações datadas; o [índice documental](docs/README.md) organiza snapshots e evidências. Histórico das primeiras fases continua em [PROGRESS-historico-2026-09-08](docs/historico/v1/PROGRESS-historico-2026-09-08.md). ADR/KNOWLEDGE não são reescritos por esta reconciliação.
