# Rodada local de 01/10/2026

Atualização posterior à primeira rodada: exportação V1 e cancelamento futuro G1.1 preservados; M4.1 [prévia readonly de uma data](entrega-previa-fechamento-data.md) acrescentada sobre `3772ec9`, plano `7abab93`, 203 PostgreSQL/23 Chromium simulados/seis reais aprovados. Sem confirmação de fechamento, inferência real ou ação remota. [Relatório consolidado final](relatorio-consolidado-rodada-noturna-2026-10-01.md). Os gates seguintes são o registro histórico da primeira rodada.


Sucessor desta rodada: [retomada consolidada](retomada-rodada-noturna-2026-10-01.md), exportação e [G1.1](entrega-cancelamento-series.md) locais. Gates finais 30/186 .NET, oito frontend, 17 Chromium simulados, quatro UI/API/PostgreSQL reais e três avaliador sintético aprovados. Inferência real/publicação/programa continuam abertos. Resultados abaixo preservam sua versão histórica.


Continuidade posterior verificada: os commits e TRXs deste fechamento foram conferidos; exportação pessoal e jornada UI/API/PostgreSQL reais foram concluídas na [retomada](retomada-rodada-noturna-2026-10-01.md). Os resultados e limites abaixo pertencem à primeira rodada, não substituem o relatório atual nem comprovam inferência real.

Base: `main 78891ef1f54d823bb0292a0c234d82f33d574742`. Checkout isolado: `C:\Users\Gabriel Cartaxo\Documents\Codex\2026-09-30\task\app-agendamentos-noite`. Branch: `feat/gabriel-rodada-noturna`. Commits locais: plano `9e1e340`, duplicidades `56e76c1`, assistente `e506eb3`; a documentação final entra em commit próprio, identificável no log da branch. Subtarefas e revisão foram configuradas explicitamente com `gpt-6.1-sol`, reasoning `high`. A autorização desta rodada cobre código, testes, documentação e commits locais; nenhum push, PR, merge, deploy, migração de produção ou mensagem externa. [Rascunho de PR, somente arquivo local](rascunho-pr-rodada-noturna-2026-10-01.md).

## Resultado concreto

- [Plano completo](../planejamento/plano-rodada-noturna-2026-10-01.md), dependências e critérios de todos os recortes aprovados, sem promessa de finalizar todo o programa em uma noite.
- [Matriz acadêmica](../qualidade/matriz-entrega-academica-v2.md): requisitos RF/RNF e F01–F18, conceitos interdisciplinares propostos, artefatos, testes e lacunas. [Roteiro](../qualidade/roteiro-demo-academica-v2.md): dados sintéticos, cenários e defesa. O coordenador já leu o guia acadêmico: funcionalidade prometida, interdisciplinaridade, IA real, documentação/evidências e demonstração/defesa são critérios confirmados. Prazo final exato não informado; deploy público não é exigência confirmada. O guia não bloqueia o desenvolvimento independente.
- [Duplicidades visíveis](entrega-alerta-duplicidades-visiveis.md): aviso acessível por contato coincidente; cadastro continua permitido. Não há reconciliação persistente ou unificação automática.
- [Assistente de agenda](entrega-assistente-agenda-local.md): API/UI, projeções mínimas autorizadas, cálculo determinístico de lacunas e adaptador para modelo real local. O modelo só organiza fatos por referência; nenhum texto livre é publicado ou atendimento escrito. A utilidade desse papel limitado precisa de avaliação humana, além da chamada real.

## Ambiente e evidência

SDK portátil oficial `10.0.400`, Node portátil oficial `22.23.3`, PostgreSQL `18.6` em Testcontainers, Chromium do lockfile. Toolchains, caches e logs ficam em `task/toolchain` e `task/evidence`, fora deste repositório. Versões/checksums oficiais foram conferidos; dependências restauradas em modo locked, sem alterar versões do projeto. Não foram lidos `.env`, credenciais ou dados reais.

Baseline anterior às alterações: build Release com zero avisos/erros, 11 unitários e 150 integrações aprovados. Os artefatos são `../evidence/baseline-unit.trx` e `../evidence/baseline-integration.trx` em relação à raiz do checkout. Os gates completos da branch estão registrados abaixo.

Revisão independente identificou resultado de IA após revogação da sessão durante inferência. A correção mantém os middlewares existentes e revalida a credencial original em ambos os snapshots; a segunda revisão confirmou o fechamento por leitura estática. Testes comprovaram cookie/bearer revogados/expirados e JWT sem sessão expirado durante inferência.

| Gate executado pelo coordenador | Resultado e artefato |
| --- | --- |
| `dotnet build Agendamentos.slnx -c Release --no-restore` | Aprovado, zero avisos/erros. |
| `dotnet format Agendamentos.slnx --verify-no-changes --no-restore` | Exit 0; `../evidence/final-format.log`. |
| Unitários completos, Release `--no-build` | **30/30**, zero falhas/ignorados; `../evidence/final-unit.trx`. |
| Integrações completas, Release `--no-build` | **161/161**, zero falhas/ignorados, 1m46s; `../evidence/final-integration.trx`. HTTP real da API com PostgreSQL descartável, inclusive concorrência e credenciais. O modelo é um test double. |
| Drift EF | Assertions `Database.HasPendingModelChanges()` em `SchemaTests` aprovadas na suíte; nenhuma entidade/migration alterada. Não foi executado o comando CLI EF nesta rodada. |
| `dotnet publish backend/Agendamentos.Api -c Release --no-restore --no-build -o work/qa/publish-noturno` | Pacote local produzido; não foi publicado em servidor. |
| Frontend `npm test`, `npm run build`, `npm run format:check` | **8/8** testes, TypeScript/Vite e Prettier aprovados. |
| `npm run test:mock` | **8/8** Chromium, um worker/zero retries, 19,1s; API simulada, sem acesso a ambientes reais. Capturas sintéticas em `work/qa/customer-duplicates-mocked/`. |
| `node --check scripts/evaluate-agenda-ai.mjs`; `node --test scripts/tests/evaluate-agenda-ai.test.mjs` | Sintaxe aprovada e **3/3** testes, inclusive oito casos via HTTP local simulado, sanitização e ausência de token no artefato. Não é avaliação de um modelo. |

Os comandos usaram os executáveis portáteis em `task/toolchain`, `DOTNET_CLI_HOME`/`NUGET_PACKAGES` isolados e browsers em `task/toolchain/playwright`. A nova UI não foi exercitada com API real por navegador nesta rodada; o bootstrap histórico usa Python, ausente neste Windows. Backend HTTP/PostgreSQL e frontend com respostas simuladas têm evidências separadas, sem declarar essa jornada combinada. Não foram repetidos os 14 testes históricos de navegador ligados à API real.

Finais de linha CRLF do clone causaram falhas iniciais dos formatters. Somente arquivos rastreados abrangidos pelos formatters foram normalizados; a comparação Git deve mostrar apenas mudanças de conteúdo do recorte. Não foram alteradas configurações Git ou regras do formatter. A primeira restauração do SDK emitiu “Installed an ASP.NET Core HTTPS development certificate.” Nenhum comando de trust foi executado; o certificado não foi removido porque não foi identificado isoladamente. As execuções posteriores desabilitaram sua geração por variável somente do processo.

## Pendências reais e continuidade

Ollama não foi encontrado nas localizações usuais verificadas; `127.0.0.1:11434` recusou conexão. Não há inferência real, avaliação do modelo, capacidade/licença/digest verificados ou aceite AV2. Não foi instalado runtime/modelo. A interface e o transporte podem ser testados com doubles, mas isso não comprova IA real.

Permanecem no plano: duplicidade persistente/unificação, edição de série atual e próximas, ausência/fechamento, termos financeiros, recebimentos/despesas/acertos, planos e assinatura, exportação/administração/transferência/retenção e comunicação externa. Preços/provedor de cobrança e política de retenção exigem decisões próprias. Escala e saída continuam integradas na main, com publicação pendente; a produção não foi consultada nesta rodada. UX/wireframes e escopo acadêmico final serão revisados com Gabriel.

Próxima prova prioritária: preparar runtime/modelo local autorizado e API/banco QA sintéticos, executar o avaliador da nova API, comparar fatos e banco antes/depois, medir latência e utilidade, ensaiar os cenários acadêmicos. O código fica desabilitado por padrão até essa prova. O avaliador e seus limites estão no relatório do assistente; um resultado de transporte simulado nunca fecha essa pendência.

Reversão local: commits separados de planejamento, duplicidades e IA permitem revisar/remover cada recorte na branch. Sem migration nova, não há rollback de banco associado. Nada foi publicado remotamente.
