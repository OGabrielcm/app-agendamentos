# Retomada cloud — 02/10/2026

Checkpoint remoto `OGabrielcm/app-agendamentos`, `main 66df67800f77b01aea346afc52fde91579dac988`, conferido por `git ls-remote`. A árvore estava limpa. Branch da rodada: `feat/gabriel-roadmap-continuation`. O histórico comprova integração da PR #35; a consulta independente à PR/CI via API GitHub foi bloqueada pelo proxy. CI pós-merge aprovado é informação do pedido, ainda não reconsultada. Não há comprovação nova da versão publicada.

Checkpoint posterior: acesso à API recuperado, PR #35 merged e [CI pós-merge da main](https://github.com/OGabrielcm/app-agendamentos/actions/runs/36929350671) aprovados confirmados independentemente; main continua em `66df678`. [PR #36 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/36) aberta para esta branch; resultado do CI, implementação e limites na [entrega final](../../evidencias/entrega-retomada-cloud-2026-10-02.md). O diagnóstico acima e a matriz abaixo preservam o início da rodada.

Autorização desta rodada: implementar, testar, documentar, atualizar vault, commitar em inglês, enviar branch própria e preparar PR. Sem merge, publicação, migrations de produção, custo, modelo baixado, credenciais ou permissões alteradas. A autorização atual prevalece sobre registros históricos de merge autônomo.

## Matriz inicial

| Recorte                                                        | Implementado                            | Integrado              | Publicado/verificado                                       | Evidência e pendência                                                           |
| -------------------------------------------------------------- | --------------------------------------- | ---------------------- | ---------------------------------------------------------- | ------------------------------------------------------------------------------- |
| Base contextual, convites, comunicação e propostas individuais | Sim                                     | Sim                    | Entregas históricas até 29/09; versão atual não verificada | Relatórios existentes; comunicação externa ainda aberta                         |
| Escala/saída                                                   | Sim                                     | Sim                    | Não comprovado                                             | ADR-47 e checkpoint operacional; publicação separada                            |
| G1                                                             | Criação de séries e cancelamento futuro | PR #35                 | Não comprovado                                             | Cancelamento não será reimplementado; propostas futuras nesta rodada            |
| G2                                                             | Alerta entre clientes visíveis          | PR #35                 | Não comprovado                                             | Pendências persistentes e unificação abertas                                    |
| M3                                                             | Regras gerais                           | Sem fluxo implementado | Não                                                        | Condição/aprovação do acordo exige contrato                                     |
| M4                                                             | Prévia somente leitura                  | PR #35                 | Não comprovado                                             | Iniciados, remarcação após cancelamento, pendências e destinos precisam decisão |
| IA                                                             | API/UI/Ollama/avaliador                 | PR #35                 | Inferência real não comprovada                             | Utilidade, execução e etapa empresarial abertas; desabilitada                   |
| Exportação, auditoria e demo Alfa/Beta                         | Sim, nos limites descritos              | PR #35                 | Não comprovado                                             | Privacidade integral, financeiro e aceite humano continuam abertos              |

As contagens históricas de 30 unitários/222 PostgreSQL/oito jornadas reais não são resultados desta cloud. O setup anterior verificou builds, 30 unitários, oito Node, três avaliador e 31 Chromium simulados. O acesso ao mirror de containers agora funciona; a baseline PostgreSQL posteriormente passou em 222/222 testes reais. Fontes oficiais de hospedagem e API GitHub estavam inicialmente bloqueadas; requisitos de domínios foram salvos no draft sem alegar aplicação runtime.

## Contrato G1.2

Resultado: a equipe revisa cada ocorrência futura de “este e próximos”, escolhe manter ou propor outra data/hora e cria todas as propostas selecionadas em uma transação. Cada cliente decide cada ocorrência pelo link já existente. Criar propostas não muda atendimentos, cotas, snapshots ou índices. Sem aceite de série presumido e sem deslocamento automático.

- Mesma seleção temporal/contextual de G1.1: âncora de série `Agendado`, estritamente futura, demais `Agendado` da mesma série/contexto a partir do início atual da âncora. Autorizar todo o conjunto antes de expor dados; não omitir ocorrência transferida inacessível.
- Preservar cliente, serviço, preço, duração, profissional, espaço, IDs e índices. “Somente este” usa a proposta individual existente. Transferências e mudança de catálogo não fazem parte do lote.
- Bases particular/empresarial: `GET /{id}/serie/propostas/ocorrencias`, `POST /{id}/serie/propostas/previa` e `POST /{id}/serie/propostas`.
- GET retorna o snapshot de G1.1 (`anchorId`, `seriesId`, `timeZoneId`, `fingerprint`, `occurrences`). POST prévia recebe `{occurrences:[{bookingId,action:"keep"|"propose",date?,startTime?}]}` cobrindo exatamente todo o conjunto, sem IDs duplicados. Limite técnico 120. Pelo menos uma proposta explícita.
- Prévia retorna `{anchorId,seriesId,timeZoneId,fingerprint,occurrences,canCreate}`. Cada linha inclui `original` (snapshot G1.1), `action`, `proposedDate`, `proposedStartTime`, `proposedEndTime`, `expiresAtUtc`, `problemCode`, `problem`. Campos de alternativa nulos ao manter ou quando inválidos. Exibir todos os problemas sem escrita.
- Confirmação recebe a mesma lista e `fingerprint` da prévia. Fingerprint vincula ator/contexto/conjunto e escolhas, preservando proteção contra alteração de catálogo, reservas, propostas e tempo. Reconsulta e revalidação serializável antes da escrita; dados alterados ou corrida exigem nova prévia. Retorno `{proposals:[BookingChangeProposalDto],keptIds:[Guid]}`.
- Reservas originais continuam bloqueando as alternativas de outras ocorrências. Propostas selecionadas não podem colidir entre si. Proposta vigente já existente exige resolução explícita, sem revogação silenciosa. Prazo individual preserva `min(24h,original,alternativa)`. Não vincular fingerprint ao instante variável de agora de modo que toda confirmação falhe; revalidar prazos separadamente.
- Falha em qualquer linha ou no meio da persistência reverte lote, avisos e auditoria. Aceite, recusa, expiração e revogação seguem os contratos individuais e revalidam disponibilidade/cota/vínculo. Nenhum e-mail externo enviado.

## Responsáveis e verificação

| Frente                     | Arquivos permitidos                                                                                                                                   | Conclusão observável                                                                           |
| -------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------- |
| Backend GPT-6.1 Sol/Ultra  | BookingChangeProposalService, novo SeriesProposalService e novos testes SeriesProposalTests                                                           | DTO/API internos, validação pura da prévia, transação única e provas PostgreSQL                |
| Frontend GPT-6.1 Sol/Ultra | Novo SeriesProposalControl e specs dedicados mocked/real                                                                                              | Lista completa desktop/celular, decisão explícita, confirmação, resposta tardia e erro incerto |
| Pesquisa GPT-6.1 Sol/Ultra | Documento novo dedicado de hospedagem/IA após atribuição                                                                                              | Fontes oficiais ou bloqueio explicitado, compatibilidade e recomendação sem decisão presumida  |
| Coordenador                | Controllers, Program, integração da página, alteração mínima no acesso interno à leitura de G1.1, documentos centrais/estado/vault, commits/branch/PR | Diff integrado, revisão independente e resultados verificáveis                                 |

Não editar arquivo de outra frente. Backend/frontend passam a implementar somente após este contrato. Testes e serviços finais coordenados com dados sintéticos isolados. Sem schema/dependência de produção nova. Revisão de autorização/concorrência por agente diferente do implementador. Builds, formatters, unitários, PostgreSQL real, drift, publish local, testes UI reais e simulados; organizar TRXs e evidências em `work/qa`. Os demais recortes avançam somente se seus contratos tiverem regras suficientes; decisões indispensáveis são consolidadas ao final.

## Resultado posterior

G1.2 implementado/testado na branch, com transações de cancelamento ampliadas nos três serviços após disputa reproduzida. G2.1 avançou depois de seu [contrato próprio](plano-g2-pendencias-clientes-2026-10-02.md); o schema novo pertence a G2, preservando G1 sem migration. [Matriz, evidências e decisões atuais](../../evidencias/entrega-retomada-cloud-2026-10-02.md). Sem merge/publicação; estados iniciais acima preservam a sequência e não substituem o relatório final.
