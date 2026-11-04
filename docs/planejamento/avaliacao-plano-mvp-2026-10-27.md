# Avaliação do plano das 2 sprints até o MVP

Estado: avaliação técnica de 27/10/2026 contra a `main` em `a53aad8` (merge da PR #133). Não é decisão de produto; decisões pendentes ficam para Gabriel no fim deste documento. Fonte avaliada: documento "Plano das 2 sprints até o MVP" de 25/10/2026, fora do repositório.

## O que já está pronto

As PRs [#116](https://github.com/OGabrielcm/app-agendamentos/pull/116) e [#117](https://github.com/OGabrielcm/app-agendamentos/pull/117) foram integradas em 21/10. O plano foi estimado sem vê-las.

- Remarcação por proposta: `BookingChangeProposalService` já valida o novo horário (bloqueio pessoal, período empresarial, choque com outro atendimento e com proposta pendente), aplica a cota só quando o mês muda (mesmo mês não consome cota; mês com 30 devolve 409 `LIMITE_AGENDAMENTOS`), limpa `ConfirmedAtUtc` e `ArrivedAtUtc`, anula o link do cliente (`CustomerLinkHash = null`), grava auditoria e roda em transação serializável com 409 em disputa. `ReschedulingConcurrencyTests` já cobre disputa em PostgreSQL. Falta apenas o caminho direto, sem aceite do cliente.
- Cota de 30 por mês e plano: `PersonalCreateAsync` e a prévia de série aplicam o limite; ciclo pago vencido volta ao gratuito (`State = "Expired"`, sem ciclo ativo).
- Interface: botão de remarcar por proposta e compartilhamento por WhatsApp já existem na agenda e em clientes.
- Seed do staging: o autônomo sintético já tem ciclo pago ativo de 365 dias; o estado "pago ativo" do plano está pronto.
- IA: há um assistente local somente leitura (`/api/v2/assistente/minha-agenda`), Ollama em loopback, desligado por padrão, com a regra de que o modelo só escolhe referências e o servidor escreve o texto. Esse padrão serve às ferramentas MCP.

## Onde o plano estima errado

| Item | Plano | Avaliação |
| --- | --- | --- |
| Remarcação direta, backend | 22 h | 6 a 8 h. A validação, a cota, a limpeza dos fatos, a auditoria e o teste de disputa já existem no aceite da proposta; o trabalho é expor o mesmo caminho para o profissional e testar. |
| Seed com 4 estados | 4 h | 4 a 6 h. "Pago ativo" já existe, mas faltam três contas e o seed roda a cada deploy: o mês avança e "29 atendimentos" precisa ser recalculado no deploy, não gravado uma vez. |
| CI em `pull_request` | 4 h | Não fazer. A ADR-79 retirou de propósito os gatilhos `push` e `pull_request` para não depender do runner no PC de Gabriel. Voltar exige nova decisão dele. |
| Ferramenta 1, resumo financeiro | 12 h | O resumo atual aceita no máximo 31 dias e **não verifica plano pago no servidor**; quem esconde o Financeiro do plano grátis é só a tela. A ferramenta precisa da checagem no servidor e de agregação por mês para "últimos 3 meses". |
| Servidor MCP | 14 h | Viável sem biblioteca nova, como JSON-RPC simples sobre HTTP dentro da API, reaproveitando a sessão e a credencial já validadas do assistente. |
| Ligação com o modelo | 12 h | O modelo local configurado (`qwen3:4b`) é pequeno para escolher ferramentas com confiança. Sem decisão de provedor, a ligação fica atrás de interface com um roteador determinístico e um modelo falso nos testes. |

## Ordem recomendada

1. Seed com os estados do plano, porque os QAs testam desde a primeira semana.
2. Remarcação direta no backend, revisada pelo Codex.
3. Servidor MCP com autenticação e as ferramentas 1 e 2, ambas só leitura.
4. Ferramenta 3 com prévia e confirmação, que é a mais arriscada e tem linha de corte.
5. Telas (remarcação direta, aviso de 30 e conversa) depois que os ajustes de UX do QA estiverem integrados.

## Riscos

- Financeiro do plano grátis pela API: `/api/v2/financeiro/resumo` não checa plano pago no servidor; só a tela esconde. Correção de 27/10: os direitos do plano mantêm `CanReadFinancialHistory` verdadeiro no grátis (histórico continua legível), então isso não é necessariamente falha. Fechar a leitura no servidor é decisão de produto para Gabriel. A ferramenta MCP exige plano pago, como o plano pede.
- Remarcação direta sem aviso ao cliente: o caminho por proposta notifica o cliente. No direto, o profissional manda a mensagem pronta pelo WhatsApp; a mensagem da caixa local continua sendo planejada.
- A IA real continua fechada (custo, provedor e dados enviados). Sem a decisão, o MVP valida as ferramentas por chamadas fixas, como o próprio plano prevê, e a conversa usa o roteador local.
- A CI depende do runner no PC de Gabriel e a cota de artefatos do GitHub Actions estourou em 20/10. A checagem local da ADR-79 continua sendo o critério de merge.

## Decisões pendentes para Gabriel

- Provedor, custo, biblioteca MCP e quais dados vão ao modelo.
- Ferramenta 3 sem horário: perguntar sempre (recomendado e implementado) ou propor o primeiro livre.
- Conteúdo do aviso ao bater 30: só o limite ou também como assinar.
- Senha das contas de QA dos estados do plano: variável própria no staging ou a mesma do autônomo.
- Reativar a CI em `pull_request` contraria a ADR-79; manter como está ou decidir de novo.

## Execução em 27/10/2026

| PR | Tema | Estado |
| --- | --- | --- |
| [#134](https://github.com/OGabrielcm/app-agendamentos/pull/134) | Esta avaliação e PRD congelado | integrada |
| [#136](https://github.com/OGabrielcm/app-agendamentos/pull/136) | Seed: grátis 29, grátis 30, pago vencido | integrada; depende de `SyntheticStaging__PlanStatesPassword` no staging |
| [#138](https://github.com/OGabrielcm/app-agendamentos/pull/138) | Remarcação direta, backend | aguardando Codex |
| [#140](https://github.com/OGabrielcm/app-agendamentos/pull/140) | Servidor MCP, ferramentas 1 e 2 | aguardando Codex |
| [#141](https://github.com/OGabrielcm/app-agendamentos/pull/141) | Ferramenta 3, com prévia e confirmação | aguardando Codex, depois da #140 |
| [#144](https://github.com/OGabrielcm/app-agendamentos/pull/144) | Conversa com roteador local trocável | aguardando Codex, depois da #141 |

Ficaram para depois: as telas de remarcação direta, aviso de 30 e conversa, porque colidem com as PRs de UX do QA abertas no mesmo dia (#135, #137, #139 e #142) e dependem das PRs de backend acima; a CI em `pull_request`, pela ADR-79; e a IA real, pela decisão pendente de provedor, custo e dados.

