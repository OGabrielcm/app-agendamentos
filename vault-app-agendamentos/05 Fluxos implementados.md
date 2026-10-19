---
tags: [agenda, fluxos]
atualizado_em: 2026-10-17
---

Esta nota reúne fontes e observações datadas. Estado corrente e integrações: [PROGRESS](../PROGRESS.md); publicação atual exige inspeção própria.


## Fontes do marco M2/F2/A2 — 17/10/2026

[M2](../docs/contratos/agenda/contrato-m2-excecao-pontual-2026-10-14-v0.4.md) define proposta sem hold e dois aceites explícitos; [F2](../docs/contratos/financeiro/contrato-f2-despesa-unica-2026-10-14-v0.3.md) define despesa pessoal única/pagamento; [A2](../docs/contratos/financeiro/contrato-a2-ciclo-pago-empresa-2026-10-16-v0.2.md) define registro/anulação administrativa do ciclo empresarial. [PROGRESS](../PROGRESS.md) e o [relatório do marco](../docs/evidencias/relatorio-parada-obrigatoria-2026-10-17.md) registram integração e testes efetivos, sem inferir publicação. As observações datadas abaixo permanecem históricas.

## Exportação empresarial operacional básica — 05/10/2026

Fatia independente Dev #03 na [PR #45 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/45), base `3278a454ea9ff4697d19d16b86faa011a02bb3a9`, com GPT-6.1 Sol / Ultra. [Contrato v1](../docs/contratos/privacidade/contrato-exportacao-empresarial-operacional-2026-10-05.md) publicado cedo em `049e217`; [resultado, SHAs, verificações e retomada](../docs/evidencias/entrega-exportacao-empresarial-operacional-2026-10-05.md) distinguem implementação local, revisão/CI e integração. A base consome #37/`706fd355` e #39/`dec0c027`, preservando a correção dos testes de notificações. Financeiro #42 em HOLD não foi consumido; exportação financeira e auditoria profissional temporal permanecem recortes próprios. Sem schema novo ou produção; merge/fechamento ficam com o orquestrador.

## Administração e privacidade — 05/10/2026

Base atual `c21acd7` confirma PR #36 integrada e [CI pós-merge aprovado](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37324840962); descrições antigas de PR aberta são históricas. Primeira fatia readonly de inventário/prévia da conta e encerramento empresarial definitivo na [PR #37 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/37), sem migration/escrita/destruição. Financeiro desconhecido, resolução de agenda e política/estratégia de retenção impedem declarar elegibilidade. [Contrato](../docs/contratos/privacidade/contrato-paralelo-privacidade-2026-10-05.md), [comportamento, evidências e pendências](../docs/evidencias/entrega-privacidade-inventario-2026-10-05.md). Sem merge/publicação desta fatia; produção não verificada.

# Fluxos implementados

## Consulta particular de operações — V1.3

Em Minha conta, consultar/atualizar auditoria e mostrar mais apresenta registros particulares disponíveis, inclusive eventos via cliente/worker e cadastros inativos. Recurso tipado/contexto próprio determina acesso; ActorId sozinho não basta. Sem editar/apagar histórico ou expor contatos/segredos/global/empresa. [Contrato](../docs/contratos/auditoria/contrato-auditoria-particular-2026-10-05.md), [83 PostgreSQL/quatro Chromium/review aprovados](../docs/evidencias/entrega-auditoria-particular-2026-10-05.md), código `f8ee4f0`, PR #39 draft; CI/composição pendentes, sem integração/publicação.

## Continuidade cloud — 02/10/2026

Main `66df678` integra PR #35, com merge e CI pós-merge confirmados por API; a branch de continuidade acrescenta G1.2 propostas futuras, correção de cancelamento concorrente, G2.1 revisão durável/pessoas diferentes e exportação pessoal de formato 2. [Entrega/matriz/evidências atuais](../docs/evidencias/entrega-retomada-cloud-2026-10-02.md), [demo](../docs/qualidade/roteiro-demo-academica-v2.md), [decisões de hospedagem/IA](../docs/propostas/decisoes-hospedagem-ia-2026-10-02.md). [PR #36 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/36) aberta; CI/evidências na entrega. Sem merge/publicação desta rodada; IA real e aceite humano sem comprovação. Unificação/backfill, M3, M4 escrita/resolução/reabertura e demais pacotes continuam abertos. [Contratos G1](../docs/contratos/agenda/plano-retomada-cloud-2026-10-02.md) e [G2](../docs/contratos/agenda/plano-g2-pendencias-clientes-2026-10-02.md), ADR-50/51. Estados abaixo preservam o histórico; “somente local” de PR #35 foi superado quanto à integração e ao CI pós-merge, sem comprovar publicação.

Fonte V1.2 local `2470624`; [validação e demonstração real ainda pendente](../docs/evidencias/relatorio-manha-2026-10-01.md).

Auditoria empresarial V1.2 implementada localmente após plano `18b1500`: dono consulta quem/quando/ação/motivo/referência, continua histórico e atualiza; sem editar/excluir. Desktop/celular verificados por mocks/capturas, API/PostgreSQL real e aceite humano pendentes. [Entrega](../docs/evidencias/entrega-auditoria-empresa.md). Não confundir implementação com publicação.

**M4.1 demonstrado localmente em `6683bbb`**, sem confirmação persistente/publicação; [versão](../docs/evidencias/relatorio-consolidado-rodada-noturna-2026-10-01.md).

M4.1 local: proprietário consulta impacto de uma data em Empresas; atendimentos Agendado e propostas entrando/saindo, snapshots, série, fuso/instante, vazio/erros. Não fecha/cancela/envia avisos. Testada em desktop/celular com API/PostgreSQL reais. [Entrega](../docs/evidencias/entrega-previa-fechamento-data.md); [versão](../docs/evidencias/relatorio-consolidado-rodada-noturna-2026-10-01.md).

Fluxo G1.1 verificado localmente em `45a0d16`; sem PR/publicação.

**G1.1 local:** calendário particular/empresarial oferece Cancelar este e próximos para série futura; prévia lista snapshots/propostas, exige confirmar e preserva anteriores/terminais. Resultado incerto exige conferir calendário. [Fluxo/testes](../docs/evidencias/entrega-cancelamento-series.md). Sem publicação ou edição futura em lote.

Exportação e jornada real da retomada em `99d0a4e`, somente local; [versão verificada](../docs/evidencias/retomada-rodada-noturna-2026-10-01.md).

**Implementado/testado localmente após `9ab1aaf`:** Minha conta → Exportar dados pessoais → download JSON gratuito de perfil, cadastros e agenda particular, com escopo explícito. Senha permanece disponível; erro permite nova tentativa e troca de conta descarta resposta antiga. Download desktop/celular passou com API/PostgreSQL reais. Sem empresas/financeiro, integração ou publicação. [Contrato](../docs/contratos/privacidade/sdd-v2-exportacao-pessoal.md), [commits/evidências](../docs/evidencias/retomada-rodada-noturna-2026-10-01.md).

**Somente na branch local de 01/10:** cadastro contextual sugere revisar contatos coincidentes, sem impedir novo cadastro. Minha agenda oferece resumo e lacunas particulares com janela explícita; alterar contexto/parâmetros descarta o resultado antigo, e erro de IA preserva agenda manual. Inferência real não verificada. [Duplicidades](../docs/evidencias/entrega-alerta-duplicidades-visiveis.md), [assistente](../docs/evidencias/entrega-assistente-agenda-local.md) e [roteiro acadêmico](../docs/qualidade/roteiro-demo-academica-v2.md).

| Fluxo                            | Estado                                                                                                          | Caminho básico                                                                                                                                                                                                                                                                           |
| -------------------------------- | --------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Conta e sessão                   | Publicado                                                                                                       | Gestor convida, pessoa define senha, entra e recupera acesso por link emitido pelo gestor. Sessão pode ser revogada.                                                                                                                                                                     |
| Particular                       | Publicado                                                                                                       | Atuação cadastra cliente/serviço; Agenda mostra compromissos, cria, propõe outro horário para aceite do cliente, cancela, conclui ou registra falta.                                                                                                                                     |
| Série                            | Publicado                                                                                                       | Prévia mostra datas/conflitos; confirmação revalida e grava todas as ocorrências escolhidas. Edição futura em lote ainda falta.                                                                                                                                                          |
| Cliente sem conta                | Publicado                                                                                                       | Link exclusivo consulta e cancela um atendimento. Compartilhamento por WhatsApp é manual.                                                                                                                                                                                                |
| Empresa                          | Publicado para teste interno                                                                                    | Criar empresa/espaço; convites para contas existentes ou novas por link manual, aceite/recusa/revogação e funções por vínculo. Dono pode propor e aceitar atuação profissional; espaços e políticas são mantidos pela interface. Operação exige assinatura ou piloto ativado pela CLI.   |
| Comunicação                      | Publicado para teste interno                                                                                    | Agenda cria confirmação/lembretes na fila; processador captura na caixa local; tela autorizada mostra estados, falha, reenvio e correção. Nenhum e-mail chega ao cliente.                                                                                                                |
| Proposta de horário              | Publicado para teste interno                                                                                    | Equipe oferece alternativa e aviso local; cliente aceita/recusa pelo link, original fica válido até o aceite. Revogação e expiração liberam a alternativa. A rota direta antiga responde 409.                                                                                            |
| Transferência empresarial        | Publicada para teste interno                                                                                    | Proprietário/`AgendaGerir` propõe profissional/espaço de destino compatível; cliente compara e aceita pelo link. Mesmo atendimento e preço/duração, origem preservada no histórico.                                                                                                      |
| Alteração dos horários do acordo | Integrada à `main`; não publicada                                                                               | Dono propõe escala completa, profissional compara/aceita; reservas futuras afetadas devem ser resolvidas antes da nova vigência. Railway pausou deploys, e a API publicada continua na versão anterior.                                                                                  |
| Saída do vínculo                 | Integrada em `fc7eb0b` pela [PR #33](https://github.com/emmanuelulb/app-agendamentos/pull/33); fora da produção | Profissional pede data, dono aprova/recusa; data aprovada bloqueia novas reservas sem apagar as antigas. Worker encerra automaticamente na data ou depois, apenas com resolução explícita de todos os afetados; horário passado e proposta pendente não resolvem atendimento `Agendado`. |

Exemplo de demonstração: entrar, cadastrar um cliente e serviço particulares, escolher data futura, criar atendimento, conferir conflito em tentativa simultânea, gerar link e cancelar como cliente em janela isolada. Para empresa, usar **somente uma empresa de demonstração autorizada**, ativar piloto pela operação e seguir convite → aceite → cadastro → atendimento. Não habilitar assinatura fictícia.

**Não afirmar como publicado:** envio/verificação real de e-mail, alteração de acordos, saída de vínculo, ausência, fechamento, financeiro, assinatura real ou nova IA. Cada um aparece em [[08 Roadmap]].

**Gestão publicada:** a tela Empresas permite ao dono propor seus próprios períodos e aceitá-los em Convites recebidos, manter espaços e alterar catálogo/política da agenda conforme sua permissão. O serviço protege conflitos e compromissos. Uma conta sintética concluiu reserva do próprio dono no domínio público; depois a reserva foi cancelada e o piloto desativado.

**Cadastro publicado:** para pessoa sem conta, o dono informa nome/e-mail/papel/períodos e copia link manual. A página pública mostra acordo e validade; a pessoa define senha, entra e aceita ou recusa em Convites recebidos. O domínio público percorreu a jornada com dados sintéticos, inclusive reemissão e invalidação do link anterior. Não há envio nem verificação real de e-mail.

Fontes: [guia de demonstração da v2](../docs/evidencias/entrega-v2-interna.md), [gestão empresarial](../docs/evidencias/entrega-gestao-empresarial.md), [cadastro por convite](../docs/evidencias/entrega-cadastro-pelo-convite.md).

## Permissões financeiras A1 — composição em revisão

Equipe e permissões apresenta as nove funções delegáveis existentes, com as quatro financeiras agrupadas e aviso de despesas/exportação empresariais ainda em preparação. Não cria esses fluxos nem concede autoridade A2. [Fonte #81](https://github.com/OGabrielcm/app-agendamentos/pull/81), [estado e gates atuais](../PROGRESS.md).

A F2 candidata permite ao titular registrar despesa particular com direito pago vigente e marcar o pagamento mesmo após o fim do ciclo. Histórico não é compartilhado com a empresa; inventário financeiro completo e totais ficam fora. [Contrato F2](../docs/contratos/financeiro/contrato-f2-despesa-unica-2026-10-14-v0.3.md), [fonte #83](https://github.com/OGabrielcm/app-agendamentos/pull/83) e [gates](../PROGRESS.md).
