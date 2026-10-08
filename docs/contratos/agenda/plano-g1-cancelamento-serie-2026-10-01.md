# Plano e contrato G1.1 — cancelamento de série

Execução concluída e verificada **somente localmente**: [entrega e critérios executados](../../evidencias/entrega-cancelamento-series.md), [relatório](../../evidencias/retomada-rodada-noturna-2026-10-01.md). Plano original commitado em `0270fcf` antes do código. G1 restante segue aberto; nenhum novo aceite de produto presumido.


Base local: `a9a3f57`; código anterior `99d0a4e`, branch `feat/gabriel-rodada-noturna`. Regras v2 §§8.1/10/10.1 aprovam prévia de “este e próximos”, cancelamento pela equipe e aceite do cliente para um novo horário/profissional. Revisão de reconhecimento confirmou que este recorte pode avançar sem decisão nova. Somente código, testes, docs e commits locais.

## Escopo e aceite

1. Âncora precisa pertencer ao titular/contexto, ter série e estar futura e `Agendado`. A equipe solicita prévia sem escrita.
2. Selecionar todas as ocorrências `Agendado` da mesma série/contexto com início atual igual ou posterior à âncora e estritamente futuro. Ordenar pelo início atual/ID; conservar `SeriesIndex`, passado e estados finais. A prévia enumera datas, horários, cliente, serviço/snapshot, profissional/espaço quando empresarial e quantidade de propostas pendentes que serão invalidadas.
3. Particular exige dono. Empresa usa as permissões de cancelamento existentes, inclusive profissional ativo para si e `AgendaGerir` para qualquer profissional. Se uma ocorrência futura foi transferida a colega sem essa permissão, recusar lote inteiro antes de expor os dados; não filtrar silenciosamente.
4. Confirmar exige fingerprint SHA-256 do conjunto/dados exibidos e afetados. Reconsulta serializável compara o conjunto e o relógio. Mudança desde a prévia ou corrida retorna 409 e exige nova conferência; não salvar parte nem repetir escrita automaticamente.
5. Reutilizar cancelamento individual dentro da mesma transação: liberação da cota/horário, auditoria por atendimento, invalidação de propostas, interrupção de lembretes/avisos antigos, aviso de cancelamento e atualização da confirmação agregada da série. Nenhum e-mail externo.
6. UI reutiliza controles/tokens existentes, exibe prévia completa e quantidade, exige confirmação, descarta consulta antiga em navegação e mantém erro recuperável. Resultado incerto exige conferir a agenda; não reenviar automaticamente.

## Contrato HTTP

Nas bases `/api/v2/particular/agendamentos` e `/api/v2/empresas/{companyId}/agendamentos`: `GET /{id}/serie/cancelamento/previa` e `POST /{id}/serie/cancelamento` com `{fingerprint}`. Prévia `{anchorId,seriesId,timeZoneId,fingerprint,occurrences}`; cada ocorrência contém ID, índice original, cliente/serviço, preço/duração, data/início/fim, profissional/espaço opcionais e número de propostas pendentes. Confirmação retorna `{cancelledIds}`. 400 para payload inválido, 404 para recurso/acesso indisponível, 409 para âncora inválida, conjunto alterado, permissões incompletas ou corrida.

## Sequência e prova

- Baseline já executada na mesma árvore de aplicação: 30 unitários, 173 integrações PostgreSQL, 8 testes frontend, 12 jornadas mockadas e 2 jornadas API reais; `a9a3f57` só alterou documentação.
- Implementar serviço/controladores, projeção de série na agenda unificada e componente de prévia/confirmar, sem entidade ou migration nova. Reusar helpers de permissão/conflito e serviços individuais existentes.
- Testes HTTP/PostgreSQL: passado/terminais/cota/fila/auditoria; ordem temporal alterada; isolamento/transferência/revogação; fingerprint obsoleto; relógio; concorrência de lotes e aceite de proposta; rollback de efeitos já salvos na transação.
- Testes Chromium: prévia e confirmação desktop/celular, erro/reconferência, navegação tardia e resultado incerto; pelo menos uma jornada com API/PostgreSQL reais. Mocks não comprovam banco ou IA.
- Gate local: build, format/analisadores, unitários, integrações/schema, publish local, frontend e revisão independente do diff. Reconciliar docs/vault e commitar só localmente.

## Roadmap e limites

G1.1 não fecha G1: alteração/reproposta de horário de “este e próximos” e demais frequências/quantidade permanecem no programa. G2 unificação precisa contrato de sobrevivência de IDs, associações e campos/concorrência; M3 ausência precisa condição/fluxo de aprovação; M4 fechamento precisa bloqueio/reabertura e pendências/avisos por impossibilidade. Essas dependências não são resolvidas por cancelar uma série.

IA real continua ausente e exige runtime/modelo/avaliação aprovados. Preços/provedor, retenção, revisão humana de UX/escopo acadêmico e produção permanecem próprios gates. Sem push/PR/merge/deploy/migração de produção/custos/credenciais/ACL/ownership/mensagens externas. O guia acadêmico mantém escopo prometido, interdisciplinaridade, IA real, docs/testes/demo/defesa; prazo exato e deploy público não foram exigidos.
