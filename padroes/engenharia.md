# padroes/engenharia.md

- **E1 — Estilo segue o projeto.** Formatter/linter bloqueantes no pré-commit. Economia de token vem de contexto enxuto, não de código espremido.
- **E2 — Comentários com propósito.** Permitido: restrição não óbvia, workaround com motivo, invariante. Proibido: narração do que a linha faz.
- **E3 — Conteúdo nunca inventado.** Dado de negócio faltante = TODO visível + pergunta. Nunca preencher lacuna com ficção plausível.
- **E4 — Fases pequenas, sem covardia macro.** Não emendar tudo numa tacada. Mas se o pedido é estrutural, a fase 1 é desenhar a estrutura INTEIRA e só depois fatiar.
- **E5 — Regra que vale 100% das vezes vira hook.** Texto é conselho (ignorável sob pressão de contexto); hook é determinístico.
- **E6 — Corrigir cedo e pouco.** Mesmo erro 2 vezes → registre a lição no KNOWLEDGE.md, limpe a sessão, reescreva o prompt.
- **E7 — Interpretação na medida do pedido.** Não interpretar sistematicamente para baixo. Ambiguidade entre "retoque" e "reestruturar" → perguntar.
- **E8 — Review é alegação, não verdade.** Verificar recomendação de reviewer antes de aplicar. Nem aceitar cego, nem descartar sem checar.
- **E9 — Verificar no motor real (navegador, ou ambiente de execução real do backend).** Propriedade exclusiva de um motor/runtime passa despercebida na leitura de código.
- **E10 — Fonte única para comportamento repetido.** Helper central, constantes centralizadas. Nada montado à mão em vários arquivos.
- **E11 — Rejeitado é deletado**, não comentado.
- **Spikes com timebox** e decisão final `adotar` / `adaptar` / `descartar`.
