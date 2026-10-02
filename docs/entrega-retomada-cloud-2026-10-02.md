# Continuidade cloud — entrega de 02/10/2026

Branch `feat/gabriel-roadmap-continuation`, sobre `main 66df67800f77b01aea346afc52fde91579dac988`, confirmado pelo remoto antes do código. Planos prévios: `d27c9ce` [G1.2](plano-retomada-cloud-2026-10-02.md) e `8f4c54c` [G2.1](plano-g2-pendencias-clientes-2026-10-02.md). A PR #35 está integrada nesse main pelo histórico Git; CI pós-merge aprovado foi informado por Gabriel, sem nova consulta independente por causa do bloqueio da API. Publicação do checkpoint atual não está comprovada.

Implementação/testes/documentação/commits/push em branch própria e PR revisável autorizados. Merge, publicação, migrations de produção, serviços pagos, download de modelo e alteração de credenciais/permissões existentes continuam fora da rodada. Subagentes de implementação/revisão usaram GPT-6.1 Sol com reasoning Ultra; esse uso não comprova inferência da IA do aplicativo.

## Commits

- `c0c055b`: cancelamentos serializáveis.
- `ded5d50`: G1.2 propostas futuras por ocorrência.
- `cbed820`: G2.1, schema/exportação 2 e provas de schema.
- `fa55b8c`: QA/cache/restart e massa de restauração com revisões.

## Funcionalidades e preservação dos dados

- G1.2: escolher explicitamente manter/propor por ocorrência futura, prévia sem escrita, confirmação atômica do lote e aceite individual pelo link existente. IDs, série/índices, snapshots e horários originais permanecem até aceite de cada cliente. Escolhas alteradas invalidam prévia; conjunto ou fatos alterados exigem revisão. Resultado incerto é conferido por leitura de todos os IDs conhecidos, inclusive quando a âncora deixa de aceitar novo lote; não reenviar automaticamente.
- Correção associada: disputa real entre lote e cancelamento individual podia deixar proposta pendente para atendimento cancelado. Cancelamentos particular, empresarial e pelo link agora abrangem leituras, invalidação, avisos e gravação em uma transação serializável; G1.1 reutiliza sua transação externa. Resultado e regras dos cancelamentos não mudam.
- G2.1: cadastrar/editar contatos coincidentes registra par único no mesmo contexto, incluindo inativos. Cadastro urgente continua permitido; profissional sem ClientesGerir não recebe informação sobre clientes ocultos. Titular/gestor consulta páginas de 50 pendências/histórico e confirma explicitamente pessoas diferentes com fingerprint revalidado. Contatos corrigidos não apagam histórico nem reabrem decisão automaticamente. Clientes, reservas, propostas, links e preços permanecem.
- Exportação pessoal: formato 2 acrescenta `customerReviews` próprios, com DTO explícito, validação das duas referências, limites de coleção/bytes e credencial revalidada depois da serialização. Não inclui empresa, dados de outro titular, autores das revisões ou segredos.

G2.1 acrescenta somente a tabela `RevisoesClientesSemelhantes`, quatro checks, dois índices únicos de pares por contexto e seis FKs Restrict; migration `20261002143730_AddCustomerDuplicateReviews`. Down recusa apagar decisões. Aplicação nesta rodada somente em bancos sintéticos, sem migration de produção. Não há dependência de produção nova, mudança de lockfiles, backfill, unificação nem exclusão/transferência de cadastro.

## Matriz atual

“Integrado” nesta tabela significa integrado à main; composição local na branch é indicada separadamente. Nenhuma evidência local comprova publicação ou aceite humano.

| Recorte                                                    | Implementado                        | Integrado à main                    | Publicado/verificado                                      | Evidência e próxima lacuna                                                                                                        |
| ---------------------------------------------------------- | ----------------------------------- | ----------------------------------- | --------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------- |
| Base contextual, comunicação local e propostas individuais | Sim                                 | Sim                                 | Publicações históricas; checkpoint atual não identificado | Baseline cloud 222/222 PostgreSQL; e-mail externo continua pendente.                                                              |
| Escala e saída                                             | Sim                                 | Sim                                 | Não comprovado                                            | ADR-47 e testes existentes; publicar exige decisão de hospedagem.                                                                 |
| G1 criação/cancelamento futuro                             | Sim                                 | PR #35                              | Não comprovado                                            | Reutilizado, com regressões de cancelamento.                                                                                      |
| G1.2 propostas futuras em lote                             | Sim, composição local               | Não, nesta branch                   | Não                                                       | Aceite por ocorrência e recuperação incerta; transferência coletiva/mudança de catálogo não fazem parte do lote.                  |
| G2 aviso visível                                           | Sim                                 | PR #35                              | Não comprovado                                            | Reutilizado no cadastro urgente.                                                                                                  |
| G2.1 revisões duráveis/pessoas diferentes                  | Sim, composição local               | Não, nesta branch                   | Não                                                       | Detecção transacional, decisão explícita e histórico; unificação, backfill e reabertura permanecem próprios recortes.             |
| M3 ausências                                               | Regras gerais, fluxo ausente        | Não                                 | Não                                                       | Representar condições do acordo e aprovação; bloquear novas reservas sem suspender aluguel automaticamente.                       |
| M4 fechamento de data                                      | Prévia somente leitura              | PR #35                              | Não comprovado                                            | Escrita/resolução/reabertura dependem dos contratos abaixo.                                                                       |
| Exportação pessoal/auditoria/demo Alfa/Beta                | Base existente e exportação 2 local | Base PR #35; formato 2 nesta branch | Não comprovado                                            | Exportação empresarial/financeira, retenção e privacidade integral continuam abertas.                                             |
| IA da agenda                                               | API/UI/adaptador/avaliador          | PR #35                              | Inferência real não comprovada                            | Desligada; utilidade, licença/capacidade/latência e execução precisam avaliação.                                                  |
| Financeiro/planos                                          | Recortes futuros                    | Não                                 | Não                                                       | Lançamentos manuais/acordos e direitos de plano exigem contratos próprios; preço/cobrança/provedor externos não foram presumidos. |

## Verificações desta cloud

Validação final concluída na cloud, sobre o código aplicativo `cbed820` e QA `fa55b8c`, sem falhas nas suítes selecionadas abaixo. As alterações posteriores são documentais. CI remoto/publicação/aceite humano continuam separados.

| Verificação                        | Resultado observado                                                                                                           | Evidência local                                                                                                                                             |
| ---------------------------------- | ----------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Suíte PostgreSQL completa final    | 267/267 aprovados, zero falhas/ignorados, 6 min 5 s                                                                           | `work/qa/cloud-final-integration-verified/_ccf1879cf3c6_2026-10-02_15_00_50_net10.0.trx`                                                                    |
| Baseline main 66df678              | 222/222 integrações, zero ignorados                                                                                           | `work/qa/continuation-baseline/*.trx`                                                                                                                       |
| G1.2 e disputa com cancelamentos   | 27/27 PostgreSQL e 22/22 regressões anteriores                                                                                | `work/qa/g1-series-proposals-cancellation-fixed`, `work/qa/g1-proposals-cancellation-regression`                                                            |
| G2.1 e contato concorrente         | 15/15 PostgreSQL; criação/decisão/correção concorrentes, autorização, paginação e estado durável                              | `work/qa/g2-focused-fixed-20261002/g2-customer-reviews.trx`                                                                                                 |
| Schema e reversões                 | 13/13 PostgreSQL; targets históricos, backfill e Down de G2 recusado sem alterar migrations                                   | `work/qa/schema-g2-final/*.trx`                                                                                                                             |
| Interface simulada                 | 67/67 Chromium, um worker, zero retries                                                                                       | `work/onboarding-results/mocked`; inclui 23 G1 e 13 G2.                                                                                                     |
| Interface com API/PostgreSQL reais | 6/6 Chromium em 1440/390 px; G1, G2 e continuidade/exportação                                                                 | `work/qa/cloud-final-real-verified/results.json` e `artifacts/*.png` recursivo. Código aplicativo `cbed820`, QA `fa55b8c`; bootstrap Python atual aprovado. |
| Node e avaliador sintético         | 8/8 frontend e 3/3 avaliador                                                                                                  | Não representam inferência de modelo real.                                                                                                                  |
| Formatters, modelo e publish local | .NET/frontend aprovados; EF sem drift; publish Release local aprovado                                                         | `work/cloud-publish`, sem implantação.                                                                                                                      |
| Exportação de formato 2            | 14/14 PostgreSQL; isolamento, histórico inativo e referência contaminada                                                      | `work/qa/g2-personal-export/*.trx`                                                                                                                          |
| Unitários                          | 30/30                                                                                                                         | `work/qa/cloud-final-unit/*.trx`                                                                                                                            |
| Backup/restauração atual           | Aprovado: 25 migrations, 27 tabelas, três exclusões e nove registros sintéticos, inventário/fingerprints idênticos            | `python3 -m unittest discover -s scripts/tests -v`; inclui Pending/Different, fases históricas e negativas de checksum/proteção ausente.                    |
| Build backend/frontend             | Release zero avisos/erros; TypeScript/Vite aprovados                                                                          | Comandos abaixo; sem publicação.                                                                                                                            |
| Revisões independentes             | Backend G1 e G2 revisados por outro implementador; problemas encontrados em testes/revisão são corrigidos antes do fechamento | G1 corrida de cancelamento/recuperação incerta; G2 colisão de nomes no fingerprint exposta pela jornada real.                                               |

A primeira passagem completa teve 264 aprovados e duas falhas nos fixtures históricos de schema; a preparação foi corrigida sem enfraquecer assertions, os 13 testes Schema passaram e a nova passagem completa aprovou 267/267. G2 inicialmente revelou colisão de nomes no tipo anônimo do fingerprint; corrigida e validada por 15 testes reais e jornadas UI. Duas falhas de bootstrap em passagens parciais simuladas não foram reproduzidas isoladamente; caches dos servidores Vite foram separados, sem afirmar causa comprovada. A suíte final de 67 passou sem retries. Os quatro testes da demo Alfa/Beta Windows foram ignorados porque este QA Python não possui manifesto `-Demo` e o ambiente não dispõe de PowerShell; não são aprovação desta cloud.

TRXs, JSONs e capturas ficam em `work/qa`/`work/onboarding-results`, ignorados pelo Git. Manifestos QA privados contêm credenciais sintéticas e não são anexados nem exibidos. Contagens históricas dos relatórios anteriores permanecem históricas. CI remoto do novo HEAD, validação em outros navegadores, acessibilidade ampla, inferência real, publicação e aceite humano continuam sem comprovação.

## Ambiente e reprodução

.NET SDK 10.0.400/runtime 10.0.11 e Node 22.23.3 em `/workspace/.cloud-setup/tools`; restores congelados. Docker/Compose funcionais. PostgreSQL oficial 18.6 e Ryuk 0.14.0 obtidos pelo mirror quando Docker Hub retornou 429; Ryuk preserva o digest do Testcontainers bloqueado no repositório. Chromium do sistema 151.0.7922.173 foi usado com wrappers locais ignorados porque o download Playwright estava bloqueado.

```bash
source /workspace/.cloud-setup/activate.sh
cd /workspace/app-agendamentos
dotnet build Agendamentos.slnx -c Release --no-restore
dotnet test Agendamentos.slnx -c Release --no-build --no-restore --logger trx --results-directory work/qa/cloud-final
dotnet format Agendamentos.slnx --verify-no-changes --no-restore
ConnectionStrings__Default='Host=localhost;Database=design;Username=design' dotnet ef migrations has-pending-model-changes --project backend/Agendamentos.Api --configuration Release --no-build
dotnet publish backend/Agendamentos.Api -c Release --no-build --no-restore -o work/cloud-publish
python3 -m unittest discover -s scripts/tests -v
cd frontend
npm run build
npm test
npm run format:check
node --test ../scripts/tests/evaluate-agenda-ai.test.mjs
npx playwright test --config ../work/cloud-setup/playwright.mock.config.ts
```

Para jornada real, criar sessão sintética nova com `python3 scripts/start-ui-qa.py --session <nome-local-unico>`, definir `QA_ENV_FILE` para seu manifesto privado, `QA_RESULTS_FILE` para destino em work/qa e `QA_OUTPUT_DIR` único por rodada para preservar capturas, depois executar Playwright com `../work/cloud-setup/playwright.real.config.ts`. Nunca imprimir senhas do manifesto, reutilizar estado incompatível ou tratar manifestos como prova de serviços vivos. Recompilar/reiniciar API após mudança de fonte; confirmar hash do assembly e readiness. Não presumir processo/volume retido no snapshot cloud.

O draft de onboarding foi salvo com confirmação de persistência (draft `cecfgdraft_6abfb58a3a1c8192a9efc6c749eb9eba`): instalação executada com sucesso, Compose/init SQL legível e startup atualizado sem bloqueio antigo de PostgreSQL. API local atual respondeu live/ready 200 Healthy. Guarda instalação/instruções de startup para revisão; salvar configuração não aplica política de rede, inicia processos ou publica o app. Compose usa cópia local legível do init SQL em `/workspace/.cloud-setup` por causa das permissões desta cloud; o checkout não foi chmodado. Os processos/containers das quatro sessões QA foram encerrados e os volumes anônimos sintéticos removidos após conferir identidade; evidências preservadas. O Compose de desenvolvimento foi parado conservando seu volume. API/UI próprias também foram encerradas. Parar somente processos/containers desta rodada com identidade conferida, mantendo evidências e o volume de desenvolvimento; nunca apagar volumes de outros projetos.

## Demonstração, decisões e sequência posterior

[Roteiro atualizado](roteiro-demo-academica-v2.md), com D15 série/aceite independente, D16 revisão sem unificação, D17 exportação 2 e D18 limites explícitos. A massa Alfa/Beta existente será reutilizada para contexto/papel/isolamento, IA desligada e aviso de teste. Automação não substitui aceite da apresentação.

1. Hospedagem: preservar o estado atual até confirmar plano/custo/recuperação. Railway contínua é a opção de menor transição se viável; alternativa prioritária é API Docker no Render e PostgreSQL externo compatível (Neon/Supabase condicionados a major, btree_gist e restauração). Hospedagem estática e runtime do modelo são componentes separados. [Comparação e transição/rollback](decisoes-hospedagem-ia-2026-10-02.md). As 14 fontes oficiais foram bloqueadas com 403; nenhum preço/limite gratuito atual foi verificado.
2. IA: manter o resumo da própria agenda/lacunas como finalidade provisória somente leitura e comparar com baseline determinística; manter desligada até integração real, isolamento, grounding, licença/digest, memória e latência medidos. [Avaliação preparada](roteiro-avaliacao-ia-leitura.md). Não baixado modelo nem executado consumo pago.
3. G2 unificação: aprovar sobrevivente, política de campos conflitantes, referências/associações, concorrência e rastreabilidade antes de implementação; coincidência de contato nunca autoriza merge. Recomendação: prévia de impacto e confirmação explícita, sem apagar histórico.
4. M3: definir onde as condições/aprovação de ausência são registradas no acordo. Recomendação: solicitação/decisão duráveis e bloqueio somente após condição satisfeita, atendimentos a resolver separados do aluguel.
5. M4: decidir atendimento iniciado, remarcação depois de cancelamento, conclusão com pendências urgentes e propostas entrando na data. Recomendação: fechamento impede novas reservas/aceites para a data, resolução explícita separada, reabertura não restaura cancelados; detalhes precisam decisão antes de escrita.

Depois: revisão/CI da branch; fechar contratos G2/M3/M4 e recortes financeiros/manuais próprios; avaliar IA real em ambiente escolhido; somente com autorização de publicação executar backup, ensaio da migration, publicação identificada por commit e smoke com versão/recuperação. O roadmap, produto e aceite acadêmico permanecem abertos.
