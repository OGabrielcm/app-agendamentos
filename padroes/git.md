# padroes/git.md

## Branches e precedência atual

A convenção de três camadas do ADR-08 permanece como registro histórico. A preferência vigente usa o checkout existente, preserva branches/trabalho dos responsáveis e proíbe worktrees, reset e force-push. [AGENTS.md](../AGENTS.md) concentra autorização e responsabilidades; [versão integral anterior](../docs/historico/continuidade/2026-10-08/padroes/git.md) conserva a instrução antiga de staging descartável.

- **`main`** — código integrado. Merge não comprova publicação ou schema de produção; receber mudanças por PR revisada conforme a autorização vigente.
- **`feat/<nome>-<tarefa>`** — branch da tarefa, curta e identificável. Reutilizar a branch própria já autorizada; criar outra apenas quando o escopo exigir, no checkout existente.
- **`staging`** — nome legado de bancada compartilhada, não autorização para sobrescrever histórico ou trabalho alheio. Não usar force-push nem publicar ali automaticamente para validar uma tarefa.

**Fluxo por tarefa:**

1. Conferir status/diff e a branch própria; atualizar as referências sem descartar alterações existentes.
2. Trabalhar no escopo atribuído e preparar commits em inglês.
3. Compor a main necessária por merge normal, preservando o trabalho dos autores; resolver conflitos com revisão do resultado.
4. Verificar a árvore composta e executar os checks proporcionais ao impacto, incluindo os gates obrigatórios da CI.
5. Abrir/atualizar a PR da branch para main, com problema, resultado, evidências e limites.
6. Confirmar review e CI da fonte final antes do merge autorizado; conferir o gate pós-merge quando aplicável. A decisão de publicação pertence ao seu fluxo operacional próprio.

A disponibilidade de branch protection depende do repositório/plano consultado; ausência de trava técnica não dispensa review ou CI.

## Regras gerais

- **Working tree com alterações:** identificar o escopo e preservar trabalho paralelo. Não usar stash, reset, limpeza ou commit de arquivos alheios como preparação automática.
- **Nunca commitar na `main`** — sempre pela branch própria autorizada.
- **Conventional Commits em inglês:** `<type>: <Imperative English description>`, sem ponto final, até 72 caracteres. Exemplo: `docs: Organize project documentation`.
- **Uma mudança lógica por commit.** Refatoração e feature nunca juntas (R3).
- **Pré-commit por impacto/stack:** documentação usa o validador documental e revisão de referências; aplicação mantém build, format/analyzers e testes apropriados/obrigatórios. Ver [pr-checks](../.claude/skills/pr-checks/SKILL.md).
- **Antes do PR:** conferir status resumido, diffstat, fonte exata e gates do pr-checks.
- **Antes do merge: code review é gate.** Usar as ferramentas disponíveis de revisão de diff/PR; autenticação e constraints de concorrência requerem revisão de segurança. Registrar a evidência quando uma ferramenta nominal não estiver disponível.
- **Windows, restaurar um arquivo binário a partir de um commit antigo:** usar o comando de checkout de arquivo do git, nunca redirecionar a saída de `git show` para um arquivo (corrompe CRLF).
- **O histórico do git é fonte de arqueologia.** Preservar snapshots, ADR/KNOWLEDGE e migrations aplicadas; não substituir evidência histórica por afirmação sobre a ponta atual.

Ciclo por tarefa: item do PROGRESS.md → implementa → comparação com o baseline → verificação por nível de risco → PROGRESS.md com evidência → commit → próximo item.
