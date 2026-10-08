# Cancelamento das próximas ocorrências — G1.1

Versão local verificada de código/testes: **`45a0d16`**. Plano anterior `0270fcf`; reconciliação posterior só documental, sem mudança da árvore da aplicação testada.

Implementado e verificado localmente em 01/10/2026, na branch `feat/gabriel-rodada-noturna`, após o plano `0270fcf`, sobre `a9a3f57`. Sem integração, publicação, migration ou inferência real. A versão final está no [relatório consolidado](retomada-rodada-noturna-2026-10-01.md). [Plano anterior ao código](../contratos/agenda/plano-g1-cancelamento-serie-2026-10-01.md).

## Resultado e contrato

No calendário particular e empresarial, uma ocorrência futura agendada de uma série oferece **Cancelar este e os próximos**. A prévia lista todos os atendimentos afetados: data/horário no fuso da agenda, cliente, profissional/espaço, serviço, preço/duração combinados e propostas pendentes. Voltar e consultar não gravam; somente a confirmação explícita cancela.

A seleção usa o horário atual, não o índice histórico: inclui a escolhida e as posteriores ainda agendadas e futuras no mesmo contexto. Preserva anteriores, passados e estados terminais, IDs/índices e histórico. O link individual do cliente continua cancelando somente sua ocorrência. Catálogo inativo não impede cancelar compromissos existentes.

Permissão é verificada por ocorrência. Transferência para outro profissional sem gestão autorizada recusa todo o lote antes de mostrar detalhes; nenhuma filtragem silenciosa ou operação parcial. Bases `/api/v2/particular/agendamentos` e `/api/v2/empresas/{companyId}/agendamentos`:

- `GET /{id}/serie/cancelamento/previa`: snapshot `RepeatableRead`; retorna `anchorId`, `seriesId`, `timeZoneId`, `fingerprint` e `occurrences`.
- `POST /{id}/serie/cancelamento`: recebe `{fingerprint}`; retorna `{cancelledIds}`. A fingerprint não é credencial nem substitui autorização.
- A confirmação reconsulta todo o conjunto/permissões/relógio em `Serializable`. SHA-256 cobre contexto/ator/âncora, fatos exibidos e propostas pendentes (ID, destino, validade e horário), em ordem estável. Mudança relevante exige nova prévia, mesmo mantendo os IDs.
- Os serviços individuais compartilham o `AppDbContext` e a transação externa: cancelamento/prazo, auditoria, propostas, liberação de horários/cota, interrupção de avisos anteriores e atualização da confirmação agregada. Falha posterior ou no commit desfaz todas as escritas.
- `400`: fingerprint inválida; `404`: âncora/contexto indisponível ou sem acesso; `409 SERIE_ALTERADA`: âncora iniciada/terminal/sem série, prévia obsoleta ou lote sem autorização completa. Serialização/deadlock: `409 CONCORRENCIA_REPETIR`. Sem cache ou retry automático de escrita.

Navegação, troca de contexto/sessão e logout descartam prévias/respostas antigas. Após 409, confirmar exige nova consulta. Resultado de escrita desconhecido bloqueia outra tentativa e orienta conferir o calendário. Avisos permanecem na caixa local, sem envio externo.

## Evidências executadas

Release zero erros/avisos, `dotnet format --verify-no-changes --no-restore`, publish **local**, TypeScript/Vite/Prettier aprovados. `SchemaTests` comprova modelo EF sem drift; nenhuma entidade, constraint ou migration alterada.

| Verificação | Resultado | Evidência |
| --- | --- | --- |
| Unitários .NET | 30/30, zero ignorados | `work/evidence/g1-unit.trx` |
| HTTP/PostgreSQL completo | 186/186, zero ignorados, 1m57s | `work/evidence/g1-integration.trx`, `.log` |
| Novos casos de séries | 13, incluídos nos 186 | `SeriesCancellationTests.cs` |
| Frontend Node | 8/8 | `npm test` |
| Chromium/API simulada | 17/17, sem retries | `work/evidence/g1-mocked-final.log` |
| Chromium/API e PostgreSQL reais | 4/4, sem retries, desktop 1440px/celular 390px | `work/evidence/g1-real-final-results.json`, `.log` |
| Avaliador de IA/HTTP sintético | 3/3 | `node --test scripts/tests/evaluate-agenda-ai.test.mjs`; sem inferência |

Os 13 casos novos cobrem histórico, snapshots, fila/proposta interrompida, cota saturada em 30, ordem após remarcação, isolamento, mudanças de preço/horário/status/proposta, transferência sem permissão, revogação de gestão, relógio avançado, dois lotes concorrentes, aceite do cliente concorrente e rollback após a primeira escrita.

Os cinco novos cenários simulados cobrem prévia/voltar/confirmar em duas larguras, 409, resultado incerto e resposta tardia. As duas jornadas reais novas criam três ocorrências por HTTP, abrem a segunda na UI, cancelam segunda/terceira e conferem por API que a primeira permanece agendada. Não interceptam respostas. As outras duas repetem duplicidade, agendamento com IA desligada, catálogo inativo e exportação. Capturas inspecionadas; ajuste final dá largura completa à prévia, sem rolagem horizontal.

Sessões descartáveis `g1-real-20261001` e `g1-real-final-20261001` encerradas por seu stop; capturas em `work/qa/g1-real-final-20261001/captures/`. Revisão independente somente leitura com `gpt-6.1-sol/high` corrigiu `ErrorBox` e confirmou ausência de bloqueadores. Não houve CI remoto, revisão humana ou aparelho físico.

## Limites e sequência

**G1 está parcial:** edição em lote, frequência e geração/aceite de propostas futuras continuam aprovados e pendentes. As 14 jornadas legadas e backup/restauração Python não foram repetidos: sem schema novo, e algumas jornadas antigas dependem de `postgres.env`, ausente por desenho neste QA.

Comparação dos candidatos: G2 unificação tem regra geral, mas falta contrato de identidade sobrevivente, resolução de campos/referências e concorrência; M3 ausência depende das condições financeiras/aceite sem fluxo definido; M4 fechamento tem regras gerais aprovadas, porém exige plano maior de data, bloqueio de novas reservas, cancelamento de todas, pendências urgentes e reabertura. M4 não foi considerado bloqueado por decisão inexistente.

IA real requer runtime/modelo e avaliação autorizados, sem instalação executada. Preços/provedor, retenção, UX e revisão acadêmica continuam pendentes. Sem ações remotas, produção, gastos, novas credenciais, mudanças de segurança/permissões ou mensagens externas.
