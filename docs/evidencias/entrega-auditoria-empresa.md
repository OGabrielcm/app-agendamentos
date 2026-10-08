# V1.2 — consulta de auditoria empresarial pelo proprietário

**Validação local posterior — 01/10/2026:** após abertura manual do Docker por Gabriel, os 15 casos PostgreSQL de V1.2 passaram na suíte completa **222/222** e as duas jornadas da auditoria passaram entre as **oito/oito jornadas com API real**. Backup/restauração e modelo EF sem drift também aprovados. [Evidências e limites](validacao-retomada-docker-2026-10-01.md). CI remoto novo/aceite humano/integração/publicação continuam pendentes; estados anteriores abaixo são históricos.

Atualização posterior ao fechamento `e56630b`: comparação de modelo EF aprovada via Database.HasPendingModelChanges=false/exit0, sem banco/instalação. Motor Docker não recuperado por abertura/start normais, testes reais permanecem pendentes; [tentativas e autorização necessária](recuperacao-docker-2026-10-01.md). Aplicação continua `2470624`.

**Código/testes em `247062459acad03e31c386ac6f49bd07024158e8`, implementada localmente/em validação.** Plano antes do código em `18b1500`: [contrato e limites](../contratos/auditoria/plano-v1-auditoria-empresa-2026-10-01.md). Esta entrega não está integrada nem publicada e não recebeu aceite humano. A [revisão da manhã](revisao-rodada-noturna-2026-10-01.md) registra push anterior, CI terminal e bloqueio Docker.

## Comportamento

Em Empresas, o proprietário atual pode consultar o histórico da empresa selecionada e carregar todas as páginas. Cada registro apresenta autor, data no fuso da agenda, ação, motivo quando existente e referência. Atualizar inicia nova consulta; mostrar mais conserva a lista anterior em caso de falha e permite repetir o mesmo cursor. Empresa, sessão/API ou componente trocados descartam respostas anteriores. Não há controles para editar ou excluir eventos.

Sem etiqueta conhecida, a ação registrada fica identificável; rótulos já utilizados em Operação são compartilhados sem alterar o fallback global. Dono comum não precisa gestão global, assinatura ou piloto para ler histórico. Profissional, atendente mesmo com AgendaGerir, outra conta e administrador global sem propriedade não recebem a consulta.

`GET /api/v2/empresas/{companyId}/auditoria?limit=50&cursor=...` exige autenticação e responde no-store. DTO da página: companyId/companyName/timeZoneId/queriedAtUtc/items/nextCursor. Item: id/autorId/autor/acao/motivo/recursoId/ocorridoEm. Não incluir contatos, login, segredos, sessões, links de cliente ou contexto particular/global. Autor nulo é “Procedimento do sistema”; referência a pessoa ausente é “Pessoa não disponível”. Autor externo pode ser legítimo em ações administrativas da empresa.

Propriedade e dados ficam no mesmo snapshot RepeatableRead por página; filtro EmpresaId é obrigatório e cada continuação revalida o dono. Ordenação OccurredAt/Id decrescente e comparação PostgreSQL de tupla impedem deslocamento da continuação por novas ações recentes. Cursor tem versão/empresa/instante UTC/Id e limite de tamanho; não é credencial. Limite padrão 50/máximo 100, um extra detecta continuação, sem truncamento silencioso. Novos eventos aparecem ao atualizar; não existe promessa de snapshot único entre requisições.

401 sem autenticação, 404 sem propriedade ou empresa inexistente, 400 parâmetros/cursor inválidos. Não há POST/PATCH/DELETE, SaveChanges, evento de leitura, migration ou mudança da política AccountManager de `/api/operacao/auditoria`. Não inferir contexto de eventos sem EmpresaId pelo ResourceId.

## Validação e limites

- Build Release backend: zero avisos/erros; build TypeScript/Vite e formatters aprovados. 30 unitários existentes, oito Node e três avaliador sintético aprovados; estes últimos não representam inferência.
- Chromium: suíte de 30 casos aprovada antes do ajuste de etiqueta; oito casos de auditoria aprovados depois, incluindo regressão de ação sem etiqueta. Contabilização: 23 regressões existentes mais oito casos novos verificados, em duas execuções; não afirmar uma única execução final de 31 casos. Capturas desktop/celular inspecionadas em `work/evidence/morning-audit-{1440,390}.png`.
- **15 casos HTTP/PostgreSQL novos implementados e descobertos, ainda não executados:** owner/membros/admin/anônimo, isolamento e whitelist, autores sistema/ausente/externo, vazio, limites/cursors, 135 eventos com empates/inserção entre páginas, propriedade revalidada, snapshot concorrente e SELECT/estado intacto.
- Duas jornadas desktop/celular de API/PostgreSQL reais escritas: empresa/espaço sintéticos geram eventos existentes, consulta e atualização com IDs/contagens/payload preservados e ausência de escrita pelo navegador. **Execução real pendente por Docker**, não confundir enumeração com aprovação.
- Prova isolada `ToQueryString` com bibliotecas já em cache produziu SQL de comparação `(OccurredAt, Id) < cursor`, ordenação DESC, LEFT JOIN e LIMIT. Não acessou banco; confirma tradução dessa forma, sem substituir integrações.
- Revisores independentes não identificaram outro bloqueador estático; DoD continua aberto por PostgreSQL/jornadas reais, CI da versão nova e aceite humano aplicável. Novos commits permanecem locais.

## Roadmap preservado

Auditoria do profissional afetado exige associação entre ação e atendimentos/vínculos históricos: ActorId não equivale a afetado. Auditoria particular/financeira, exportação empresarial, retenção e encerramento permanecem etapas próprias. IA real local, preços e regras abertas de M4.2-4 não foram decididos nesta implementação. [Roadmap completo](../planejamento/plano-rodada-noturna-2026-10-01.md).
