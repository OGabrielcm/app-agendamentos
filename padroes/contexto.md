# padroes/contexto.md

| Anti-padrão | Sintoma | Correção |
|---|---|---|
| Pia de cozinha | Tarefa A + pergunta solta + volta pra A | Limpar contexto entre tarefas não relacionadas |
| Corrigir em loop | Errou → corrigiu → errou de novo | Após 2 falhas: lição no KNOWLEDGE.md + sessão nova (R12) |
| CLAUDE.md obeso | Agente ignora metade das regras | Poda impiedosa; regra crítica vira hook |
| Confiar sem verificar | Implementação plausível sem casos de borda | Sem check executável não há Concluído |
| Exploração infinita | "Investigue o projeto" sem escopo | Escopar a pergunta e delegar |
| Covardia macro | Reestruturação pedida, retoques entregues | P1 |
| Refatoração metástase | A mudança cresce para arquivos não autorizados | P3 - escopo negativo |
| Premissa errada escalada | Evidência contradiz o plano, mais agentes são adicionados | Parar, replanejar |
| Doc que ninguém obedece | Regra escrita ontem, violada hoje | Regra crítica vira hook ou gate |

**Economia de tokens:** fases discretas e nomeadas, roteamento de modelo por risco (ver [padroes/agentes](agentes.md); o RoadMap v1 está em [historico/v1](../docs/historico/v1/RoadMap.md)), reconhecimento sempre delegado com retorno limitado, docs magros lidos por inteiro, reutilizar agente vivo em vez de spawn frio.
