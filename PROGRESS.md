# Estado de trabalho do app-agendamentos

Atualização documental em **13/10/2026, UTC**. Esta é a síntese corrente; evidências datadas, contratos e checkpoints conservam suas fontes. Não há promessa de acompanhamento fora da execução ativa.

## Continuação retomada — Luna/Max e três chats preservados

Registro da retomada publicada em 08/10/2026; main, branches e chats citados naquele registro são fontes históricas, atualizadas na seção corrente Dev #02 abaixo.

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

## Dev #02 — reconciliação documental F1/F2 (PR #58/#60/#61)

Main remota confirmada nesta rodada: `1de69afdc54674824ec46502759270a3a6813620`. PRs abertas e draft; nenhuma integração, rebase ou atualização manual de base. A cadeia permanece #61 → #60 → #58. Ponta #61 antes desta atualização final: `492bea04b410c5baf757ce7937bc639beeddd12e`, baseada na PR #60 em `a9adb69e40eed36bfb4eb2cf4f6e40d98a00e8b1`.

| Regras de produto aprovadas | Escolhas técnicas de contrato | Decisões de produto ainda necessárias |
| --- | --- | --- |
| F2 §11.3: valor, data, categoria e descrição obrigatórios; comprovante opcional; recorrência aprovada; só despesa paga reduz saldo realizado. Financeiro pessoal pago e histórico consultável/exportável após downgrade. BRL-centavos também aprovado. | Validação, centavos, idempotência, FKs, concorrência, autoria e auditoria na mesma transação; fechar no contrato técnico sem nova autorização rotineira. | F1: autoridade/direitos para corrigir declaração própria/de outra pessoa e novas ações após fim de ciclo/vínculo; reconfirmação; parcialidade/limite de devoluções. F2: significado da data e transição prevista→paga; zero/negativos; acesso/resolução após saída para lançamentos em contexto empresarial. |

**Fontes consumidas:** PRD v2 em main, blob `5da9333adf7aaacafeb354288590c6c6365bd205`; regras aprovadas v2 §§2.1, 5.1, 11.1, 11.3, 14.1, blob `00cbe2511290218d8f7cb783220871d8640b8b12`; direitos/planos v0.2, blob `b7a9afbee92e9c3c35145299b1516c0cd51fac34`; termos monetários/snapshot v1, blob `4d206dc8a667c3f34c334085372a7fecadf76bce`. O contrato produtor F1 foi consumido no HEAD #58 `29db2b6671a4065ecbef166812fdaba0624a6d75`; não se presume na main.

**Produtor #58:** inventário de cinco coleções; ManualBookingReceipts é a única com FK direta CustomerId → ClientesContextuais.Id; BookingId referencia atendimento e snapshot; FKs Restrict. Recebimento/snapshot conservam identificadores, nomes, valores, autoria e termos capturados. O HEAD atual da PR #58 avançou por correção aditiva de EOF para `949f9c244435899436565b09186ac4728311fa24`; verificação da versão publicada confirma newline final único e nenhuma linha com whitespace final. A review técnica foi respondida. CI Documentation `38476344184` falhou sem steps/log URL; nenhuma repetição manual.

**Proposta F1 #60/#61:** o branch #60 continua em `a9adb69e40eed36bfb4eb2cf4f6e40d98a00e8b1`; sua base registrada continua sendo a fonte antiga #58 `29db2b6671a4065ecbef166812fdaba0624a6d75`. Não atualizei a base/head da #60 ou #61; composição pertence ao orquestrador. A cópia v0.2 da proposta F1 foi corrigida no descendente #61: §11.1 já exige motivo/auditoria para desfazer marcação incorreta, e devolução só após retorno real do dinheiro; idempotência/atomicidade são técnicas. A review de produto na #61 foi respondida no comentário com evidência.

**Proposta F2 #61:** v0.2 corrige §11.3, preserva esta fatia como uma despesa única, mas reconhece recorrência aprovada fora dela. A escrita aguarda apenas as decisões listadas na coluna acima; nenhum campo obrigatório, BRL-centavos, idempotência ou auditoria virou pedido de autorização rotineiro.

**Consumidores sem alteração de branch:** PR #59, contrato v1/HEAD `6f0af8540e38d2a134edb30fee5ea3c6e02a000b`, conta referências F1 sem divulgar valores/detalhes; PR #62, contrato v0.4/HEAD `1395bb0312fc6fa2f4c96add8458e5cf0518045c`, preserva IDs/recebimentos/snapshots/auditoria e exclui finanças da prévia. Comentários de coordenação foram registrados nas duas PRs. O workflow #59 na ponta documental falhou (Backend `37867007874`, Docs `37867007871`) sem steps/logs; #62 Docs `37863682809` passou, Backend `37863682759` aparece como falha embora o comentário do responsável registre `verify` verde. Nenhum QA global foi inspecionado/iniciado.

**Verificação documental:** no commit de contrato #61 `737fe98bc7d51ab1f95707cce37c1070b54c12d9`, conferi as regras exigidas/aprovadas, perguntas pendentes, paths do catálogo, parsing do JSON e destinos relativos dos links; sem links internos quebrados. Não houve código, testes de aplicação, schema, migration, permissão, dependência ou dado real alterados. Documentation CI #61 nos commits `737fe98bc7d51ab1f95707cce37c1070b54c12d9` e `492bea04b410c5baf757ce7937bc639beeddd12e` falhou; jobs sem steps/log URL. Não repetirei Actions devido ao limite/billing observado. A atualização final deste PROGRESS é somente documental e não tem CI verde verificado.

Comentários/reviews/linhas foram consultados nas PRs #58/#60/#61 após publicação. As solicitações técnicas da #58 (whitespace) e da #61 (§11.3) foram respondidas com commits/evidências; #60 sem review; threads inline vazias. O HEAD final da #61 será confirmado na consulta à PR após este registro.

Configuração: a plataforma não expõe o modelo do runtime raiz; nesta rodada não enviei argumentos de modelo a auxiliares. Sem gastos, produção, IA real, e-mail externo ou QA global. Próximo passo após recomposição da cadeia pelo orquestrador e decisões aplicáveis: uma despesa única ou correção F1, com persistência real, revisão e testes próprios antes da expansão.
## Evidências anteriores

O [snapshot integral de PROGRESS](docs/historico/continuidade/2026-10-08/PROGRESS.md) preserva todos os registros anteriores e suas autorizações datadas; o [índice documental](docs/README.md) organiza snapshots e evidências. Histórico das primeiras fases continua em [PROGRESS-historico-2026-09-08](docs/historico/v1/PROGRESS-historico-2026-09-08.md). ADR/KNOWLEDGE não são reescritos por esta reconciliação.
