# Assistente local da própria agenda — primeira fase

Estado: contrato da implementação local; inferência real e aceite humano pendentes. A direção aprovada é resumo da agenda e explicação de períodos livres por IA local, somente leitura. A fase empresarial permanece no roadmap.

## Critérios definidos antes do código

- I01: identidade exclusivamente do `sub` autenticado; conta, SecurityStamp, flag de gestão, sessão `sid` não revogada/não expirada e validade `exp` do JWT são revalidados antes e depois da inferência. Nenhum filtro de outro usuário/empresa é aceito. Credencial invalidada durante a consulta produz 401 sem resultado.
- I02: resumo de até sete dias inclusivos da própria agenda consultável. Nomes, contatos, preços, notas, links, identificadores e nomes de empresas não são enviados ao modelo.
- I03: períodos livres para atuação particular exigem janela diária explícita no mesmo dia e duração mínima. O cálculo une ocupações próprias não canceladas, propostas pendentes não expiradas e acordos aceitos com vínculo ativo; subtrai da janela e exclui horários passados. Bloqueios externos não revelam sua origem.
- I04: `AgendaClock` determina o fuso. Janelas que incluem minutos inválidos/ambíguos no fuso são recusadas; não há inferência de expediente. Limites técnicos: sete dias, 64 fatos, precisão de minuto, duração de 1–1439 minutos. Limite excedido pede intervalo menor, sem truncar silenciosamente.
- I05: modelo organiza referências opacas de fatos, em JSON estrito. Cada referência deve aparecer exatamente uma vez, com classificação compatível; palavras/horários livres produzidos pelo modelo não são publicados. A aplicação compõe as frases usando exclusivamente os fatos verificados. Esta fase oferece organização pelo modelo com verbalização controlada, sem conversa livre.
- I06: snapshot coerente de leitura e nova consulta após inferência; mudanças nos fatos, permissões/vínculos ou expiração de proposta invalidam a resposta. Nenhuma transação fica aberta durante a chamada HTTP.
- I07: Ollama exclusivamente por HTTP em `127.0.0.1`, sem proxy/redirecionamento/cloud/ferramentas. Desabilitado por padrão. Uma inferência simultânea por instância, limite diário em memória e intervalo mínimo por conta; timeout e tamanho limitados. Status informa apenas habilitado/modo, sem endpoint/modelo privado e sem afirmar prontidão real.
- I08: erro recuperável preserva uso da agenda manual; nenhuma escrita, migration, auditoria persistida ou envio de mensagem ocorre nesta feature.

## API e interface

`GET /api/v2/assistente/status` autenticado retorna `{enabled, mode:"local-readonly"}`.

`POST /api/v2/assistente/minha-agenda` autenticado aceita `intent` (`ResumoAgenda` ou `PeriodosLivres`), `from`, `to`; períodos livres também exigem `windowStart`, `windowEnd`, `minimumMinutes`. Campos extras são recusados pelo contrato global da API. Retorna fuso, instante da consulta, intenção, fatos e frases com suas referências. Não aceita texto livre, ações de escrita nem seleção empresarial nesta fase.

Na visão Minha agenda, usuário escolhe resumo ou lacunas e informa janela/duração para lacunas. A consulta é uma ação explícita; mudar o período cancela/descarta a resposta anterior. Resultado identifica atualização e limite: lacuna não garante marcação, cota, cliente, catálogo ou espaço empresarial; a criação existente revalida tudo.

## Verificação e limites

Testes determinísticos cobrem intervalo/união de bloqueios, grounding, transporte, autenticação, isolamento, propostas e revalidação/ausência de escrita. Avaliação real deve usar massa sintética e o mesmo adaptador via API, registrar modelo/versões, casos, tempos e resultados; indisponibilidade é também um caso obrigatório. Não reutilizar metas/resultados da IA v1. Ausência/fechamento e consulta empresarial continuam fases próprias.

Fontes: `AGENTS.md`, `ARCHITECTURE.md`, `docs/sdd-v2-calendario.md`, `MyContextCalendarService`, projeções de `ContextBookingService.PersonalSeriesPreviewAsync`, `BookingProposalHoldPolicy`, `padroes/engenharia.md` e `padroes/verificacao.md`.
