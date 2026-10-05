# Entrega da fundação financeira e planos

05/10/2026, Dev #02. Branch `feat/cloud-financeiro-2026-10-05`, base `c21acd7ce9ee2aa2532d5130eca4051c0d56641e`; PR #36 integrada confirmada. Estado: implementação e QA local aprovados, [PR #42 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/42) publicada, checkpoint documental `54d2fb4`. Sem merge ou publicação de aplicação. [Contrato 0.2](contrato-paralelo-financeiro-planos-2026-10-05.md), ADR-52.

## Resultado e escopo

- Direitos por titular/empresa/função/estado/vigência, cota particular gratuita de 30 por mês do atendimento e capacidades 5/10/20. Benefício financeiro acompanha o proprietário atual e conserva a cota particular. Piloto e flag legada não comprovam pagamento.
- Ciclos imutáveis com origem/evidência explícitas, intervalo UTC `[início,fim)` e exclusões PostgreSQL por contexto. Nenhum endpoint público ativa ciclo ou processa pagamento. Ciclos sintéticos são identificados na API/UI.
- Fim do ciclo e capacidade excedida bloqueiam reservas e vínculos novos; consulta/exportação autorizadas e resolução de reservas existentes permanecem. Desativação explícita conserva proteções de acordos/atendimentos; não há escolha futura completa de downgrade nesta fundação.
- Versões futuras de condição de aprovação de ausência, proposta pelo proprietário e decisão pelo profissional; aceite/recusa/revogação, auditoria e aviso local transacionais. Alteração semanal mantém raiz do acordo; saída/reingresso não herda a versão anterior. Histórico próprio mínimo permanece após saída sem acesso empresarial geral.
- Interface real em Planos e financeiro/Empresas, estados de erro/permissão, leitura de avisos e recuperação de resposta perdida por consulta do estado persistido. Aceitar condição de ausência não aceita valores monetários.

G1.2, G2.1, exportação pessoal schema 2 e auditoria exclusiva do proprietário permanecem. F1 recebimentos/correção/devolução, F2 despesas, termos/acertos monetários F3, relatórios F4, P2 completo e cobrança P3 continuam abertos. Não declarar núcleo como assinatura contratada ou financeiro completo.

## Evidência real

| Verificação | Resultado | Artefato local ignorado pelo Git |
| --- | --- | --- |
| Baseline isolado `c21acd7` | 268/268 PostgreSQL, zero falhas/ignorados, 4m35s | `work/qa/finance-base-c21acd7/*.trx` |
| Backend final | 280/280 PostgreSQL, zero falhas/ignorados, 5m10s | `work/qa/finance-final-all/*.trx` |
| Novos planos/condições | 7 + 5 testes PostgreSQL incluídos nos 280; período, cota, capacidade, propriedade, funções, concorrência, histórico e Down | `work/qa/finance-slice/finance-plans-final.trx`, `finance-terms.trx` |
| Unitários | 30/30 | `work/qa/finance-unit/*.trx` |
| UI real | 2/2 Chromium, 1440/390 px, zero retries, 10,7s | `work/qa/finance-real-final/results.json`, `artifacts/*/*.png` |
| Restauração das novas coleções preenchidas | 30 tabelas, cinco exclusões, inventário idêntico; um ciclo sintético, quatro versões e oito avisos | `work/qa/finance-restore/result.json` |
| Regressão histórica de backup | Legado/coexistência/corte/piloto/atual; 26 migrations, 30 tabelas, cinco exclusões, nove registros sintéticos; checksum/constraint falsa de mesmo nome/constraint de agenda ausente rejeitados | `scripts/tests/test_backup_restore.py` executado em PostgreSQL descartável, 68s |
| Gates | Build Release zero avisos/erros; .NET format; EF sem drift; frontend build/Prettier e um arquivo de testes Node aprovados | Saídas de comandos desta execução |

No desktop, o teste encaminhou um aceite real à API e descartou somente sua resposta. PostgreSQL ficou `Accepted`; UI bloqueou reenvio, consultou o estado e reconciliou. O teste não fabrica resposta de persistência. A restauração usa dados exclusivamente sintéticos e confere fingerprints de todas as tabelas; pacote privado permanece em `work`, sem publicar dump ou credenciais.

Testes existentes que ativavam a operação por booleano passaram a usar piloto explícito. O teste de Down G2 inicia no seu target histórico para não ser mascarado pelo novo Down protegido; a nova proteção tem teste próprio. Primeiras tentativas interrompidas/erro de seletor de teste foram corrigidas; resultados acima são os finais, sem relaxar gates.

## Schema e inventário para integração

Migration local provisória `20261005181534_AddPlanRightsAndFinancialTermConditions`: três tabelas, FKs Restrict, checks/unicidade e duas exclusões de período. Down recusa apagar condições/ciclos. Não altera migrations anteriores nem o schema de produção; aplicação nesta execução somente em bancos descartáveis.

| Coleção | Contexto/referências | Preservação e dependência |
| --- | --- | --- |
| `SubscriptionPaidCycles` | Titular particular ou empresa; origem/evidência/intervalo/capacidade | Ciclo acompanha empresa na propriedade; não contém meio de pagamento. Dívida permanece desconhecida |
| `FinancialTermsVersions` | Vínculo, raiz de convite aceita, autores de proposta/decisão e condição de ausência | Histórico não é apagado ou herdado por novo acordo. Não referencia clientes ou calcula aluguel/comissão |
| `FinancialTermsNotices` | Versão e destinatário; tipo/instante/leitura | Transacional com decisão; projeção mínima própria, sem detalhes de outro contexto |

Essas são as referências financeiras reais desta fatia para inventário/transferência/retenção. Não existem ainda tabelas de pagamentos, despesas, comissões ou acertos. Exportação pessoal schema 2 não foi ampliada para um relatório financeiro; dívida/inventário indisponível nunca libera execução destrutiva.

## Composição e revisão

Compartilhados: `Program.cs`, snapshot e migration nova; `CompanyService`, `CompanyInvitationService`, `ContextBookingService`, `CompanyBookingService`, `BookingChangeProposalService`, `SeriesProposalService`; navegação `App.tsx`, conexões `CompaniesPage.tsx`, `auditLabels.ts`, configuração de Chromium opcional; scripts de backup; fixtures existentes, documentação central e vault. **AppDbContext, CSS e dependências de produção não foram alterados.** Domínio/API/UI/migration nova: `f7e75cb`. Conexões compartilhadas, snapshot, fixtures e backup: `eaf8597b20ec12ea2cf8a314dbd81d7a7042bbdd`, SHA do código verificado acima. O orquestrador compõe explicitamente snapshot/migration/docs.

Revisão independente `gpt-6.1-sol`/`ultra`, revisor distinto do implementador: capacidade reduzida, legado não verificado, sobreposição, histórico após mudança de papel e resolução após expiração corrigidos/revistos. Revisão da UI resolveu seleção do acordo vigente, retry de fuso, estado incerto e datas de reexecução; nenhum achado concreto restante no checkpoint final. Revisão é de código e testes; execução dos gates acima foi conferida separadamente.

Contratos consumidos por leitura: agenda 0.1 em `22b7706180da5d29aedd44ac37c94d22e8e594b5` (prévia readonly); privacidade 1 em `0ca05a32a559caf309a2d08eadb55d50ca6b09ad` (inventários readonly). Reconsulta após publicação: agenda 0.1 em `09c50a811eeb07e37e5ec969fa8e6fb578ed13bd`, G2.2 readonly verificado; privacidade 1 em `0629ddca9ed27e468aca3386769e64ecc3874725`, inventários readonly verificados/PR draft. Nenhum oferece confirmação persistente ou resolução financeira/destrutiva. Não comprova integração com os consumidores. Main `80c9c20` lida por fetch contém somente documentação adicional de orquestração; a base local não foi trocada, mesclada ou rebaseada.

## Decisões e ponto de retomada

Gabriel aprovou BRL/centavos, comissão até quatro casas, arredondamento por lançamento com empate afastado de zero e seleção da versão pela data do atendimento na marcação, preservada até conclusão/recebimento. Acertos por calendário aprovados; **dias de corte pendentes**. Próxima fatia acrescenta termos monetários/snapshot e segue F1/F2 em ordem; não supor preço/provedor ou cobrança real.

Antes de publicar/retomar, consultar a PR própria: comentários gerais, reviews e linhas, CI e SHA. Ajustes técnicos autorizados recebem teste proporcional, push e resposta com SHA/evidência. Merge/fechamento pertencem ao orquestrador. Não trocar branch/merge/rebase nesta entrega. Chat inativo precisa de retomada explícita; não prometer monitoramento fora da execução. Consulta pós-publicação: PR draft #42, código `eaf8597`, checkpoint publicado `54d2fb4`; nenhum comentário/review/linha na consulta inicial. GitHub indica `mergeable:false` contra main `80c9c20`; há edições concorrentes de documentação central (AGENTS/CLAUDE/PROGRESS/vault/CHANGELOG), a compor pelo orquestrador preservando ambos os registros. Não foi realizado merge/rebase local. A consulta de workflows de pull_request não encontrou execução; CI remoto não é declarado aprovado. Reconsultar estado/SHA/checks e pedidos técnicos na retomada.

Ferramentas novas desta cloud: .NET 10.0.400/EF 10.0.11, Node 22.23.3 e Docker 28.4.0. Skill onboarding solicitada indisponível; seguido README/runtime. Download Chromium recusado por domínio; usado Chromium 151 já instalado. Implementação/revisão delegadas selecionaram `gpt-6.1-sol` com reasoning `ultra`; identidade do orquestrador raiz não é exposta. IA do produto, e-mail externo, UX global e produção continuam fora desta entrega.
