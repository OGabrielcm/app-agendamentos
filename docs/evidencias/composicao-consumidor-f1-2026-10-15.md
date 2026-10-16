# Composição do consumidor F1 com identidade — 15/10/2026

**Estado:** implementação composta em branch própria, sem integração/publicação. Fonte original [#59](https://github.com/OGabrielcm/app-agendamentos/pull/59) `6f0af8540e38d2a134edb30fee5ea3c6e02a000b`, base candidata [#78](https://github.com/OGabrielcm/app-agendamentos/pull/78) `6ff7d535e4ea448a259b54a93222998c6dfca643`, que contém a identidade #64 e os contratos #72–#75. Regras/contratos M2/F2 propostos não recebem implementação por extensão.

## Contrato e composição

O [contrato consumidor v1](../contratos/privacidade/contrato-consumidor-f1-inventario-2026-10-08.md) foi publicado e revisado antes da implementação original, conforme [registro #59](https://github.com/OGabrielcm/app-agendamentos/pull/59#issuecomment-6071227715). A cópia nesta árvore é byte a byte da fonte #59; o commit `cc38712` a compôs antes de aplicar a mudança de aplicação. O [produtor F1](../contratos/financeiro/contrato-f1-referencias-unificacao-privacidade-2026-10-08.md) preserva fatos históricos, FKs Restrict e limites de leitura.

`PrivacyInventoryService.cs` e `PrivacyInventoryPreview.tsx` são idênticos aos blobs originais #59. A aplicação acrescenta categoria `recebimentos_manuais_f1`, conta linhas por associação persistida à conta ou CompanyId exato e exibe somente quantidade/finalidade. OR dos papéis conta cada linha uma vez; ReceiverUserId equivale a ActorId pela CHECK existente. O caixa empresarial declarado por uma pessoa não se torna propriedade financeira pessoal dela. A prévia não retorna preço, moeda, nomes, modalidade ou IDs financeiros.

Mantidos RepeatableRead/READ ONLY, verificação de credencial e proprietário atual antes/depois, no-store em sucesso/erros, blockers e eligibility indeterminada. Presença/ausência de F1 não resolve dívida/saldo, retenção, exclusão, exportação financeira ou direitos de auditoria. Nenhuma migration, dependência de produção ou comentário novo no código.

O patch original foi aplicado em três vias somente aos quatro arquivos de aplicação/testes, preservando seeds Merged, participantes e helpers transacionais da identidade. O inventário continua schema 1; a exportação pessoal schema 3 permanece como testemunha de ausência de escrita no spec. As assertions originais não foram afrouxadas. Acrescentadas assertions explícitas das frases de F1 parcial e sem avaliar saldo, nas duas larguras/escopos, conforme a pendência relatada pelo próprio Dev.

## Verificação local proporcional

| Verificação | Resultado |
| --- | --- |
| SDK 10.0.400, restore locked, Release | Sucesso; zero erros e avisos. |
| dotnet format --verify-no-changes --no-restore | Sucesso. |
| PostgreSQL real, sete classes afetadas | 206 aprovados, zero falhas/skips: privacidade 33, exportação empresarial 70, F1 funcional 37/segurança 36, prévia de unificação 15, exportação pessoal 14, migration de identidade 1. |
| Baseline #78 exata | 28 testes de privacidade aprovados em cópia temporária, sem worktree/alteração da branch base. |
| Unitários | 30 aprovados. |
| EF migrations has-pending-model-changes | Sem drift. |
| Node 22.23.3 | Format, 26 testes e build Vite aprovados; avaliador HTTP sintético offline 3/3, sem inferência. |
| Chromium, API/PostgreSQL reais sintéticos | Spec de privacidade: cinco aprovados, zero falhas/skips/flaky/retries/notRun; desktop 1440px e celular 390px, conta/empresa/isolamento/permissões. |
| Documentação | 42 testes, 289 Markdown, zero defeitos correntes e 18 snapshots preservados. |

Comandos do recorte backend, após restore/build/format:

```sh
dotnet test backend/Agendamentos.IntegrationTests -c Release --no-build --filter 'FullyQualifiedName~PrivacyInventoryTests|FullyQualifiedName~CustomerIdentity|FullyQualifiedName~CustomerMerge|FullyQualifiedName~ManualBookingReceipt|FullyQualifiedName~PersonalDataExportTests|FullyQualifiedName~CompanyOperationalDataExportTests'
dotnet test backend/Agendamentos.UnitTests -c Release --no-build
dotnet ef migrations has-pending-model-changes --project backend/Agendamentos.Api --configuration Release --no-build
```

TRXs locais em `/workspace/outputs/privacy-f1-composition-tests/`, fora do Git. A suíte baseline de 28 é uma comparação, não deve ser somada aos 206. Os 33 testes de privacidade já estão incluídos nos 206.

O bootstrap existente criou sessão sintética exclusiva `orchestrator-f1-20261015`, com IA desligada, API/UI loopback e PostgreSQL 18.6 descartável. `run-ui-qa-tests.py` selecionou somente `privacy-inventory-real.spec.ts`, reiniciou a API identificada antes do arquivo, um worker/zero retries. Relatório privado em `work/qa/ui-real-isolated/20261015T135126Z-cc02b551/summary.json`; processos/contêiner/volume somente desta sessão foram encerrados após conferir identidade. Não executar QA global nem interpretar essa seleção como campanha global.

A execução inicial do avaliador sintético no sandbox não pôde abrir loopback (EPERM); repetida com acesso de rede permitido, passou 3/3. Não houve alteração de teste/asserção para esconder a falha nem IA real. A atualização arquitetural foi condensada para respeitar o budget documental existente, sem ampliá-lo.

## Revisão de código e segurança

Conferidos os predicados contra o contrato: somente FKs próprias na conta e CompanyId exato na empresa, contagem sem JOIN ou projeção de campos financeiros. Verificação do proprietário atual e revalidação de sessão/stamp seguem na mesma camada; nenhum grant ou histórico financeiro abre consulta empresarial. Testes cobrem revogação durante leitura, isolamento, snapshot concorrente e inventário de todas as tabelas antes/depois. Recebimentos/snapshots/produtores e regras de autorização são preservados. Não há achado aberto local; a revisão proporcional não substitui CI remoto da ponta final.

## Próximos gates

Executar CI completo no runner `gabriel-pc-linux/agendamentos-ci` quando o desktop estiver ligado. Compor main efetiva, revisar mudanças adicionais e integrar uma PR por vez com pós-merge. Fechar #59 como incorporada só depois da integração comprovada, preservando sua branch e autoria. #58/#60/#61/#63 continuam com seus fechamentos condicionados à integração documental #78.

A migração Railway #77 continua separada e não foi publicada em produção. Nenhuma ação nova nos providers, credenciais, dados reais ou chats externos foi executada nesta etapa. Parada explícita antes de IA real, e-mail externo e QA global continua não atingida. Síntese e ponta publicadas em [PROGRESS](../../PROGRESS.md).
