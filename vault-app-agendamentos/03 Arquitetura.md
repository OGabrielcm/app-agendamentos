---
tags: [agenda, arquitetura]
atualizado_em: 2026-10-02
---

# Arquitetura

## Continuidade cloud — 02/10/2026

Main `66df678` integra PR #35, com merge e CI pós-merge confirmados por API; a branch de continuidade acrescenta G1.2 propostas futuras, correção de cancelamento concorrente, G2.1 revisão durável/pessoas diferentes e exportação pessoal de formato 2. [Entrega/matriz/evidências atuais](../docs/entrega-retomada-cloud-2026-10-02.md), [demo](../docs/roteiro-demo-academica-v2.md), [decisões de hospedagem/IA](../docs/decisoes-hospedagem-ia-2026-10-02.md). [PR #36 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/36) aberta; CI/evidências na entrega. Sem merge/publicação desta rodada; IA real e aceite humano sem comprovação. Unificação/backfill, M3, M4 escrita/resolução/reabertura e demais pacotes continuam abertos. [Contratos G1](../docs/plano-retomada-cloud-2026-10-02.md) e [G2](../docs/plano-g2-pendencias-clientes-2026-10-02.md), ADR-50/51. Estados abaixo preservam o histórico; “somente local” de PR #35 foi superado quanto à integração e ao CI pós-merge, sem comprovar publicação.

Fonte V1.2 local `2470624`, em validação; [fechamento/limites](../docs/relatorio-manha-2026-10-01.md).

V1.2 local após plano `18b1500`: CompanyAuditService/controller owner-only, filtro EmpresaId, RepeatableRead/AsNoTracking por página, DTO explícito e cursor de tupla UTC/Id. Sem migration/escrita ou afrouxar operação global. UI compartilha etiquetas e descarta respostas antigas. SQL traduzido sem banco, integração pendente por Docker. [Contrato](../docs/entrega-auditoria-empresa.md), [revisão](../docs/revisao-rodada-noturna-2026-10-01.md).

**M4.1 código/testes em `6683bbb`**, somente local; [contrato e estado](../docs/entrega-previa-fechamento-data.md).

M4.1 local: CompanyClosurePreviewService/controller/DI retornam DTOs owner-only em RepeatableRead/AsNoTracking, com validação de CompanyId/referências e snapshots; UI descarta respostas antigas. Sem entidades/migration/SaveChanges. [Contrato](../docs/entrega-previa-fechamento-data.md), [versão e evidências](../docs/relatorio-consolidado-rodada-noturna-2026-10-01.md).

Implementação local G1.1 verificada em `45a0d16`; sem PR/publicação.

**G1.1 local:** SeriesCancellationService consulta snapshot/permissões/fingerprint e confirma em Serializable, reutilizando cancelamentos individuais no mesmo DbContext/transação com propostas/fila/auditoria/cota. Sem entity/migration; calendário inclui SeriesId/SeriesIndex. [Contrato](../docs/entrega-cancelamento-series.md).

Exportação/QA da retomada em `99d0a4e`, somente local; [versão verificada](../docs/retomada-rodada-noturna-2026-10-01.md).

**Local, após checkpoint `9ab1aaf`:** exportação pessoal em Accounts usa DTOs explícitos, snapshot `RepeatableRead`, validação de referências/limites e reconsulta da credencial; sem migration/escrita e sem empresas/segredos. [SDD](../docs/sdd-v2-exportacao-pessoal.md), ADR-49; [commits e evidências](../docs/retomada-rodada-noturna-2026-10-01.md). Sem integração/publicação.

**Acréscimo local de 01/10:** serviços `AI/` leem a própria agenda em snapshot coerente, minimizam dados antes do modelo Ollama em loopback e revalidam sessão/acesso/fatos ao publicar. Saída é uma ordenação validada de referências; texto final vem dos fatos determinísticos. Nenhuma escrita/migration. Aviso de duplicidades usa somente clientes visíveis do contexto. Feature de IA desabilitada por padrão; modelo real pendente. [Arquitetura atual da branch](../ARCHITECTURE.md) e [SDD](../docs/sdd-v2-assistente-agenda-local.md).

```mermaid
flowchart LR
  Navegador[React + Vite] -->|/api mesma origem| Vercel
  Vercel -->|rewrite HTTPS| API[ASP.NET Core no Railway]
  API -->|rede privada| Banco[(PostgreSQL)]
  Mac[Monitor e backup no Mac] -->|saúde/relatórios| API
  Mac -->|snapshot por SSH| Banco
```

- **Interface:** agenda, atuação por contexto, empresas, contas e operação. O link individual do cliente abre uma página sem login e acessa apenas seu atendimento.
- **API:** Controllers finos chamam serviços de contas, empresas, clientes, catálogo e agenda contextual. Identidade usa ASP.NET Core Identity com sessão HttpOnly e JWT.
- **Banco:** EF Core/Npgsql, transações e exclusões GiST defendem profissional, espaço e, conforme política, cliente contra reservas sobrepostas. A tabela `AgendamentosContextuais` é a agenda de negócio ativa.
- **Operação:** Railway hospeda API e banco privado; Vercel hospeda a interface; o Mac mantém monitor e backup. O monitor depende de o computador estar ligado e conectado.

No recorte de gestão empresarial, o dono entra no conjunto de profissionais somente por convite próprio aceito; o mesmo serviço de acordos revalida seus períodos. Espaços são mantidos em transações serializáveis com consulta a reservas e contratos ativos. A interface mostra capacidades, mas a API decide cada alteração. O contrato está em [SDD de gestão](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/sdd-v2-gestao-empresa.md).

**Publicado em `681e9e5`:** o cadastro empresarial por convite reutiliza Identity e o fluxo de senha existente, acrescentando uma referência opcional de `AccountLink` ao convite. Conta, acordo e segredo nascem atomicamente; a ativação da conta não ativa o vínculo. A migration aditiva foi ensaiada em backup e aplicada no banco publicado. Após emissão de link empresarial, voltar à API anterior seria inseguro; o `Down` é bloqueado. Ver [ADR-41](https://github.com/emmanuelulb/app-agendamentos/blob/main/ADR.md).

A v1 foi retirada em ADR-36/37. As migrations antigas permanecem no Git apenas para reconstruir a história de um banco novo. O `Down` do corte é bloqueado; recuperar dados descartados exige backup validado, não tabelas vazias.

**Comunicação publicada em `bb28b1f`:** `NotificationPlanner` grava jobs junto da reserva; o worker revalida a agenda e captura mensagens vencidas em `LocalInboxEntries`. A tela consulta só a atuação autorizada. A fila usa estado concorrente, bloqueio de linha e chave única para evitar duplicidade; a migration aditiva bloqueia `Down` para não perder histórico. Não há provedor de e-mail. [ADR-42](https://github.com/emmanuelulb/app-agendamentos/blob/main/ADR.md) e [entrega](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-comunicacao-local.md).

**Publicado em `07e4298`:** `BookingChangeProposal` guarda a alternativa e o prazo sem criar atendimento confirmado. GiST protege propostas entre si; transações serializáveis conferem reservas e propostas nas duas direções. Aceite move o mesmo `ContextBooking` após revalidar disponibilidade, cota e acordo; expiração/revogação liberam a vaga. A comunicação local liga seu aviso à proposta e interrompe a fila obsoleta. Duas migrations aditivas bloqueiam `Down`; a rota direta antiga responde 409 sem escrita. [ADR-43](https://github.com/emmanuelulb/app-agendamentos/blob/main/ADR.md) e [entrega](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-propostas-atendimento.md).

**Transferência publicada em `7fad2e3`:** a proposta usa os mesmos holds e exclusões para profissional/espaço de destino. Campos novos guardam IDs de origem; a migration preencheu as propostas anteriores antes de FKs/check e bloqueia `Down`. Aceite altera o mesmo atendimento somente após confirmar catálogo centralizado quando há novo profissional, vínculo/espaço e ausência de conflito. [ADR-44](https://github.com/emmanuelulb/app-agendamentos/blob/main/ADR.md) e [entrega](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-transferencia-atendimento.md).

**Escala integrada em `c4f7328`, não publicada:** `CompanyInvitation.ReplacesInvitationId` aponta à versão aceita atual do acordo. Proposta pendente reserva novos períodos, enquanto `VinculoEmpresa.AcceptedInvitationId` continua na versão anterior. No aceite serializável, o serviço revalida espaço, conflitos e atendimentos futuros incompatíveis; só depois marca a antiga `Superseded` e troca o ponteiro, mantendo papel/permissões e histórico. O banco publicado ainda está no esquema 22; a imagem anterior foi recuperada após pausa de deploys. [ADR-45](https://github.com/emmanuelulb/app-agendamentos/blob/main/ADR.md), [checkpoint](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/publicacao-acordo-horarios-pendente.md).

**Saída integrada, ainda não publicada:** merge `fc7eb0b` da [PR #33](https://github.com/emmanuelulb/app-agendamentos/pull/33) em 30/09/2026. `MembershipExitRequest` guarda pedido/decisão e índice de pedido aberto. `MembershipExitPolicy` protege data aprovada em opções, reservas, séries e propostas. A consulta compartilhada de pendências inclui todo atendimento `Agendado` com data igual ou posterior à saída, mesmo com horário passado. Proposta pendente não resolve; mudança aceita para destino compatível resolve. `MembershipExitWorker` filtra pedidos aprovados vencidos, vínculo profissional ativo e ausência de pendências antes de `LIMIT 100`, evitando bloqueio dos pedidos seguintes; revalida sob transação serializável e `FOR UPDATE OF r SKIP LOCKED`. Conclui automaticamente e audita na data aprovada ou depois sem apagar histórico. Aprovação invalida alternativas temporárias incompatíveis, não compromissos confirmados. Pedido sem resposta nunca encerra vínculo. [ADR-47 no commit validado](https://github.com/emmanuelulb/app-agendamentos/blob/1d11cae6e9e3684c5ffa1cd99583536375acac9e/ADR.md), [SDD no commit validado](https://github.com/emmanuelulb/app-agendamentos/blob/1d11cae6e9e3684c5ffa1cd99583536375acac9e/docs/sdd-v2-saida-vinculo.md).

Fontes: [arquitetura atual](https://github.com/emmanuelulb/app-agendamentos/blob/main/ARCHITECTURE.md), [contratos HTTP](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/api.md), [operação](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/operacao.md) e [[06 Publicação e operação]].
