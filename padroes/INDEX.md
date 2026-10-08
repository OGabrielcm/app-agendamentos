# padroes/INDEX.md

Índice dos padrões do projeto. Cada arquivo é carregado sob demanda; [AGENTS.md](../AGENTS.md) concentra a entrada para agentes e CLAUDE é o cache curto. [ARCHITECTURE.md](../ARCHITECTURE.md), [PRD-v2.md](../PRD-v2.md), [regras aprovadas](../docs/produto/regras-negocio-v2.md) e [índice documental](../docs/README.md) distinguem contratos v2, propostas e histórico. Exemplos v1 e preferências antigas não substituem essas fontes nem a instrução vigente do usuário.

| Arquivo | Carregue quando |
|---|---|
| [refatoracao.md](refatoracao.md) | for tocar código que já existe e funciona |
| [documentos.md](documentos.md) | for criar/editar qualquer .md de contrato ou memória |
| [engenharia.md](engenharia.md) | for escrever ou revisar código |
| [verificacao.md](verificacao.md) | for marcar qualquer coisa como concluída |
| [agentes.md](agentes.md) | for delegar, paralelizar ou escolher modelo |
| [git.md](git.md) | for commitar ou abrir PR |
| [Limites em AGENTS](../AGENTS.md) | no início de toda tarefa não-trivial; não há arquivo proibicoes disponível |
| [contexto.md](contexto.md) | quando a sessão ficar longa ou o agente repetir erro |

Padrão novo entra como arquivo novo e linha nesta tabela; reconciliar o ponteiro de CLAUDE sem duplicar valores ou transformar o cache em histórico. [Versão integral anterior](../docs/historico/continuidade/2026-10-08/padroes/INDEX.md).
