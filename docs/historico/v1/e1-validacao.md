Fonte histórica: [a92f7ff / docs/e1-validacao.md](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/docs/e1-validacao.md). Texto/evidências pertencem ao contexto de origem; produto e procedimentos atuais estão no [índice](../../README.md). Os endereços locais foram reconciliados sem renovar o aceite da origem.

# E1 — validação do assistente local

Validado em 08/09/2026 na branch feat/gabriel-evolucao-ia. A inferência publicada foi adiada pelo usuário; este aceite cobre IA local real e a continuidade do MVP.

## Resultado

- 160 testes backend aprovados: 37 unitários e 123 de integração com PostgreSQL real. Nenhum teste ignorado nessa suíte.
- Avaliador real Ollama/qwen3:4b: 19/20 pedidos corretos e cinco recusas de escopo corretas. Mediana de 23.7 segundos por pedido nesta máquina. A avaliação é um conjunto de regressão usado no ajuste das instruções, não uma estimativa de acurácia em dados inéditos.
- Duas passagens UI consecutivas sem retries: inferência real, preenchimento, confirmação humana, consulta SQL, 409 em duplicação, cancelamento preservando histórico, 403 para prestador e continuidade manual em falha controlada do modelo.
- Capturas desktop/móvel conferidas; axe sem violações no diálogo executado. Navegação Escape e foco do campo medidos; aparelho físico e usabilidade por pessoas não medidos nesta etapa.
- Build frontend e Prettier aprovados; formatação C# conferida após ajustes apenas de whitespace. Detector de design sem achados.

Falhas das avaliações anteriores foram preservadas: 11/20 na primeira e 18/20 com duas recusas incorretas na segunda. No conjunto final, "Quero agendar" ainda extrai agendar como serviço; a resolução no cadastro não encontra esse serviço e pede esclarecimento, sem gravar.

Um banco QA foi encontrado parado durante o primeiro teste de UI. Foi reiniciado com os dados preservados, a porta atualizada e a API reiniciada. Outra interrupção foi causada pelo seletor de teste para labels implícitos; a árvore mostrou os controles corretos e o teste passou a usar papel/nome acessível. Essas execuções não foram contadas como aprovação.

## Evidências locais

- TestResults/evolution/e1-full: TRX completos.
- work/ai/evaluation-pass1.json, evaluation-pass2.json e evaluation-pass3.json: medições reais preservadas.
- work/qa/evolution-20260908-1958/ui-pass3.json e ui-pass4.json: duas passagens UI finais.
- work/qa/evolution-20260908-1958/evidencias: capturas e confirmação de rede/banco.

A API de QA usada na prova visual foi identificada pelo assembly cd1acd6c05968b1e05a89d76390a9d07e30619c16c712e35efc6e7ff33d588f1. A suíte completa foi executada em cópia isolada do índice E1 para não incluir rascunhos E2. O fechamento acrescenta proteção para não usar proxy no transporte loopback e formatação, sem mudar o contrato.

## Revisão de qualidade

Qualidade: 8,7/10 — Bom. Confiança alta no escopo local executado.

| Critério | Nota | Peso |
|---|---|---|
| Correção e requisitos | 8,5 | 25% |
| Clareza e intenção | 8,5 | 20% |
| Coesão e simplicidade | 8,5 | 15% |
| Acoplamento e arquitetura | 9 | 15% |
| Testes e testabilidade | 9 | 15% |
| Erros, validação e segurança | 8,5 | 10% |

Nenhum bloqueador no contrato desta etapa. Observações: tempo de inferência perceptível no Mac de 8 GB, ambiguidade do pedido genérico e contador diário de recursos por processo. Não representa auditoria externa de segurança nem qualidade comprovada em prompts inéditos. Operação remota da IA continua fora da entrega por decisão de Gabriel.
