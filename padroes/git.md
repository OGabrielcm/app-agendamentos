# padroes/git.md

- **Working tree sujo = pare.** Antes de qualquer trabalho: checar o status do git. Havendo alteração não commitada, guardar (stash, com untracked incluído) ou commitar.
- **Nunca commitar na `main`** — branch `feat/`, `fix/`, `refactor/`, `chore/` a partir de `main`.
- **Conventional Commits em pt-BR**: `<type>: <Descrição imperativa com inicial maiúscula>`, sem ponto final, <= 72 chars.
- **Uma mudança lógica por commit.** Refatoração e feature nunca juntas (R3).
- **Pré-commit por stack detectada**: build + format/analyzers bloqueantes; testes run-if-present.
- **Antes do PR:** conferir status resumido e diffstat, depois os gates do `pr-checks`.
- **Antes do merge: code review é gate.** `/code-review` (diff da branch) ou `/review <PR>`; área intocável (constraint de concorrência, autenticação) pede também `/security-review`.
- **Windows, restaurar um arquivo binário a partir de um commit antigo:** usar o comando de checkout de arquivo do git, nunca redirecionar a saída de `git show` para um arquivo (corrompe CRLF).
- **O histórico do git é fonte de arqueologia.**

Ciclo por tarefa: item do PROGRESS.md → implementa → comparação com o baseline → verificação por nível de risco → PROGRESS.md com evidência → commit → próximo item.
