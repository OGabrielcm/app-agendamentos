# Execução contínua do roadmap v2

Este documento organiza dependências e critérios; [PROGRESS](../../PROGRESS.md) é a síntese corrente e fonte das integrações. As observações anteriores completas estão no [snapshot de origem](../historico/continuidade/2026-10-08/docs/roadmap-execucao-v2.md). O checkpoint histórico não reabre HOLDs de integração superados nem prova produção atual.

## Sequência dos próximos recortes

Prioridade de continuação acordada: **agenda e unificação de clientes → financeiro/planos → administração**. Auditoria e inventários acompanham cada fato novo. Refatorações pequenas ocorrem dentro do recorte alterado, separando apresentação, acesso à API e regras; React permanece vigente, sem substituição ampla como pré-requisito.

| Frente | Próxima dependência/decisão | Contrato |
| --- | --- | --- |
| Agenda | M2 e consumidor integrados na #82; a matriz de nove disputas PostgreSQL com barreiras está implementada. Estado final e evidências no relatório do marco e PROGRESS. M3 segue proposta própria; M4.2–4 conservam seus recortes. | [M2 v0.4](../contratos/agenda/contrato-m2-excecao-pontual-2026-10-14-v0.4.md), [M3](../propostas/contrato-m3-ausencias-2026-10-07.md), [M4](../contratos/agenda/plano-m4-fechamento-data-2026-10-01.md), [relatório](../evidencias/relatorio-parada-obrigatoria-2026-10-17.md), [estado corrente](../../PROGRESS.md) |
| Financeiro/planos | F2 #88 e A2 #91 integradas com pós-merge aprovado. Contrato A2 #85 inclui anulação de ciclos encerrados; ADR-73 registra a decisão. Preço, corte, cobrança, provedor e upgrade/downgrade dentro do ciclo continuam pendentes. | [F2 v0.3](../contratos/financeiro/contrato-f2-despesa-unica-2026-10-14-v0.3.md), [A2 v0.2](../contratos/financeiro/contrato-a2-ciclo-pago-empresa-2026-10-16-v0.2.md), [preparação F1/F2](../propostas/preparacao-f1-correcao-devolucao-f2-2026-10-07.md), [estado corrente](../../PROGRESS.md) |
| Auditoria/privacidade | Exclusões F2 integradas; consumidor nominal M2 integrado pela #82 e suas evidências no relatório. Novos fatos exigem prova produtor/consumidor temporal; retenção e execução destrutiva dependem de decisão. Inventários readonly não liberam exclusão. | [Auditoria M2/F2 v0.2](../contratos/auditoria/contrato-fatos-m2-f2-2026-10-14-v0.2.md), [auditoria profissional](../contratos/auditoria/contrato-auditoria-profissional-2026-10-07.md), [privacidade](../contratos/privacidade/contrato-paralelo-privacidade-2026-10-05.md) |
| Fechamento | IA real local, e-mail externo e QA global local ficam para o fechamento; testes proporcionais e CI padrão seguem obrigatórios. Publicação requer evidência própria. | [IA](../contratos/agenda/sdd-v2-assistente-agenda-local.md), [comunicação](../contratos/agenda/sdd-v2-comunicacao-local.md), [demo](../qualidade/roteiro-demo-academica-v2.md) |

Não antecipar decisão de produto. Uma prévia não confirma escrita, saldo zero, aceite ou autoridade delegada. Revisão e integração de uma PR por vez seguem [protocolo](protocolo-revisao-cloud-2026-10-05.md), compondo arquivos/migrations compartilhados explicitamente.

## Primeira rodada de continuação

Esta seção preserva o planejamento de alocação inicial; não é o estado das PRs atuais. A situação corrente e os donos dos gates estão em [PROGRESS](../../PROGRESS.md).

Reutilizar os três chats cloud existentes, com preferência Luna/Max conforme [AGENTS](../../AGENTS.md); a configuração dos chats externos depende da interface disponível. Os Devs publicam suas PRs; o orquestrador revisa os contratos e integra as fatias aptas.

| Responsável | Primeiro resultado revisável | Limite e dependência |
| --- | --- | --- |
| Dev #01 — agenda/clientes | Contrato de unificação persistente e composição real com F1; implementação após revisão técnica do contrato. | Preservar origem/sobrevivente, reservas, propostas, links e histórico. Recebimentos F1 são imutáveis: não reescrever CustomerId ou snapshots para simular preservação. Escolhas explícitas, revalidação transacional, conflitos e resultado incerto precisam de provas reais. |
| Dev #02 — financeiro/planos | Contrato produtor das referências financeiras consumidas pela unificação e pelos inventários; refinamento revisável de F1 seguinte/F2. | Compor FKs e fatos implementados, sem alterar recibos imutáveis. Correção, devolução, preço zero e despesa não ganham regras por inferência; implementar somente o recorte contratualmente liberado. |
| Dev #03 — auditoria/privacidade | Contrato consumidor e composição do inventário readonly com F1; matriz de prova temporal para fatos novos. | Contagens e dependências não concedem leitura financeira geral, elegibilidade ou dívida zero. Nova classe de auditoria exige prova causal própria e revisão produtor/consumidor; propriedade e execução destrutiva mantêm dependências. |

As tarefas podem começar por contratos e partes independentes; a ordem funcional acima não obriga os Devs #02/#03 a ficarem ociosos. Publicar contratos cedo, identificar dono de cada arquivo compartilhado e coordenar migrations antes da composição. Comentários de PR não retomam os chats: o primeiro comando precisa ser encaminhado aos chats existentes.

## Parada antes do fechamento

**Ao concluir as partes habilitadas, parar explicitamente antes de IA real, transporte/envio externo de e-mail e campanha global de QA.** Entregar integrado, testado, bloqueado e próximo passo, aguardando retomada do fechamento combinado. Se restarem somente decisões indispensáveis, indicar os bloqueios sem declarar o núcleo concluído. Testes proporcionais por PR e CI padrão seguem obrigatórios.

## Definição de pronto (DoD) e verificação

Um recorte só passa para **concluído** quando cada condição aplicável abaixo tem evidência verificável no PR ou no relatório de entrega. Se uma condição não se aplica, registrar o motivo. Marcar separadamente **implementado**, **integrado** e **publicado/verificado**; um teste local não comprova publicação.

| Condição                  | Como verificar                                                                                                                                                                                        |
| ------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Escopo e aceite           | Critérios de negócio e casos de falha definidos antes da revisão; demonstrar os fluxos observáveis, inclusive estados vazio, erro e permissão.                                                        |
| Segurança e dados         | Revisar autorização por contexto, isolamento entre contas, validação, concorrência e preservação de histórico; provar mudanças de esquema com migração e teste de persistência quando houver banco.   |
| Qualidade                 | Rodar testes proporcionais da regra, API/PostgreSQL e interface quando afetados; registrar comando, resultado e commit testado. Falhas ou testes dispensados exigem justificativa.                    |
| Revisão e rastreabilidade | PR revisada, CI verde no commit final e diff sem segredos ou alterações fora do recorte; README, contratos, operação e vault atualizados quando afetados.                                             |
| Publicação                | Se o recorte for para o ambiente interno, registrar versões da API e interface, smoke no domínio e rollback/correção planejados; conferir backup e restauração para migrações ou alterações de dados. |
| Limites e aceite humano   | Declarar limitações, custos e verificações manuais pendentes. A confirmação humana só conta quando foi recebida e registrada; nenhuma automação a presume.                                            |

O relatório de cada recorte deve ligar **critério → teste/evidência → resultado → versão/ambiente**. Pendência obrigatória mantém o recorte aberto; item opcional ou validação humana futura fica explícito sem ser confundido com evidência automática. O programa v2 inteiro estará pronto apenas quando todos os recortes da tabela estiverem publicados e verificados, inclusive a IA com modelo real local e sua avaliação, ou quando o escopo for formalmente revisto.

Não declarar envio real de e-mails com caixa local, nem IA publicada quando só executada localmente. Preços/provedor de cobrança e política de retenção ainda exigem decisão antes das respectivas integrações.

F2 v0.3 está integrada pela #88 e pós-merge aprovada; a versão v0.1 permanece como histórico. Data de ocorrência, valor positivo, autoria própria e histórico pessoal após saída não encerram F1 correção/devolução, recorrência, acertos ou administração. A parada antes de IA real, e-mail externo e QA global permanece; CI padrão/testes proporcionais continuam obrigatórios. A ordem corrente e os gates pendentes estão em [PROGRESS](../../PROGRESS.md) e no [relatório da parada](../evidencias/relatorio-parada-obrigatoria-2026-10-17.md).

## Retomada após a reorganização

Docs/raiz #92, frontend #93 e backend #94 foram integrados. Evidência e correção temporal de fixture M2 estão em [PROGRESS](../../PROGRESS.md). Ordem vigente: teste manual local do Gabriel → correções → publicação com o orquestrador. A preparação #77 precisa ser recomposta sobre a estrutura nova antes de publicar; reorganizar pastas não autoriza deploy, IA real, e-mail externo, QA global ou CD.
