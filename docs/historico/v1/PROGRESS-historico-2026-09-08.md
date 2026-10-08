Fonte histórica: [a92f7ff / PROGRESS-historico-2026-09-08.md](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/PROGRESS-historico-2026-09-08.md). Texto/evidências pertencem ao contexto de origem; produto e procedimentos atuais estão no [índice](../../README.md). Os endereços locais foram reconciliados sem renovar o aceite da origem.

# Entrega das fases 5–7

Aplicação publicada e validada no commit de aplicação f245898. Backend: 135 testes aprovados; quatro regressões de Location relativo reexecutadas após correção de proxy. Interface: seis testes cobrindo UI01–UI09 em duas passagens consecutivas na revisão atual, sem retries. Publicação, CORS/HTTPS, login, criação, conflito, cancelamento e prestador confirmados com banco remoto. Backup exportado/restaurado com inventário idêntico.

Pendente para fechar o objetivo: finalizar artefatos, enviar commits ao remoto e confirmar CI na revisão entregue. Autorização abrange todas essas ações; não solicitar nova liberação entre fases.

## Histórico desta rodada

# PROGRESS — finalização das fases 5–7

Status: EM ANDAMENTO. Gabriel autorizou concluir todas as fases e enviar ao remoto.

- Fase 5: interface React/Vite implementada; token em memória, cadastros, agenda, disponibilidade e fluxo de reserva.
- Fase 6 local: 135 testes backend aprovados; seis testes de UI cobrindo UI01–UI09 passaram duas vezes consecutivas sem retries. Docker compilado; CORS validado. Estado/evidências em work/qa/ui-mvp-20260908.
- Fase 7: Railway/PostgreSQL e Vercel publicados, conta inicial criada e login HTTPS confirmado. Foi encontrado Location HTTP atrás do proxy; corrigido para relativo, quatro testes afetados aprovados. A nova imagem ainda precisa ser publicada e o fluxo público completo/backup/restore validados.
- Pendentes: validação pública final, relatório QA/PDF e operacional, commit final, push e CI remoto.
- Nenhum segredo é versionado. Dados QA locais e de publicação permanecem identificados; senhas apenas em diretórios privados ignorados.

## Histórico anterior

# PROGRESS.md — Fase 4: núcleo de agendamento

**Atualizado em:** 2026-09-08. **Status:** concluída e verificada localmente.

Gabriel autorizou a fase 4. Branch `feat/gabriel-nucleo-agendamento`, baseada na fase 3. Nenhum push desta rodada; fase 5 aguarda autorização.

## Entregas e evidências

- [x] Horários livres e validação temporal centralizados, com fuso/grade/fechamento.
- [x] Migration PreventBookingOverlap: tsrange e duas exclusões GiST, provadas por SQL direto.
- [x] Criação, detalhe, cancelamento, reagendamento atômico e conclusão após o término.
- [x] Permissões e tradução de conflito para erro de negócio 409.
- [x] Concorrência controlada contra disponibilidade/cadastros, transições e falha após flush.
- [x] Suíte completa: 127 aprovados (19 unitários + 108 integração); dois limites complementares aprovados. Total distinto: 129, sem ignorados.
- [x] Build sem avisos/erros, restore travado, format e comparação modelo/migration aprovados.
- [x] Migration aplicada no banco local; fluxo HTTP real em banco temporário aprovado e ambiente de teste removido.
- [x] Documentação e avaliação em [fase-4-validacao.md](fase-4-validacao.md).

## Próximo passo

Aguardar autorização para fase 5 (interface). As fases 6 e 7 validam o conjunto com telas e publicam o sistema. O backend pronto não substitui essas etapas.

---

## Histórico — fases anteriores

# PROGRESS.md — Fase 3: autenticação e cadastros

**Atualizado em:** 2026-09-08. **Status:** concluída e verificada localmente.

Gabriel autorizou a fase 3. Branch `feat/gabriel-auth-cadastros`, baseada na fase 2 publicada. Nenhum push desta rodada. Fase 4 aguarda autorização.

## Entregas e evidências

- [x] Identity/JWT, validação de token, papel/vínculo e revogação por SecurityStamp.
- [x] Provisionamento/recuperação por CLI, sem senha em argumento ou usuário padrão.
- [x] Cadastros com DTOs, validação, histórico e impedimentos por reservas futuras.
- [x] Leitura de agenda com isolamento do prestador e cascata de disponibilidade.
- [x] Transações Serializable com repetição completa e rollback.
- [x] Migration UniqueUserEmail aplicada e modelo sem drift.
- [x] Build, restore travado, format e 64 testes aprovados: 11 unitários + 53 integração, sem ignorados.
- [x] CLI e HTTP/Kestrel exercitados em banco isolado, removido ao fim.
- [x] Documentação e avaliação de qualidade: [relatório da fase 3](fase-3-validacao.md).

## Próximo passo

Aguardar liberação para fase 4. Ainda não há escrita de reservas, cálculo de horários, conclusão, constraints de overlap nem frontend. O núcleo deverá reutilizar a unidade transacional e provar disputas com os cadastros/disponibilidade.

---

## Histórico — fases anteriores

# PROGRESS.md — Fase 2: base executável

**Atualizado em:** 2026-09-08. **Status:** concluída e verificada localmente.

Gabriel autorizou a fase 2 após a entrega da revisão documental. Trabalho local na branch `feat/gabriel-base-executavel`, baseada na revisão de contratos. Fases 3–7 ainda não autorizadas nesta rodada.

## Entregas

- [x] Solution/API .NET 10 e projetos de testes unitários/integração.
- [x] Versões fixadas, manifesto EF local e lockfiles NuGet.
- [x] Compose PostgreSQL, configuração local ignorada pelo Git e exemplo sem segredo real.
- [x] Entidades, IdentityDbContext, CHECKs, FKs e migration InitialCreate.
- [x] Health checks e validação da configuração de fuso.
- [x] Workflow de CI sem deploy e README com comandos de execução.
- [x] Verificação final, avaliação de qualidade e entrega.

**Evidências:** build Release sem avisos/erros; restore travado e formatação aprovados; 6 testes unitários + 18 de integração aprovados (TRX em TestResults/verified); migration aplicada no PostgreSQL local; modelo sem drift; health checks HTTP Healthy. Relatório em [fase-2-validacao.md](fase-2-validacao.md). CI no GitHub ainda não executado; alterações locais, sem publicação.

**Próximo passo:** aguardar autorização para fase 3 (autenticação e cadastros).

## Limite desta fase

Não há login, CRUD, cálculo de horários, exclusões de overlap ou protocolo transacional de negócio implementados. Os testes desta fase cobrem infraestrutura/schema; não aprovam toda a matriz do produto. Testes de exclusão usam contexto separado para exercitar a FK no PostgreSQL, sem serem interceptados antes pelo ChangeTracker do EF.

---

## Histórico da revisão documental

# PROGRESS.md — Revisão de contratos e evolução do MVP

**Atualizado em:** 2026-09-08.

**Rodada ativa:** fase 1 documental, autorizada por Gabriel. Cinco decisões de produto aprovadas na rodada grill-me/grilling e registradas em ADR-10. Implementação não iniciada; fases 2–7 e publicação dependem das liberações combinadas.

## Entregas desta rodada

- [x] Incorporar decisões de produto nos requisitos e SDD, preservando histórico do ADR.
- [x] Definir consulta de horários por prestador e contexto de reagendamento.
- [x] Especificar permissões no servidor, provisionamento administrativo e transições de status.
- [x] Definir protocolo transacional para proteger reservas versus configurações/cadastros.
- [x] Escrever contratos HTTP completos em docs/api.md.
- [x] Escrever 27 critérios de aceite em docs/criterios-aceite.md (nenhum executado).
- [x] Reorganizar RoadMap em sete fases por entregas, preservando o roteiro anterior.
- [x] Concluir verificação documental e preparar a revisão para apresentação a Gabriel.

**Evidência em 2026-09-08:** `git diff --check` sem erros; conferência documental automatizada aprovada para 17 arquivos Markdown, 32 links locais, 14 RF, 10 RNF, 27 critérios de aceite e sete fases. Histórico original de ADR, KNOWLEDGE (fora do índice), PROGRESS e RoadMap preservado. Nenhum teste funcional executado: a aplicação ainda não existe.

## Próximo passo proposto

Fase 2 do RoadMap: base local executável, schema e CI. Não iniciar até Gabriel liberar a implementação após receber a revisão. Framework/armazenamento de JWT serão definidos antes da UI; fuso real, versões e credenciais serão configurados nas fases apropriadas.

## Estado real

Ainda não existem backend, frontend, migrations, testes executáveis ou pipeline. O PDF de requisitos é a versão anterior, explicitamente sinalizada no README e no Markdown vigente. PRD original continua externo, não revalidado nesta rodada.

---

## Histórico preservado — planejamento anterior à revisão de 2026-09-05

A divisão individual abaixo registra o combinado anterior; não organiza o roteiro vigente. O status “não iniciada” refere-se à implementação dos fundamentos, que continua pendente. A rodada atual é a revisão documental acima.

# PROGRESS.md — Rodada 1: Fundamentos (Etapas 0-2 do RoadMap)

**Status geral:** 🟡 **NÃO INICIADA** — SDD e RoadMap concluídos em 2026-08-29; nenhuma task desta rodada foi começada.

> **Se você está chegando agora:** ver "Onde o projeto está" no `CLAUDE.md`. O plano macro está no `RoadMap.md`; este arquivo só existe para rastrear o progresso da rodada ativa.

---

## Time e divisão de trabalho (combinado em 2026-09-01)

Baseado na trilha de paralelização do `RoadMap.md`. Ajustável a qualquer momento — se alguém quiser trocar de etapa (ex: por afinidade com SQL na Etapa 5), é só atualizar esta seção.

**Trilha A — Emmanuel (backend):**
Etapa 0 (setup) → Etapa 1 (entidades) → Etapa 3a (define o padrão Controller/Service/Repository) → Etapa 3b (CRUD repetido) → Etapa 5 (constraint de concorrência) → Etapa 6 (criação/cancelamento de agendamento)

**Trilha B — Gabriel (backend):**
Etapa 2 (autenticação JWT, assim que as entidades da Etapa 1 existirem) → Etapa 4 (cálculo de horários disponíveis, em paralelo com a Etapa 3b)

**Junção — Emmanuel + Gabriel:**
Etapa 7 (testes de integração) — dividem os cenários entre os dois.

**Marcela (frontend):**
Etapa 8 (decisão de framework, pode começar assim que a Etapa 2 definir o formato do JWT) → Etapa 9 (setup + auth) → Etapa 10 (CRUD) → Etapa 11 (tela de agendamento).

**Todos:**
Etapa 12 (deploy) e Etapa 13 (hardening/revisão final), no fim da rodada correspondente.

## Fluxo de Git combinado (2026-09-01)

`main` (produção) + `staging` (bancada de testes descartável, avisar no grupo antes de subir algo) + `feat/<nome>-<tarefa>` (uma branch por tarefa, curta duração). Sem branch protection paga — depende de disciplina + CI + review. Fluxo completo e o porquê de cada escolha: `padroes/git.md` e `ADR-08`.

---

## Etapa 0 — Setup do ambiente e infraestrutura
⚪ Pendente. Ver `RoadMap.md` para os entregáveis.

## Etapa 1 — Modelagem de entidades e primeira migration
⚪ Pendente.

## Etapa 2 — Autenticação (Identity + JWT)
⚪ Pendente.

---

**Ao concluir cada task:** marcar 🟢, anotar 1 linha de evidência (comando rodado + resultado) e commitar. Ao concluir a Etapa 2, arquivar esta rodada e abrir "Rodada 2" com as Etapas 3-7 (ver `padroes/documentos.md` — PROGRESS.md > ~300 linhas arquiva em `PROGRESS-archive.md`).
