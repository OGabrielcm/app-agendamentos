# Relatório da manhã — 01/10/2026

**Retomada posterior autorizada com Docker aberto por Gabriel:** entrada `c79eac5`, mesmo código `2470624`, agora com **222 PostgreSQL, oito jornadas reais, backup/restauração e EF CLI sem drift aprovados**. [Resultados e limites atuais](validacao-retomada-docker-2026-10-01.md). Bloqueios e contadores abaixo conservam seu contexto histórico; não representam o estado final da retomada.

Atualização posterior a `e56630b`: [retomada para recuperar Docker](recuperacao-docker-2026-10-01.md). Modelo EF comparado via API existente, **sem alterações pendentes**; CLI permanece não restaurado para o script de backup. Motor não recuperado pelas tentativas normais, sem execução PostgreSQL/jornadas reais nova. Os resultados anteriores abaixo conservam seu contexto histórico.

## Resultado e commits

Somente a madrugada foi enviada ao GitHub, por autorização específica. Branch `feat/gabriel-rodada-noturna` em `emmanuelulb/app-agendamentos`: **3e0d22b961aaf51b63c9e7651e3273a5c0f19701**, confirmado por push normal, ls-remote e API; main remota **78891ef1f54d823bb0292a0c234d82f33d574742**. [Branch enviada](https://github.com/emmanuelulb/app-agendamentos/tree/feat/gabriel-rodada-noturna). Nenhum novo push depois desse SHA.

| Commit novo, somente local | Conteúdo |
| --- | --- |
| `18b150079b8a8ecf578f86e5c2a55c2543f02bf3` | Plano V1.2 antes do código. |
| `d53db835ddbcd04c5e5058b430aef7b1c2bcd644` | Correções de contexto profissional M4.1 e coleta/manifesto no CI. |
| `247062459acad03e31c386ac6f49bd07024158e8` | API/UI da auditoria empresarial, testes e documentos. |

Fechamento documental posterior não altera a aplicação em `2470624`. Sem PR, merge, deploy, produção, custos, novas credenciais, mensagens externas ou mudanças de permissões/ownership. Não investigar Teams/desktop. Nenhum runtime IA instalado.

Checkout ativo gravável: `2026-10-01/task/app-agendamentos-noite`. Original `2026-09-30/task/app-agendamentos-noite` reconferido em **9ab1aaf9cdb7659f8807a7176517356ec38cc664**, com dois arquivos modificados e 13 novos pendentes preservados; sem stash/reset/commit naquele original. Commits iniciais `9e1e340`, `56e76c1`, `e506eb3`, `9ab1aaf`, main `78891ef` e integração `fc7eb0b` mantidos. Não reiniciar etapas concluídas.

## CI remoto e revisão

[CI 36853941018](https://github.com/emmanuelulb/app-agendamentos/actions/runs/36853941018) no SHA enviado terminou **completed/failure**: job verify aprovado, frontend falhou na coleta dos novos specs reais sem `QA_ENV_FILE`. A correção local não torna aquele run verde; não existe CI remoto novo para os commits da manhã. Nenhum PR dessa branch ou deployment GitHub do SHA registrado.

Workflow contém somente verificações backend/frontend e `contents: read`, sem job de deploy. Hooks retornaram 404 por escopo administrativo ausente; não ampliar permissões. Configurações externas de Railway/Vercel não foram inspecionadas/administradas, portanto não afirmar desativação universal desses provedores. Push não é publicação da aplicação.

Três revisores independentes **gpt-6.1-sol/high**, conforme solicitado, examinaram o diff contra a main remota conferida: autenticação/exportação/IA, séries/fechamento e frontend/QA/próxima etapa.

- **P1, CI/QA:** manifesto obrigatório não era exportado ao runner e bootstrap Python não declarava IA desligada. Workflow passa o caminho gerado, bootstrap fixa flags off no manifesto/processo API e gates incluem Node/Chromium simulado/avaliador sintético. Falha de coleta reproduzida antes; seis casos existentes enumerados depois. Guardas sintéticas/loopback mantidas.
- **P2, M4.1:** FK global de profissional podia projetar pessoa fora da empresa. Agora valida dono ou vínculo não pendente do contexto, incluindo encerrado, antes dos DTOs/no mesmo snapshot. Quatro regressões: reserva/proposta contaminada e vínculo encerrado com reserva passada/futura. Massa passada inicialmente criava proposta vigente proibida por constraint; revisor identificou, foi corrigida para passado sem proposta/futuro com proposta válida e re-revisada.
- **P2, auditoria:** ação sem etiqueta ficava indistinguível. Painel empresarial conserva a ação registrada identificável; helper mantém fallback anterior em Operação. Oitavo mock comprova a correção.

Re-revisões não identificaram outro bloqueador concreto estático. Não equivalem a execução PostgreSQL ou inferência real. [Revisão detalhada](revisao-rodada-noturna-2026-10-01.md).

## V1.2 implementada, em validação

Consulta de auditoria empresarial do dono já prevista pelas regras §14.1, independente de IA real/preços/produção. [Plano antes do código](../contratos/auditoria/plano-v1-auditoria-empresa-2026-10-01.md), [entrega/contrato](entrega-auditoria-empresa.md).

Proprietário atual lê apenas EmpresaId da empresa escolhida, sem exigir assinatura/piloto/gestão global. Membro mesmo com AgendaGerir, outra conta e administrador global sem propriedade recebem 404; anônimo 401. DTO explícito mostra referência, autoria, ação, motivo e instante, sem contatos/sessões/credenciais. Autor nulo e pessoa histórica ausente são distinguidos; autor externo pode ser legítimo. A operação global conserva AccountManager.

GET no-store em snapshot por página; cursor contextual/UTC/Id, ordenação OccurredAt/Id DESC, limite 1–100, sem truncamento silencioso; cada continuação revalida dono. UI Consultar/Mostrar mais/Atualizar, fuso/instante, vazio/retry e descarte de respostas antigas. Não escreve, audita a leitura, muda schema ou edita/exclui evento. Capturas sintéticas desktop/celular inspecionadas, sem rolagem horizontal observada.

Arquivos principais: CompanyAuditService/CompanyAuditsController/DI, CompanyAuditTests, CompanyAudit/CompaniesPage, auditLabels/OperationsPage e specs mock/real. README, CHANGELOG, DESIGN, ARCHITECTURE, API, PROGRESS, roadmap e vault 01/03/05/08/09 reconciliados. AGENTS/ADR/SDDs históricos preservados: não houve nova regra de negócio/decisão de produto. 298 links locais afetados conferidos antes do commit da funcionalidade, sem quebra.

## Testes desta manhã, separados da madrugada

| Verificação | Resultado real |
| --- | --- |
| Build .NET Release | Aprovado, zero avisos/erros. |
| Unitários | **30/30**, TRX morning-unit.trx. |
| Node | **8/8**. |
| Avaliador | **3/3 sintéticos**, sem inferência. |
| TypeScript/Vite, Prettier, dotnet format completo e publish local | Aprovados. |
| Chromium simulado | **30/30** antes do ajuste final e **8/8** auditoria depois; 23 regressões + oito novos verificados em duas execuções, não uma execução final de 31. |
| PostgreSQL atual | **222 casos descobertos**, não executados nesta manhã; quatro M4 +15 V1.2 novos. |
| Jornadas reais | **8 casos em 4 specs enumerados**, duas auditoria novas; nenhum executado nesta manhã. |
| Tradução SQL | ToQueryString sem banco gerou tupla `<`, DESC, LEFT JOIN e LIMIT; não comprova roundtrip. |
| Backup/restauração Python | Falhou antes do exercício por pipe Docker inacessível; não aprovado. |
| EF CLI de modelo | Não executou: ferramenta manifestada não restaurada no ambiente isolado; permanece pendente. Nenhuma entidade/migration mudou nesta manhã. |

TRXs anteriores reconferidos: `m4-final-integration.trx` **203/203**, `m4-final-unit.trx` **30/30**, ambos zero falhas/ignorados. São evidências históricas da madrugada e não validam `d53db83`/`2470624`. Os 161 PostgreSQL do primeiro checkpoint foram superados por exportação, G1 e M4; não comprovam roadmap inteiro concluído. [Consolidado noturno](relatorio-consolidado-rodada-noturna-2026-10-01.md).

Evidências ignoradas em `work/evidence/`: JSON remoto/CI, coleta antes/depois, builds/formatters/unit/Node/evaluator/mocks, tradução SQL, `morning-audit-1440.png`/`morning-audit-390.png`. Bundle incremental da manhã exige a madrugada `3e0d22b` já enviada; transporte não publica. Não incluir manifestos de credenciais, dumps ou dados reais no pacote documental.

## Bloqueio e próxima retomada

Docker Desktop existente foi iniciado, mas motor Linux não respondeu. Diagnóstico de 15 segundos expirou; serviço com.docker.service continua Stopped e Windows recusou Start-Service. Sem alterações de ACL/ownership/segurança/WSL. Somente comandos próprios de diagnóstico presos encerrados após validar PID/linha de comando; Desktop/backend/WSL e containers antigos preservados. Sem testes/diagnósticos presos ou listener Vite mock 43217 ao fechar, nenhum container QA novo criado.

Quando o motor voltar: executar 222 PostgreSQL, backup/restauração, schema/modelo e oito jornadas reais em massa sintética nova. Não contar fixture indisponível ou mocks como aprovação. V1.2 e correção M4 continuam **implementadas/em validação**, DoD aberto. Novo CI precisa autorização futura para enviar commits locais; nenhum PR preparado/publicado nesta manhã.

IA local permanece desabilitada/sem inferência real. Ollama ausente: instalação/modelo requer autorização, sem serviço pago. UX e escopo acadêmico aguardam revisão de Gabriel; não inferir prazo final ou deploy público obrigatório do guia. [Matriz acadêmica](../qualidade/matriz-entrega-academica-v2.md), [demo/defesa](../qualidade/roteiro-demo-academica-v2.md).

## Roadmap resumido

Base v2, contas/sessões, calendário/contextos e piloto existem. Escala e saída de vínculo estão integradas na main, com publicação pendente. Madrugada acrescentou aviso parcial de clientes semelhantes, exportação pessoal gratuita, cancelamento deste e próximos em série, prévia readonly do impacto de uma data e primeira API/UI/adaptador da IA readonly. Manhã acrescentou auditoria empresarial do dono, em validação.

Programa aberto: IA real/local e avaliação; ausência/exceção de acordo; confirmação/resolução/reabertura M4.2-4; edição/propostas futuras de séries e unificação de cadastros; financeiro/condições/planos; auditoria particular e do profissional afetado; exportação empresarial/financeira, propriedade/encerramento/retenção; transporte externo de comunicação autorizado; docs/testes/demo/defesa interdisciplinar. Não inventar preço, retenção ou regra de resolução para fechar etapas. [Roadmap completo de 220 linhas](../planejamento/plano-rodada-noturna-2026-10-01.md) preservado.
