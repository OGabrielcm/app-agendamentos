# Relatório consolidado da rodada noturna — 01/10/2026

## Resultado e versão

Trabalho recuperado e continuado somente localmente em .NET/React. Checkpoint `3772ec9` preservado; sequência posterior começa no plano M4 `7abab93`, antes do código. **Aplicação/testes/docs M4.1 verificados em `6683bbba0d8ea77cfbbc3da051d3efdc8a50f826`**. O commit documental seguinte fixa esta referência; não altera a árvore de código testada e não exige repetir seus gates.

Entregues localmente: aviso parcial de clientes semelhantes, API/UI/adaptador da IA readonly (sem inferência real), exportação pessoal gratuita, cancelamento de “este e próximos” e **M4.1 prévia readonly do fechamento de uma data empresarial**. O roadmap completo e M4.2-4 permanecem abertos. Não houve push, PR, merge, deploy, migration de produção, instalação, gasto ou mensagem externa.

## Checkouts, recuperação e preservação

- Original: `C:\Users\Gabriel Cartaxo\Documents\Codex\2026-09-30\task\app-agendamentos-noite`, branch `feat/gabriel-rodada-noturna`, HEAD `9ab1aaf9cdb7659f8807a7176517356ec38cc664`. Commits `9e1e340`, `56e76c1`, `e506eb3`, `9ab1aaf`, base `78891ef1f54d823bb0292a0c234d82f33d574742` e merge PR #33 `fc7eb0b` conferidos. Os arquivos dos recortes existem. O fechamento anterior já tinha pendências; “roadmap completo” como entrega não foi confirmado.
- Cópia ativa gravável: `C:\Users\Gabriel Cartaxo\Documents\Codex\2026-10-01\task\app-agendamentos-noite`, mesma branch/histórico. Clone por filesystem, sem rede; origin aponta ao checkout anterior. Alterações pendentes de exportação/QA do usuário foram preservadas na cópia e completadas, sem stash/reset/commit no original.
- Evidências históricas TRX lidas como XML: 30 unitários e 161 integrações aprovadas, zero ignorados/falhas. Esses contadores históricos não foram apresentados como execução desta retomada.
- AGENTS, CLAUDE, PROGRESS, padrões backend/documentação/verificação/agentes, regras/SDDs, plano/fechamento e vault lidos. Nenhum comando local /plan ou /go foi encontrado; planejamento e execução ocorreram como fases documentadas, sem inventar comando.
- Git opera no sandbox que criou a cópia; conferência elevada em outra conta recusou ownership. Não houve safe.directory, alteração de ownership/ACL/permissão ou configuração de segurança. Bundle local permite futura recuperação dos commits sem modificar essas políticas; importação não executada, pois o original tem alterações pendentes.
- Revisão delegada autorizada por `padroes/agentes.md`, usando `gpt-6.1-sol/high` conforme solicitado. Não se declarou nova comprovação da seleção do modelo da plataforma principal.

## Commits locais e recortes

| Commit | Conteúdo verificado |
| --- | --- |
| `9e1e340` | Plano completo inicial, já existente. |
| `56e76c1` | Aviso não bloqueante de clientes semelhantes, já existente. |
| `e506eb3` | API/UI/adaptador de assistente readonly, já existente; feature desabilitada. |
| `9ab1aaf` | Documentação/evidências iniciais, checkpoint original. |
| `99d0a4e69848bbb07850b0da5088bac979bfff9d` | Exportação pessoal, testes e QA Windows/jornada real. |
| `a9a3f571406e8a5191f690d263fc42f6756719fc` | Referências documentais da retomada. |
| `0270fcf` | Plano G1.1 antes do código. |
| `45a0d1652b21dd58d77fb62b8148ecda0dc7f54f` | Cancelamento futuro de séries, código/testes/docs. |
| `3772ec9e8a1e84150165924a129f3b1723da03a8` | Checkpoint revisável G1.1, referências e vault. |
| `7abab93` | Plano próprio M4 de fechamento de uma data antes do código. |
| `6683bbba0d8ea77cfbbc3da051d3efdc8a50f826` | Prévia M4.1 readonly, código/testes/contratos e reconciliação documental. |

Todos os commits novos continuam locais. Exportação e G1.1 mantêm seus registros históricos no relatório de retomada; os gates abaixo cobrem a árvore da aplicação após M4.1.

## Exportação pessoal V1 concluída localmente

GET `/api/v2/minha-conta/exportacao`: JSON gratuito do próprio perfil/preferências e clientes/serviços/atendimentos/propostas particulares de todo o histórico, inclusive inativos/cancelados. Snapshot RepeatableRead, DTOs explícitos, verificação de propriedade/referências e credencial revalidada em conexão nova após serializar. Sem empresas/financeiro/sessões/links/segredos, escrita ou schema novo. Limites 10.000 registros por coleção/16 MiB recusam exportação com 413 sem truncar; inconsistência 409 e revogação 401.

UI Minha conta baixa apenas por clique, preserva formulário de senha e descarta resposta após logout/troca de conta. QA Windows usa SDK/Node/Chromium/PostgreSQL já existentes. Corrigidos binding de arrays, resolução duplicada de Docker e perda de variáveis por UseNewEnvironment; a tentativa de alteração de ACL do rascunho foi retirada. Cenários reais verificam duplicidade não bloqueante, atendimento manual com IA desligada, serviço atualizado/inativo e exportação com snapshots originais.

## G1.1 concluído localmente e preservado

Prévia/confirmador de cancelamento de “este e próximos” nas séries particulares e empresariais. Considera futuras Agendado a partir da âncora por cronologia atual, com permissão por ocorrência. Preserva passado, anteriores e terminais. SHA256 dos fatos/propostas; confirmação reconsulta em Serializable, reutiliza cancelamento individual/fila/propostas/auditoria/cota na mesma transação, cancela todas ou nenhuma e exige nova prévia se mudou.

UI exige confirmação, aborta/desconsidera respostas antigas e, se resultado incerto, orienta conferir calendário antes de outra escrita. 13 casos novos PostgreSQL incluem disputa de lote/proposta, cota e rollback após primeira escrita; duas jornadas reais desktop/celular preservam primeira ocorrência e cancelam próximas. **Edição/propostas futuras em lote continuam abertas**; G1 não foi declarado completo.

## M4: plano próprio e menor recorte definido

1. **M4.1 entregue:** inventário readonly por uma data empresarial, exclusivo do proprietário. Sem exigir assinatura/piloto para consultar compromissos. Todos os Agendado, inclusive já iniciados, com snapshots, profissional/espaço, série e hasStarted; terminais/outras datas intactos. Listas distintas de propostas dos atendimentos e propostas entrando na data de originais de outro dia.
2. **M4.2 planejado:** confirmar pelo dono com justificativa/prévia revalidada, persistir fechamento/cancelamentos atômicos, bloquear novas reservas/séries/opções/propostas e aceite na data.
3. **M4.3 planejado:** pendência urgente, aviso individual em caixa local e remarcação com aceite do cliente; acertos financeiros manuais.
4. **M4.4 planejado:** reabertura auditada libera novas reservas sem restaurar cancelamentos. Não é encerramento definitivo da empresa V3.

Contrato implementado: GET `/api/v2/empresas/{companyId}/fechamentos/previa?date=YYYY-MM-DD`. No-store, 400 data ausente/inválida, 404 empresa sem propriedade, 409 PREVIA_INCONSISTENTE. DTO contém empresa/data/fuso/instante, bookings, bookingProposals e incomingProposals; sem contatos/tokens/financeiro. Snapshot RepeatableRead/AsNoTracking, referências validadas incluindo CompanyId de propostas ligadas por atendimento. Sem POST, SaveChanges, auditoria, notificação, alteração de cota, entidades ou migration.

UI Empresas mostra ao dono “Consultar impacto de uma data”, lista completa, fuso/instante, indicação já iniciado, vazio/erro; troca de data/empresa/sessão e desmontagem descartam respostas antigas. Não confirma fechamento. Revisão independente encontrou proposta contaminada omitida e instante ausente; ambos corrigidos com testes, diff reconferido sem outro defeito concreto. 17 casos novos PostgreSQL, seis cenários UI simulados e duas jornadas reais adicionais.

**Contratos indispensáveis antes de M4 de escrita:** tratamento de Agendado já iniciado se admitir hoje/passado; remarcação depois de CanceladoPorFechamento (original versus nova reserva vinculada, ID/snapshot/estado); resolução de pendências quando recusa/silêncio/sem remarcação; invalidação/aviso de proposta entrando preservando original de outro dia. Não se inventou condição, preço, prazo ou feature. Justificativa, autoridade do dono, bloqueio, aviso individual, reabertura sem restauração e acerto manual já estavam aprovados e não precisam nova aprovação.

Arquivos M4: CompanyClosurePreviewService.cs, CompanyClosurePreviewsController.cs, Program.cs, CompanyClosurePreviewTests.cs, CompanyClosurePreview.tsx, CompaniesPage.tsx, styles.css, company-closure-preview.spec.ts e company-closure-preview-real.spec.ts. Documentos: plano M4, entrega, README, PROGRESS, CHANGELOG, ARCHITECTURE, DESIGN, API, roadmap/plano/fechamento/retomada, matriz, roteiro e notas 01/03/05/08/09 do vault. AGENTS/ADR/regras não alterados mecanicamente: esta leitura aplica contratos existentes.

## Gates finais executados

Toolchain existente: .NET 10.0.400, Node 22.23.3, PostgreSQL 18.6, Playwright/Chromium do lockfile. Restore locked offline usou cache existente; sem instalação/download novo. Variáveis/diretórios de processo em área permitida; .env/UserSecrets/segredos/pessoais não lidos.

| Gate | Resultado final | Evidência local em work/evidence |
| --- | --- | --- |
| dotnet build Release sem restore | 0 avisos/0 erros | m4-final-build.log |
| dotnet test unitários Release sem build/restore | **30/30**, 0 ignorados | m4-final-unit.trx e .log |
| dotnet test integrações PostgreSQL Release sem build/restore | **203/203**, 0 ignorados, 2m11s | m4-final-integration.trx e .log |
| dotnet format verify-no-changes sem restore | Exit 0 | m4-final-format.log |
| dotnet publish Release sem build/restore | Pacote local, sem servidor publicado | m4-final-publish.log; work/qa/publish-m4-final |
| npm test | **8/8**, 0 ignorados | m4-final-frontend-unit.log |
| npm run build e format:check | TypeScript/Vite/Prettier aprovados | m4-final-frontend-build.log; m4-final-prettier.log |
| npm run test:mock | **23/23**, 36,0s, 1 worker/0 retries | m4-final-mocked.log |
| npm run test:e2e com três specs reais | **6/6**, 15,4s, 1 worker/0 retries | m4-final-real-results.json e .log |
| node --test scripts/tests/evaluate-agenda-ai.test.mjs | **3/3**, HTTP sintético | m4-final-evaluator.log |
| Review independente | Duas correções reconferidas, nenhum defeito concreto restante | Relato registrado na entrega M4.1 |
| Links/documentação/diff | 443 links locais, zero falhas; diff conferido antes dos commits | m4-doc-links.log; git diff --check |

203 integrações incluem schema/drift, autorização, concorrência, exportação, G1 e M4. Teste de leitura prova SQL somente SELECT, contagens/estados intactos e snapshot coerente sob alteração concorrente. Propostas legítimas de outra empresa não entram; referências contaminadas entram como candidatos e recusam inventário, sem vazamento.

Seis jornadas reais não usam route.fulfill. Massa sintética própria; duas anteriores cobrem duplicidade/atendimento/snapshot/exportação/IA desligada, duas G1 cancelam futuras, duas M4 criam propostas saindo/entrando e verificam que os atendimentos permanecem idênticos após consulta. Desktop 1440px/celular 390px sem rolagem horizontal; capturas finais inspecionadas em `work/qa/m4-real-final-20261001/captures`.

As 14 jornadas legadas e ensaio Python de backup não foram repetidos: sem schema novo e algumas dependem de postgres.env, ausente por desenho neste QA. Não alegar regressão integral dessas jornadas, CI remoto, aparelho físico ou aceite humano. Mocks, doubles, avaliador HTTP e Codex **não comprovam inferência real do produto**.

## QA e estado de execução

Sessões próprias de exportação/G1/M4 encerradas pelo stop validando PID/executável/argumentos e labels/ID do container. As duas M4 usam containers `agendamentos-ui-qa-574b8909e9fd401bb4cc1669e901eb5e` e `agendamentos-ui-qa-609b0b8bca064512ad55b811d2d48fed`; manifestos stopped, nenhum recurso próprio ativo após conferência. Capturas/logs preservados.

Três containers anteriores de outras sessões (`agendamentos-ui-qa-4e1d0983`, `agendamentos-ui-qa-53af48df`, `agendamentos-ui-qa-437e4381`) permanecem intactos. Não foi afirmado “zero containers QA no host”.

## Roadmap completo em estado atual

| Programa | Estado verificado/pendência |
| --- | --- |
| N0 prontidão, A1-A3 rastreabilidade/demo | Planejamento/matriz/docs existentes; ferramentas disponíveis; revisão de UX/escopo e ensaio/defesa finais com Gabriel pendentes. |
| Base v2, piloto, gestão, convites | Publicados conforme histórico; não reinspecionada produção nesta rodada. |
| M1 escala/saída | Integrados à main em c4f7328/fc7eb0b; publicação pendente. |
| M2 exceção de horário, M3 ausência | Pendentes; acordos/aceites/condições do fluxo devem estar explícitos. |
| M4 fechamento de data | M4.1 readonly local; M4.2-4 e contratos de escrita acima pendentes. |
| G1 séries | Cancelamento futuro local; edição/propostas futuras em lote pendentes. |
| G2 clientes semelhantes/unificação | Aviso parcial local; pendência persistente, campos/ID sobrevivente/conflitos de unificação pendentes. |
| G3 catálogo/snapshots | Comportamentos existentes e regressões; mudanças incompatíveis requerem fluxo aprovado. |
| F1-F4 financeiro | Recebimento integral/confirmador, despesas, termos/acertos manuais e dashboard/exportação financeira pendentes. Não inventar preços ou metas. |
| P1-P3 planos/cobrança | Cota e piloto existentes; contratos de direitos/upgrade/downgrade/cancelamento e cobrança real pendentes; preço/provedor antes da integração. |
| V1 privacidade/exportação | Exportação pessoal básica local; auditoria por contexto e exportação empresarial/financeira restantes não declaradas completas. |
| V2-V4 administração/privacidade | Propriedade, encerramento definitivo, exclusão/retenção pendentes; política/autorizações antes de operações destrutivas. |
| C1-C2 comunicação | Caixa local publicada e efeitos novos testados; transporte externo não integrado/executado. WhatsApp manual, sem API automática ou chat novo. |
| I1-I4 IA | API/UI/adaptador readonly próprios particulares locais; IA empresarial, inferência real, utilidade/latência/demo real pendentes. |
| Vault | Atualizado junto aos documentos normativos, estados locais/revisão/planejado preservados. |

O plano completo conserva critérios/dependências/testes de cada ID; nenhum pacote foi removido por não caber em uma noite. Critérios acadêmicos confirmados: escopo funcional prometido + IA real integrada + interdisciplinaridade + docs/testes/demo/defesa. Guia já fornecido; sem prazo final exato ou obrigação confirmada de deploy público. Com recortes prometidos e IA real pendentes, **não há aceite AV2**.

## Bloqueios e próxima continuidade autorizável

- IA real: Ollama/runtime/modelo não disponível conforme inventário inicial; nenhum runtime/modelo instalado ou inferência executada. Uso/instalação/modelo/licença/capacidade e avaliação exigem aprovação específica, que não foi solicitada durante o sono. Feature continua desligada; avançar independentes.
- M4 de escrita: definir os quatro contratos indispensáveis registrados, conservando regras já aprovadas. G1 restante/G2/M2/M3 exigem planos próprios e contratos/aceites aplicáveis; não inventar condições para “fechar” o roadmap.
- Preços/provedor de cobrança, retenção e UX/escopo acadêmico final continuam com Gabriel. Não reduzem a autorização de código/testes independentes nem foram tratados como aprovados.
- Library: o helper oficial falhou antes de prepare com “Library prepare_uploads is not available”; não há ID ou salvamento confirmado. Por instrução posterior, nenhuma nova tentativa ou rota alternativa foi usada. Entrega segue em arquivos locais e texto integral para o coordenador montar arquivo revisável.
- Original fora da raiz gravável/ownership entre contas: preservado. Transportar bundle futuramente requer reconciliar alterações pendentes; não configurada exceção para contornar bloqueio.

## Arquivos finais para entrega

Raiz exata: `C:\Users\Gabriel Cartaxo\Documents\Codex\2026-10-01\task\app-agendamentos-noite`.

- Plano completo: `docs/plano-rodada-noturna-2026-10-01.md`.
- Este consolidado: `docs/relatorio-consolidado-rodada-noturna-2026-10-01.md`.
- Plano específico M4: `docs/plano-m4-fechamento-data-2026-10-01.md`; entrega: `docs/entrega-previa-fechamento-data.md`.
- Histórico de retomada: `docs/retomada-rodada-noturna-2026-10-01.md`; fechamento inicial: `docs/fechamento-rodada-noturna-2026-10-01.md`.
- Cópias para transporte em `work/artifacts`: Plano-completo-roadmap-app-agendamentos-2026-10-01.md, Relatorio-noturno-app-agendamentos-2026-10-01.md, Plano-G1-cancelamento-serie-2026-10-01.md e Plano-M4-fechamento-data-2026-10-01.md.
- Bundle: `work/evidence/retomada-noturna.bundle`, base requerida 9ab1aaf, verificado; fechamento Git informa sua ponta/SHA256 exatas.

Sem perguntas opcionais. Todo o trabalho viável deste recorte foi concluído localmente, com limites e contratos seguintes explícitos.
