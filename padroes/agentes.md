# padroes/agentes.md

**Cerimônia por risco** — nunca cerimônia máxima em tarefa trivial. Em 08/10/2026, Gabriel definiu **GPT-6 Luna / Max** para Devs e auxiliares: configurar `gpt-6-luna` com reasoning `max` quando a ferramenta permitir. O orquestrador mantém **XHigh** como preferência solicitada. Registrar a configuração efetivamente enviada ou exposta pela plataforma; não afirmar identidade interna do runtime nem deduzir modelo pelo título do chat. Essa preferência e as instruções da sessão prevalecem sobre a tabela histórica abaixo.

Consultar [AGENTS.md](../AGENTS.md) e o [roadmap de execução v2](../docs/planejamento/roadmap-execucao-v2.md). A tabela preserva as recomendações antigas do RoadMap e não seleciona automaticamente modelos atuais. [Versão integral anterior](../docs/historico/continuidade/2026-10-08/padroes/agentes.md).

| Nível | Exemplos | Executa | Review | Modelo |
|---|---|---|---|---|
| Trivial / mecânico | config, rename, dado estático | Orquestrador inline ou 1 agente | Controller confere o diff | Haiku |
| Padrão | CRUD, endpoint comum, tela comum | Engenheiro | Controller lê diff + testa de verdade | Sonnet |
| Sutil / arriscado | concorrência, autenticação, migração de dados | Engenheiro | Inspetor QA + controller | Sonnet + Opus |
| Integração final | sistema inteiro após a rodada | - | Review integral do Inspetor | Opus |

- `model` explícito em todo spawn — nunca herdar o default.
- Loop de correção: reutilizar o mesmo agente (contexto intacto), não spawnar novo.
- Tarefas de subagente curtas e fechadas. Não verificar em triplo.
- Diff de uma frase → pule o planejamento.
- Inspetor em contexto limpo, só diff + critérios; reporta apenas gaps de corretude.

**Orquestração paralela:**
1. Só paralelizar unidades independentes. Particionar ANTES de despachar.
2. 3-5 agentes concorrentes é o ponto ótimo.
3. Escopo de ferramenta por agente: reconhecimento = leitura sem escrita; engenheiro = edição + terminal.
4. Retorno em formato fixo e limitado (arquivos alterados, decisões, pendências - max 15 linhas).
5. Exploração de codebase existente é sempre delegada, com pergunta escopada.
6. Evidência contradiz o plano → parar e replanejar, nunca adicionar mais agentes a uma premissa errada.

**Expansão:** especialista novo (DevOps, Segurança, DBA - Opus) exige justificativa de 1 linha + registro no CLAUDE.md.
