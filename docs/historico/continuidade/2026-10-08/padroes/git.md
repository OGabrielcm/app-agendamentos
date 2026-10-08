# padroes/git.md

## Branches

Três camadas — decidido em 2026-09-01 (ver ADR-08):

- **`main`** — produção. Só recebe merge via PR revisado, sempre vindo de uma branch `feat/`.
- **`staging`** — bancada de testes descartável, não uma branch de integração. Quem quer validar antes do PR publica o estado atual da própria branch ali (merge ou push forçado, tanto faz — `staging` não guarda histórico "oficial"). Como é compartilhada pelas 3 pessoas, **avisar no grupo antes de subir algo pra lá**, pra não sobrescrever o teste de outra pessoa.
- **`feat/<nome>-<tarefa>`** — uma branch por tarefa, criada a partir de `main`, nomeada com quem está fazendo (ex: `feat/emmanuel-uchoa-cadastro-prestador`, `feat/gabriel-auth-jwt`, `feat/marcela-tela-login`). Curta duração — some depois do merge.

**Fluxo por tarefa:**
1. Cria `feat/<nome>-<tarefa>` a partir de `main` atualizada.
2. Trabalha, commita.
3. Quer validar antes do PR? Publica o estado atual em `staging` e testa lá.
4. OK? Volta pra `feat/<nome>-<tarefa>`, dá pull/merge da `main` (pega o que mais entrou desde que você começou).
5. Resolve conflito se tiver, roda os testes de novo local.
6. Abre PR: `feat/<nome>-<tarefa>` → `main`.
7. Revisão + CI verde → merge → apaga a branch.

Sem branch protection paga neste repo (plano gratuito do GitHub não libera pra repo privado — ver ADR-08), então os passos 6-7 dependem de disciplina do time, não de trava técnica do GitHub.

## Regras gerais

- **Working tree sujo = pare.** Antes de qualquer trabalho: checar o status do git. Havendo alteração não commitada, guardar (stash, com untracked incluído) ou commitar.
- **Nunca commitar na `main`** — sempre via `feat/<nome>-<tarefa>`.
- **Conventional Commits em pt-BR**: `<type>: <Descrição imperativa com inicial maiúscula>`, sem ponto final, <= 72 chars.
- **Uma mudança lógica por commit.** Refatoração e feature nunca juntas (R3).
- **Pré-commit por stack detectada**: build + format/analyzers bloqueantes; testes run-if-present.
- **Antes do PR:** conferir status resumido e diffstat, depois os gates do `pr-checks`.
- **Antes do merge: code review é gate.** `/code-review` (diff da branch) ou `/review <PR>`; área intocável (constraint de concorrência, autenticação) pede também `/security-review`.
- **Windows, restaurar um arquivo binário a partir de um commit antigo:** usar o comando de checkout de arquivo do git, nunca redirecionar a saída de `git show` para um arquivo (corrompe CRLF).
- **O histórico do git é fonte de arqueologia.**

Ciclo por tarefa: item do PROGRESS.md → implementa → comparação com o baseline → verificação por nível de risco → PROGRESS.md com evidência → commit → próximo item.
