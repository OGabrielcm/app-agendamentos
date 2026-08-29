# padroes/refatoracao.md

O ativo mais valioso da base é o comportamento que já funciona. Estas regras existem para não gastá-lo.

- **R1 — Baseline antes de tocar.** Sem estado "antes" registrado (saída de teste, build, medição), não se inicia mudança.
- **R2 — Comportamento preservado se prova por comparação.** Rodar o mesmo teste/fixture/jornada na branch e na `main` e comparar.
- **R3 — Refatoração e feature nunca no mesmo commit.**
- **R4 — Mudança estrutural usa strangler, não big-bang.** Big-bang só com portão do dono e Blueprint aprovado.
- **R5 — Escopo negativo explícito por rodada.**
- **R6 — Área sem check não se refatora.** Criar o check de caracterização é a primeira tarefa.
- **R7 — Bug descoberto durante refatoração é registrado, não consertado junto.** Vira item novo no PROGRESS.md.
- **R8 — Dependência nova não entra em refatoração** sem justificativa registrada no ADR.md.
- **R9 — Código morto é deletado, não comentado.**
- **R10 — Documento contraditório se reconcilia antes de codar**, apresentando as opções ao dono.
- **R11 — Não repetir abordagem que já falhou.** Consultar o KNOWLEDGE.md antes de propor solução.
- **R12 — Duas correções falhas na mesma área = pare.** Registre a lição, limpe a sessão, reescreva o prompt.

**Reconstrução grande (obrigatório):** dupla Auditoria (o que falhou e por quê) + Blueprint (a tese inteira) antes de fatiar, com portão do dono na etapa da peça-assinatura.
