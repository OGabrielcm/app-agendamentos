# Arquitetura

## Mapa corrente após a reorganização

A API agrupa controllers, serviços e contratos em `backend/Agendamentos.Api/Features/<Área>/`; utilitários comuns ficam em `Shared/`. Os namespaces antigos foram preservados de propósito. `Data/Migrations`, o ModelSnapshot, `Configuration` e `Health` mantêm os caminhos e conteúdos anteriores. A composição é física, sem camada nova ou alteração de autorização, transações e regras financeiras. [ARCHITECTURE](../ARCHITECTURE.md) contém o mapa de áreas.

M2, F2 e A2 estão integradas; a leitura de estado e CI vem de [PROGRESS](../PROGRESS.md). A sequência vigente é teste manual local do Gabriel → correções → publicação com o orquestrador. A preparação Railway #77 precisa ser recomposta sobre a estrutura nova antes de publicar; este mapa não comprova publicação ou schema de produção.

## Mapa datado de 14/10/2026 — preservado

Mapa de leitura reconciliado em 14/10/2026 para main `1de69af` e a candidata de identidade #62 de `OGabrielcm/app-agendamentos`. O [snapshot vivo em ARCHITECTURE.md](../ARCHITECTURE.md) é a fonte desta nota; [índice documental](../docs/README.md) e [ADR](../ADR.md) levam aos contratos e decisões.

- **Estrutura:** SPA React/Vite/TypeScript; uma API ASP.NET Core organizada por módulos; Controllers → serviços contextuais → EF Core/Npgsql. Um host e um PostgreSQL compartilhado.
- **Contextos:** identidade única, atuação particular por usuário e empresarial por empresa. Propriedade, vínculo ativo e funções são reconsultados no servidor; UI mostra capacidades.
- **Agenda e concorrência:** tabela contextual comum, snapshots, propostas/séries/acordos; Serializable, exclusões GiST e tokens EF. Revisão e PostgreSQL real continuam gates para mudanças sensíveis.
- **Sessão:** JWT em memória, restauração por cookie HttpOnly opaco; hash no banco, SecurityStamp e revogação. Administração global e permissões empresariais são distintas.
- **Workers:** expiração de propostas, conclusão de saída sem pendências e captura de comunicação em caixa local, no processo da API. Sem transporte externo de e-mail.
- **Financeiro:** ciclos/direitos, termos versionados, capturas e primeira declaração manual positiva F1. Sem cobrança por provedor; preço zero/correção/devolução e próximos lançamentos continuam recortes próprios.
- **Leitura e identidade:** na main, M2 e unificação são prévias, e privacidade é inventário sem exclusão. A candidata #62 grava merge explícito e projeções de identidade, preservando referências históricas/F1; não está integrada. Auditoria profissional continua parcial pela raiz atual.
- **IA:** Ollama local opcional, desligado por padrão; somente leitura de fatos minimizados. Inferência real/produção não comprovadas nesta rodada.
- **QA/infra:** xUnit/Testcontainers PostgreSQL, Node/Playwright e scripts isolados; CI verifica, não publica. Docker/Compose, Railway e rewrite Vercel estão declarados no checkout.

A main funcional `a069385` integra #51/#50/#49, com [CI conhecida no checkpoint](../docs/planejamento/checkpoint-orquestracao-2026-10-05.md). Esta nota não registra uma nova execução. Integração no Git não comprova publicação.

As revisões de 06/10 documentam produção com 22 migrations e deployment de 29/09; a main contém 28 migrations e a candidata de identidade acrescenta a 29ª. São evidências datadas, sem nova inspeção de produção aqui. A janela de publicação exige backup/ensaio, migration antes do startup e verificação de versão/schema/saúde, conforme [operação](../docs/operacao/operacao.md).

Detalhes, diagrama, caminhos de código e limites estão no [snapshot vivo](../ARCHITECTURE.md). Continuidade em [[01 Estado atual]]; publicação em [[06 Publicação e operação]]. O [mapa anterior](<../docs/historico/continuidade/2026-10-08/vault-app-agendamentos/03%20Arquitetura.md>) preserva os checkpoints históricos.

No staging sintético, App Sleeping foi observado em 19/10 às 20:38 UTC: API suspensa e PostgreSQL online. Isso não mede economia na fatura; evidência e versão em [PROGRESS](../PROGRESS.md).
