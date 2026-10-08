# Plano V1.2 — auditoria empresarial consultável pelo proprietário

Base revisável: madrugada `3e0d22b`, publicada por autorização específica na branch `feat/gabriel-rodada-noturna`, main remota conferida em `78891ef`. Novos commits desta manhã ficam **somente locais**. Sem PR novo, merge, deploy, migration/produção, custos, credenciais/permissões ou runtime IA. Correções da revisão são outra mudança lógica e terão seus próprios commits.

## Fontes e reconhecimento

[Regras §14.1](../../produto/regras-negocio-v2.md) já aprovam autor/data/alteração, consulta da empresa pelo empreendedor e imutabilidade para usuários; [plano V1](../../planejamento/plano-rodada-noturna-2026-10-01.md) conserva auditoria por contexto. `AuditEvent` já contém Id, ActorId, EmpresaId, Action, Reason, ResourceId e OccurredAt, com índice EmpresaId/OccurredAt. A rota `/api/operacao/auditoria` exige gestão global e retorna histórico global: não atende dono comum e não será afrouxada. Reconhecimento delegado/revisão `gpt-6.1-sol/high`.

Nenhum comando real /plan ou /go foi encontrado nos diretórios do projeto ou prompts locais consultados. Aplicar a sequência documentada do [plano geral §4](../../planejamento/plano-rodada-noturna-2026-10-01.md): contrato antes de código, implementação pequena, prova real, review e docs. Usar convenções v2 e componentes/tokens existentes; sketches v1 da skill não substituem arquitetura atual.

## Recorte executável

- Dono atual consulta **somente eventos com EmpresaId da empresa escolhida**. Não precisa gestão global, assinatura ou piloto para ler histórico. Atendente/profissional, mesmo com AgendaGerir, outra conta/empresa e gestor global sem propriedade não recebem a consulta contextual.
- DTO explícito conserva ID do evento, autorId/nome, ação, motivo, recursoId e ocorridoEm, mais empresa/fuso/instante da página. Não incluir e-mail, telefone, login, credenciais, sessões, links, dados particulares ou operações globais.
- Autor nulo é procedimento do sistema; referência histórica sem usuário existente é “Pessoa não disponível”, sem inventar autoria. O fato do autor ser externo à equipe não invalida evento empresarial legítimo de administração.
- GET em snapshot RepeatableRead/AsNoTracking para autorização/projeção coerentes por página, sem SaveChanges, auditoria da leitura, alteração/exclusão de evento ou schema novo.
- Paginação completa por cursor, em OccurredAt/ID decrescentes, padrão técnico 50 e máximo 100 por página. Consultar um extra apenas para saber se há próxima página; nunca alegar lista completa quando há cursor. Novas ações recentes aparecem ao atualizar, sem deslocar a continuação já consultada. Cada página revalida propriedade; não prometer snapshot único entre requisições.
- Cursor versão/contexto/data UTC/ID, opaco ao cliente, validado/limitado. Não concede acesso: filtro empresarial e propriedade permanecem obrigatórios. Cursor de outra empresa/malformado retorna 400. Não inventar filtros comerciais, retenção ou busca financeira.
- UI em Empresas, somente no painel do dono, consulta explícita e “Mostrar mais”; autor/data/ação/motivo e referência no padrão já usado em Operação. Reutilizar etiquetas de ações em helper único, mantendo comportamento de Operação. Exibir fuso/instante, vazio e erro/reconsulta; descartar resposta ao trocar empresa/API/sessão ou desmontar. Sem botões de editar/excluir histórico.

Contrato: `GET /api/v2/empresas/{companyId}/auditoria?limit=50&cursor=...`, autenticado/no-store. Resposta `{companyId,companyName,timeZoneId,queriedAtUtc,items,nextCursor}`; itens `{id,autorId,autor,acao,motivo,recursoId,ocorridoEm}`. 400 parâmetros/cursor inválidos, 404 sem propriedade, 401 sem autenticação. Não implementar POST/PATCH/DELETE. Operação global conserva a política AccountManager.

## Fora desta fatia e decisões preservadas

Consulta do profissional sobre ações que afetam sua agenda é uma fatia própria: ActorId não equivale a afetado, ResourceId é heterogêneo e transferências/vínculos históricos precisam contrato de associação. Consulta particular/financeira e retenção continuam próprias etapas. Não mapear retroativamente eventos globais sem EmpresaId para empresa por inferência.

UX/wireframes e escopo acadêmico serão lapidados com Gabriel; a fatia usa o padrão existente e não presume aceite humano. M4.2–4, unificação/edição futura, financeiro/planos e inferência real continuam abertos. Não implementar regras de fechamento pendentes para completar a manhã.

## Arquivos e sequência /go

1. Serviço `Companies/CompanyAuditService`, DTOs/controller contextual/DI, sem tocar política global ou entidades.
2. Testes HTTP/PostgreSQL de acesso/isolamento, atores sistema/histórico, campos permitidos, parâmetros/cursor, paginação >100 com timestamps empatados e novas inserções, revalidação por página e SQL apenas SELECT/contagens intactas.
3. Extrair etiquetas existentes de Operação para helper, componente owner em Empresas com lifecycle/paginação, cenários Chromium simulados desktop/celular e resposta antiga/erro/permissão.
4. Jornada desktop/celular com API/PostgreSQL reais e massa sintética: criar/cancelar atendimento para gerar eventos existentes, consultar sem editar dados, conferir antes/depois. Inspecionar capturas; encerrar apenas QA próprio.
5. Gate proporcional: Release/formatters, unitários, suíte PostgreSQL/schema, publish local, Node/build, mocks, jornadas reais, reviewer independente, links/docs/vault e commit local. Registrar testes bloqueados/falhas recuperadas sem contá-los como aprovação.

## Limites da publicação anterior

O push autorizado da madrugada recebeu SHA `3e0d22b961aaf51b63c9e7651e3273a5c0f19701`; não há PR dessa branch. CI `36853941018` terminou com backend aprovado/frontend falho por manifesto QA, reproduzido e em correção local. Workflow só contém verificações, sem deploy; GitHub não registrou deployment do SHA. Consulta de hooks recusada por escopo ausente, sem ampliação de permissões. Configuração externa de Railway/Vercel não foi administrada. Nenhum commit novo será enviado sem autorização específica.
