# padroes/verificacao.md

Relatório de agente ("consertei", "build limpo") **não é prova**. Antes de mover para Concluído:

1. Rodar o comando de verificação de fato e ler a saída.
2. Mudança de comportamento visível (API): exercitar de verdade — chamar o endpoint — não confiar só na leitura do código.
3. Medição de tipo/lint não substitui execução real: alguns bugs só aparecem sob concorrência real (o caso deste projeto).
4. Correção apontada 2x como "não bateu" → exige evidência antes/depois.
5. Comparação com o baseline é obrigatória em mudança que promete preservar comportamento (R2).
6. Anotar a evidência na tarefa do PROGRESS.md (1 linha).

**Check executável — o loop que fecha sozinho.** Consertar a causa raiz — proibido suprimir erro ou afrouxar teste para o check passar.

**Checklist antes de entregar:** O que foi feito? O que acontece com entrada inválida? Há incerteza de lógica? (→ PARAR se sim) O que pode quebrar em outros módulos? Como reverter?

**Gate de fase:** ao concluir cada fase, revisão de arquitetura antes de abrir a próxima — drift vs ADR, dependências novas não justificadas.
