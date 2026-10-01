# Execução contínua do roadmap v2

**PR #35 em revisão:** autorização posterior permite publicar os commits da manhã/QA; código `dfc3021` na branch, [PR](https://github.com/emmanuelulb/app-agendamentos/pull/35) em rascunho e `main 78891ef` preservada. Três revisões independentes sem bloqueantes; CI final ainda em execução neste checkpoint. Merge aguarda comprovação do impacto Railway. [Revisão/limites](revisao-pr35-2026-10-01.md). Os registros anteriores de proibição ou estado somente local são históricos; roadmap/IA real/UX/aceite acadêmico continuam abertos.

**Fatia N0.3/A3 multicontexto local:** plano `565ed84`, [massa/roteiro executáveis](demo-multicontexto-local.md) Alfa/Beta/papéis distintos com aviso explícito de teste e IA desligada, isolamento/reexecução/guardas e quatro jornadas reais aprovados. Não encerra roteiro D00–D14, modelo real, UX/AV2 ou demais pacotes. Somente local, sem integração/publicação.

**Fatia de verificação N0.3/A3 local, sobre plano `b45642b`:** [ensaio de restauração v2 atual](ensaio-restauracao-v2-atual.md) cobre 24 migrations/26 tabelas/cinco registros sintéticos, três exclusões/inventário idêntico e negativas. Review independente aprovado. Massa multicontexto/demo completa, IA real e demais pacotes continuam abertos; não há publicação/aceite acadêmico.

**Retomada posterior com Docker aberto por Gabriel:** código `2470624` agora verificado localmente com 222 PostgreSQL/oito jornadas reais/backup e EF sem drift. CI remoto novo/aceite humano/integração/publicação continuam abertos. [Evidências](validacao-retomada-docker-2026-10-01.md), [próxima fatia N0.3/A3](plano-ensaio-restauracao-v2-atual.md). Contadores e bloqueios seguintes são históricos.

V1.2 fonte local `2470624`, DoD aberto por PostgreSQL/jornadas reais/CI novo, com [fechamento da manhã](relatorio-manha-2026-10-01.md). Não enviar este commit sob a autorização limitada à madrugada.

**Atualização da manhã de 01/10:** madrugada enviada especificamente à branch em `3e0d22b`, main remota `78891ef`, sem PR/integração/deploy; CI terminal com verify aprovado/frontend falho. Correções locais em `d53db83`. V1.2 auditoria empresarial do dono implementada localmente/em validação após plano `18b1500`; 15 PostgreSQL e duas jornadas reais aguardam Docker, não marcar concluído. Novos commits da manhã somente locais. [Revisão](revisao-rodada-noturna-2026-10-01.md), [entrega V1.2](entrega-auditoria-empresa.md). Os estados locais/noturnos seguintes conservam seu contexto histórico.

Continuidade local M4.1: [prévia de fechamento de uma data](entrega-previa-fechamento-data.md), somente proprietário/leitura; plano `7abab93`, sobre checkpoint `3772ec9`. **203 integrações PostgreSQL/seis jornadas UI/API reais** na passagem final, sem publicação. M4.2 confirmação, M4.3 resolução e M4.4 reabertura permanecem planejados com contratos pendentes explícitos; ausência e demais recortes preservados. [Consolidado](relatorio-consolidado-rodada-noturna-2026-10-01.md).


Autorizada por Gabriel em 28/09/2026, incluindo merges autônomos somente deste repositório após revisão e verificações. Não há autorização de gastos novos, IA paga ou exclusão de dados reais.

Planejamento completo da execução local de 01/10/2026: [rodada noturna](plano-rodada-noturna-2026-10-01.md), com dependências, critérios, matriz de estados e prioridade acadêmica/IA local. Os limites específicos dessa sessão mantêm push, PR, merge, deploy e migrações de produção fora da rodada; este link não altera os estados das entregas abaixo.

| Recorte | Estado | Critério principal |
| --- | --- | --- |
| Base v2 e corte v1 | Publicado: main5614a97 | Dados compartilhados, sessão e backup verificados. |
| Piloto empresarial | Publicado e verificado: 5aefd41 | Ativação administrativa e equipe pela interface, sem assinatura simulada. |
| Atuação do proprietário, espaços e configurações | Publicado e verificado: main a705e08 | Dono atende mediante acordo explícito; manutenção não abandona reservas. |
| Cadastro pelo convite | Publicado e verificado: main 681e9e5 | Criar conta gratuita pelo link sem permitir redefinir senha de conta existente. |
| Comunicação | Publicada e verificada: main bb28b1f | Confirmação/lembretes/falhas e reenvio em caixa local, sem envio de e-mail. [Entrega](entrega-comunicacao-local.md). |
| Mudanças e resolução | Horário publicado: `07e4298`; transferência publicada: `7fad2e3`; escala integrada em `c4f7328`, publicação pendente; saída integrada em `fc7eb0b` pela [PR #33](https://github.com/emmanuelulb/app-agendamentos/pull/33) | [Proposta de horário](entrega-propostas-atendimento.md) e [transferência com aceite](entrega-transferencia-atendimento.md) verificadas. [Nova escala semanal](sdd-v2-alteracao-acordo-horarios.md) ainda fora do ar por [pausa do Railway](publicacao-acordo-horarios-pendente.md). [Saída](sdd-v2-saida-vinculo.md) com conclusão automática somente na data aprovada ou depois e resolução explícita de todos os atendimentos afetados: 11 unitários, 150 integrações, 14 jornadas Chromium e ensaio sintético 22→23→24 aprovados; [evidências e limites](revisao-saida-vinculo.md). Revisão e CI finais aprovadas; publicação pendente e não executada. Condições financeiras e ausência pendentes; M4.1 prévia readonly de fechamento local, confirmação/resolução/reabertura planejadas. |
| Manutenção da agenda | Aviso de duplicidades e G1.1 cancelamento futuro implementados/testados localmente; restante pendente | [Aviso parcial](entrega-alerta-duplicidades-visiveis.md), [cancelamento este e próximos](entrega-cancelamento-series.md), plano `0270fcf`. Pendência persistente/unificação e edição/propostas futuras continuam abertas, sem perda de histórico. |
| Financeiro e planos | Pendente | Lançamentos manuais e permissões; cobrança real depende de preço/provedor. |
| Privacidade e administração | Exportação pessoal básica implementada/testada localmente; restante pendente | [Exportação gratuita](sdd-v2-exportacao-pessoal.md) com histórico, isolamento e download em desktop/celular; sem integração/publicação. Exportação empresarial/financeira, encerramento, transferência e retenção definida continuam abertas. |
| Nova IA local | Primeira fase API/UI/adaptador implementada e testada localmente; inferência real pendente | [Contrato/limites](entrega-assistente-agenda-local.md): própria agenda e lacunas particulares, sem escrita; modelo real/utilidade/consulta empresarial ainda não avaliados, sem integração/publicação. |
| Vault Obsidian | Em uso desde 28/09 | Atualizar a cada mudança relevante, com fontes e estado real, sem segredos/dados privados. |

## Definição de pronto (DoD) e verificação

Um recorte só passa para **concluído** quando cada condição aplicável abaixo tem evidência verificável no PR ou no relatório de entrega. Se uma condição não se aplica, registrar o motivo. Marcar separadamente **implementado**, **integrado** e **publicado/verificado**; um teste local não comprova publicação.

| Condição | Como verificar |
| --- | --- |
| Escopo e aceite | Critérios de negócio e casos de falha definidos antes da revisão; demonstrar os fluxos observáveis, inclusive estados vazio, erro e permissão. |
| Segurança e dados | Revisar autorização por contexto, isolamento entre contas, validação, concorrência e preservação de histórico; provar mudanças de esquema com migração e teste de persistência quando houver banco. |
| Qualidade | Rodar testes proporcionais da regra, API/PostgreSQL e interface quando afetados; registrar comando, resultado e commit testado. Falhas ou testes dispensados exigem justificativa. |
| Revisão e rastreabilidade | PR revisada, CI verde no commit final e diff sem segredos ou alterações fora do recorte; README, contratos, operação e vault atualizados quando afetados. |
| Publicação | Se o recorte for para o ambiente interno, registrar versões da API e interface, smoke no domínio e rollback/correção planejados; conferir backup e restauração para migrações ou alterações de dados. |
| Limites e aceite humano | Declarar limitações, custos e verificações manuais pendentes. A confirmação humana só conta quando foi recebida e registrada; nenhuma automação a presume. |

O relatório de cada recorte deve ligar **critério → teste/evidência → resultado → versão/ambiente**. Pendência obrigatória mantém o recorte aberto; item opcional ou validação humana futura fica explícito sem ser confundido com evidência automática. O programa v2 inteiro estará pronto apenas quando todos os recortes da tabela estiverem publicados e verificados, inclusive a IA com modelo real local e sua avaliação, ou quando o escopo for formalmente revisto.

Não declarar envio real de e-mails com caixa local, nem IA publicada quando só executada localmente. Preços/provedor de cobrança e política de retenção ainda exigem decisão antes das respectivas integrações.
