# Plano da rodada noturna - 01/10/2026

**Referência de aplicação M4.1:** `6683bbba0d8ea77cfbbc3da051d3efdc8a50f826`, local/testada, sem integração/publicação. Fechamento posterior apenas fixa referências; o checkpoint `3772ec9` continua no histórico.


Atualização M4.1 após checkpoint preservado `3772ec9`: [plano M4 antes do código `7abab93`](../contratos/agenda/plano-m4-fechamento-data-2026-10-01.md) e [prévia readonly da data implementada/testada](../evidencias/entrega-previa-fechamento-data.md), sem fechamento persistente. Passagem final 30 unitários/203 PostgreSQL/8 frontend/23 Chromium simulados/6 reais/3 avaliador sintético. M4.2-4 continuam planejados; contratos indispensáveis são Agendado iniciado, remarcação após cancelamento, resolução de pendência e invalidação/aviso de proposta entrando na data sem cancelar o original. [Relatório consolidado atual](../evidencias/relatorio-consolidado-rodada-noturna-2026-10-01.md). A matriz inicial abaixo é histórica; avanços locais não completam o programa ou IA real.


Continuidade G1.1: [plano específico `0270fcf`](../contratos/agenda/plano-g1-cancelamento-serie-2026-10-01.md) e [cancelamento futuro verificado](../evidencias/entrega-cancelamento-series.md), somente local. Edição/propostas futuras continuam abertas. [Relatório consolidado](../evidencias/retomada-rodada-noturna-2026-10-01.md). A matriz inicial abaixo é histórica; o programa não foi reduzido.


Atualização da retomada: [V1 exportação pessoal](../contratos/privacidade/sdd-v2-exportacao-pessoal.md) implementada/testada localmente; [QA Windows](../qualidade/qa-ui-windows.md) e duas jornadas desktop/celular com API/PostgreSQL reais aprovadas para duplicidade, agendamento manual com IA desligada, snapshot do catálogo e download. [Relatório atual](../evidencias/retomada-rodada-noturna-2026-10-01.md). A matriz inicial e os gates da primeira rodada abaixo preservam sua data; o programa e a inferência real continuam abertos.

Estado: fechamento local verificado, conforme [relatório da rodada](../evidencias/fechamento-rodada-noturna-2026-10-01.md). Base funcional conferida: `main 78891ef1f54d823bb0292a0c234d82f33d574742`, checkout isolado `app-agendamentos-noite`, branch `feat/gabriel-rodada-noturna`; o relatório identifica os gates e artefatos locais. Este documento detalha todos os recortes do [roadmap aprovado](roadmap-execucao-v2.md); inferência real e IA empresarial permanecem abertas, sem declaração de publicação, programa concluído ou aceite AV2.

## 1. Objetivo, prioridade e limites da rodada

Preparar uma entrega acadêmica demonstrável que preserve as funcionalidades prometidas, evidencie sua relação com os requisitos interdisciplinares e inclua IA real local para resumir a agenda e explicar períodos livres, somente de leitura. Avançar nas partes independentes enquanto decisões de produto e condições do ambiente permanecem abertas. O planejamento cobre o programa completo; sua extensão não é uma promessa de concluir todos os recortes em uma noite.

O guia acadêmico foi fornecido e lido pelo coordenador, que confirmou os critérios de **solução funcional com o escopo prometido e integração interdisciplinar, IA real integrada, documentação/evidências organizadas e demonstração/defesa**. O contexto é ADS/Tópicos Integradores, Joseph Donald, AV2, guia de 11 páginas e equipe de até três integrantes. Este autor não fez leitura direta do original; usa os critérios confirmados pelo coordenador. A disponibilidade do guia não bloqueia implementação. Não há prazo exato ou deploy público exigido confirmados; pesos e timing não são inventados. Os vínculos entre conceitos e requisitos abaixo são propostas de rastreabilidade, sem atribuir disciplinas exatas ao guia.

A prioridade acadêmica organiza a execução e a demonstração; não remove requisitos de produto. Uma pendência continua na matriz mesmo quando não cabe na primeira demonstração. Um cenário executado localmente comprova aquele ambiente e versão, não publicação, envio de e-mail ou uso em dispositivo físico.

Autorização específica desta rodada: código, testes, documentação e commits locais pelo coordenador. **Push, abertura de PR, merge, deploy, migrações de produção, custos, novas credenciais ou alterações de permissões e mensagens externas estão fora da autorização.** Leitura ou exposição de segredos continua proibida; o helper Git existente está autorizado para autenticação no repositório do projeto, sem inspecionar seus segredos. Esta restrição da sessão prevalece sobre a autonomia de merge registrada anteriormente em `AGENTS.md`. O coordenador reconcilia `PROGRESS.md`, changelog, README e vault no fechamento.

Não inventar preços, política de retenção, metas de negócio, desenho de UX ou confirmação humana. Fluxos com decisão indispensável podem receber inventário, critérios e alternativas documentadas; a implementação da escolha depende de decisão registrada. Preservar os contratos aprovados e a [fonte visual](../../DESIGN.md).

## 2. Fontes e precedência

| Fonte | Aplicação nesta rodada |
| --- | --- |
| [AGENTS](../../AGENTS.md), [CLAUDE](../../CLAUDE.md), [padrão documental](../../padroes/documentos.md), [verificação](../../padroes/verificacao.md) | Entrada, continuidade, atualização proporcional, revisão de áreas sensíveis e evidência executada. |
| [PRD v2](../../PRD-v2.md), [regras v2](../produto/regras-negocio-v2.md), [revisão final](../evidencias/revisao-final-regras-v2.md), [ADRs](../../ADR.md) | Produto aprovado; decisões posteriores explícitas prevalecem sobre descrições históricas da descoberta. |
| [Roadmap de execução](roadmap-execucao-v2.md), [PROGRESS](../../PROGRESS.md) | Recortes atuais e evidência histórica; distinguir implementação, integração e publicação. |
| [Arquitetura](../../ARCHITECTURE.md), SDDs e relatórios de entrega ligados abaixo | Contrato técnico por recorte; confirmar sua correspondência com o código antes de implementar. |
| [Vault: início](../../vault-app-agendamentos/00%20Inicio.md), [estado atual](../../vault-app-agendamentos/01%20Estado%20atual.md) | Memória reconciliada; último estado operacional registrado é de 29/09, não inspeção desta noite. |
| [REQUISITOS](../historico/v1/REQUISITOS.md), [aceite da fundação](../produto/criterios-aceite-v2-fundacao.md), [plano histórico](../historico/transicao-v1-v2/plano-implementacao-v2.md) | Rastreabilidade RF/RNF e F01-F18; regras v1 substituídas não devem ser reintroduzidas. |

O corte v1 autorizado em ADR-36/37 já ocorreu; não reexecutar exclusões nem restaurar o assistente antigo. RF15 e [assistente histórico](../historico/v1/assistente-ia.md) descrevem a função removida. A orientação posterior de 28/09 em `AGENTS.md` e o roadmap definem a nova função: agenda e períodos livres, sem escrita. Preços, provedor e retenção continuam pendentes; ADR-47 já decidiu o gatilho automático da saída, não sendo uma pergunta em aberto.

## 3. Matriz inicial de estado

Leitura documental na base acima, com hashes conferidos no Git apenas para identificar a base. **“Registrado” significa que a fonte relata a entrega; não significa que este planejador avaliou todo o código ou repetiu os testes.** Antes de cada `/go`, o responsável confere arquivos, contratos e testes pertinentes. “Publicado” abaixo refere-se à última verificação registrada; a produção não foi consultada nesta rodada.

| Recorte do roadmap | Implementado | Integrado | Publicado/verificado | Documentado e fonte | Pendência atual |
| --- | --- | --- | --- | --- | --- |
| Base v2 e corte v1 | Registrado | `5614a97` | Registrado em 28/09 | [Entrega](../evidencias/entrega-v2-interna.md), ADR-36/37 | Validação humana em aparelho físico; preservar identidade/sessão/histórico. |
| Piloto empresarial | Registrado | `5aefd41`, PR #19 | Registrado | [Contrato](../contratos/empresas/sdd-v2-piloto-empresarial.md), [entrega da base/piloto](../evidencias/entrega-v2-interna.md) | Piloto é ativação administrativa auditada, não cobrança ou plano pago concluído. |
| Proprietário, espaços, configurações | Registrado | `a705e08`, PR #21 | Registrado | [Entrega](../evidencias/entrega-gestao-empresarial.md), [SDD](../contratos/empresas/sdd-v2-gestao-empresa.md) | Regressão proporcional quando ausências/fechamento/planos alterarem disponibilidade. |
| Cadastro pelo convite | Registrado | `681e9e5`, PR #23 | Registrado | [Entrega](../evidencias/entrega-cadastro-pelo-convite.md), [SDD](../contratos/empresas/sdd-v2-cadastro-pelo-convite.md) | E-mail não verificado; condições financeiras completas ainda futuras. |
| Comunicação local | Registrado para caixa local | `bb28b1f`, PR #25 | Caixa local registrada | [Entrega](../evidencias/entrega-comunicacao-local.md), [SDD](../contratos/agenda/sdd-v2-comunicacao-local.md) | Nenhum envio externo; retenção da caixa, avisos dos recortes futuros e cobertura de atalhos a conferir. |
| Mudanças/resolução: horário e transferência | Registrado | `07e4298` / `7fad2e3`, PR #27/#29 | Registrado | [Horário](../evidencias/entrega-propostas-atendimento.md), [transferência](../evidencias/entrega-transferencia-atendimento.md) | Transferência entre profissionais limitada ao catálogo centralizado; não inventar substituição de serviço/preço. |
| Mudanças/resolução: escala semanal | Registrado | `c4f7328`, PR #31 | Não; publicação pendente | [SDD](../contratos/empresas/sdd-v2-alteracao-acordo-horarios.md), [checkpoint](../operacao/publicacao-acordo-horarios-pendente.md) | Janela operacional própria; termos financeiros, exceção pontual, ausência e fechamento ainda abertos. |
| Mudanças/resolução: saída | Registrado | `fc7eb0b`, PR #33 | Não; publicação pendente | [SDD](../contratos/empresas/sdd-v2-saida-vinculo.md), [revisão](../evidencias/revisao-saida-vinculo.md), ADR-47 | Publicação separada; resolução explícita e histórico precisam permanecer protegidos nos novos recortes. |
| Manutenção da agenda | Parcial local: alerta de duplicidade entre clientes visíveis; base já tem séries | Sem entrega completa registrada | Não como pacote completo | [Regras](../produto/regras-negocio-v2.md), SDDs de [série particular](../contratos/agenda/sdd-v2-recorrencia-particular.md)/[empresarial](../contratos/agenda/sdd-v2-recorrencia-empresa.md) | 8 testes puros e 4 jornadas Chromium mockados sem retry aprovados pelo coordenador; pendência persistente/unificação e “este e próximos” não implementados. |
| Financeiro e planos | Pendente no roadmap | Sem entrega completa registrada | Não | Regras §§2/11/12 | Pagamentos, correções, despesas, acordos/acertos, dashboard/exportação e ciclo de planos; preços/provedor pendentes. |
| Privacidade e administração | Pendente como pacote; autorização/auditoria de base existentes | Sem pacote completo registrado | Não como pacote completo | Regras §§3/13/14 | Exportação básica, propriedade, encerramento, exclusão/anonimização e retenção definida. |
| Nova IA local | Código de leitura verificado localmente: 19 novos unitários/30 totais, 11 novas integrações/161 totais e 4 jornadas UI mockadas | Sem entrega integrada registrada | Não | [Fechamento](../evidencias/fechamento-rodada-noturna-2026-10-01.md), [AGENTS](../../AGENTS.md), [arquitetura](../../ARCHITECTURE.md) | Reconsulta `sid` corrigida e revisada; inferência real não executada e fase empresarial aberta; protótipo antigo removido. |
| Vault e evidências | Em uso | Versionado na base | Documentação, não funcionalidade publicada | [Início](../../vault-app-agendamentos/00%20Inicio.md), [estado](../../vault-app-agendamentos/01%20Estado%20atual.md) | Reconciliar a cada recorte, preservar fontes e limites, fechar o material acadêmico. |

Não transformar as 11 unidades, 150 integrações, 14 jornadas Chromium e ensaio sintético 22→23→24 registrados na revisão da saída em resultados desta rodada. O último esquema publicado registrado é 22; a base de código contém escala/saída, cujo ensaio foi separado da produção.

## 4. Sequência operacional `/plan` → `/go`

Os nomes expressam a sequência solicitada: primeiro planejar, depois executar o recorte autorizado. Não foram encontrados comandos locais `/plan` ou `/go` no reconhecimento; este plano não cria comandos nem presume que executá-los na interface aciona ferramentas.

1. `/plan`: identificar um recorte da tabela, contrato vigente, arquivos envolvidos, dependências, autorização e critérios observáveis. Inventariar implementação existente para evitar reinício. Registrar ambiguidades reais antes da escolha.
2. Confirmar prontidão: ambiente compatível, massa sintética isolada, testes aplicáveis e método de comparação com baseline. Se uma dependência falhar, registrar bloqueio e executar trabalho independente autorizado.
3. `/go`: implementar uma mudança pequena na branch própria, executar os testes definidos e revisar o diff. Nos serviços de agenda, auth/permissões e concorrência, aplicar revisão de corretude/segurança antes de declarar pronto localmente.
4. Fechar o recorte: ligar critério → comando/caso → resultado → commit/ambiente; registrar testes não executados e motivo. O coordenador reconcilia documentos/vault afetados e prepara commits locais.
5. Revisar arquitetura/dependências ao final de cada fase. A próxima fase exige que suas dependências estejam comprovadas; publicação e entrega externa permanecem gates posteriores.

## 5. Dependências e ordem de trabalho

| Fase | Pequenos recortes | Depende de | Trabalho independente viável |
| --- | --- | --- | --- |
| N0 - prontidão e inventário | N0.1 ambiente; N0.2 matriz de requisitos/código; N0.3 massa/evidência | Base atual limpa e contratos lidos | Planejamento, documentos e leitura do código. |
| A - entrega acadêmica | A1 cobertura RF/RNF; A2 vínculos interdisciplinares; A3 roteiro/demo | N0.2 e critérios do guia confirmados pelo coordenador | Rastreabilidade e roteiro sintético; disponibilidade do guia não bloqueia implementação. |
| I - IA local de leitura | I1 contrato/consulta; I2 modelo real; I3 avaliação/UI/demo | Agenda/autorização atuais; SDK/QA para integração; runtime/modelo local para avaliação real | Inventário, critérios e testes de lógica de disponibilidade, quando ferramenta permitir. |
| M - mudanças e resolução | M1 escala/saída como baseline; M2 exceção pontual; M3 ausência; M4 fechamento | Base de convites/propostas/saída; permissões e concorrência | Critérios/specs antes de alterar serviços compartilhados. |
| G - manutenção da agenda | G1 próximos atendimentos; G2 duplicidades/unificação | Séries/propostas existentes e histórico | Critérios/levantamento; execução sequencial se compartilhar serviços com M. |
| F - financeiro e acordos | F1 recebimentos; F2 despesas; F3 condições/acertos; F4 dashboard | Agenda/resultados e autorizações; F3 interfere em M | Modelo de estados/aceite; não ativar direitos pagos fictícios. |
| P - planos | P1 direitos/limites; P2 mudanças de plano; P3 integração real futura | F e política comercial/provedor para cobrança | Critérios e testes de estados contratados sem cobrar ou contratar. |
| V - privacidade/administração | V1 exportação/auditoria; V2 propriedade; V3 encerramento/conta; V4 retenção | Autorização, resolução de reservas, F/P quando afetados | Exportação básica e inventário de dados; retenção destrutiva aguarda decisão. |
| C - comunicação restante | C1 atalhos/avisos; C2 transporte externo futuro | Eventos de M/G/F/V; transporte exige decisão/autorização | Conferir caixa local e critérios de novos eventos. |
| E - evidências/fechamento | E1 evidências por recorte; E2 docs/vault; E3 ensaio acadêmico | Contínuo; ensaio final usa somente o que passou | Organizar material sem segredos desde N0. |
| O - publicação posterior | Escala/saída e pacote final, smoke/recuperação | Autorização específica, plataforma disponível e backups reais verificados | Manter checkpoint; nenhum ato de produção nesta noite. |

A prioridade desta sessão permite preparar e executar a IA de leitura sobre a agenda estável antes do fechamento de todo o financeiro. Isso não declara financeiro estável nem altera as regras financeiras: a IA não inclui indicadores financeiros. O desenho definitivo de interface é registrado antes de implementado e segue o sistema visual existente; perguntas indispensáveis não impedem inventário/testes independentes.

Não planejar escrita simultânea em arquivos de agenda/convites/DbContext/API compartilhados sem particionamento explícito. Documentação, revisão limpa, inventário de requisitos e casos de avaliação sintéticos podem ser distribuídos sem concorrência de edição.

## 6. Critérios e testes por recorte

Os IDs abaixo são critérios de execução propostos para os recortes já aprovados. Não são novos requisitos de negócio nem resultados obtidos. Antes de codificar, identificar rotas/entidades atuais e registrar o contrato técnico do recorte.

### N0 e A - prontidão e cobertura acadêmica

| ID | Entrega pequena e aceite observável | Verificação necessária |
| --- | --- | --- |
| N0.1 | Toolchain compatível identificada, banco/QA isolado viável, modelo local disponível ou bloqueio explícito. Não alterar `global.json` só para contornar a falta do SDK. | Conferir versões e scripts atuais; relatório com comandos/resultados sem segredos. |
| N0.2 | Cada RF/RNF e F01-F18 recebe mapeamento v2, fonte, fluxo de demonstração e gap. RF v1 substituído é marcado histórico com ADR/contrato sucessor, não descartado sem explicação. | Revisão de código, contratos, migrações e testes por funcionalidade; documentação sozinha não prova cobertura. |
| N0.3 | Massa exclusivamente sintética com particular, duas empresas, profissionais/atendente, permissões distintas, acordos, conflito e série. | Sessões separadas por identidade; banco descartável; inventário sanitizado antes/depois. |
| A1 | Matriz requisito → função → disciplina/conceito → artefato → teste/demo → estado; nenhuma promessa fica sem linha e dono. | Conferir PRD/regras/roadmap e os critérios do guia confirmados pelo coordenador; não inferir pesos/prazo. |
| A2 | Contribuições propostas de engenharia de software, programação/web, banco, segurança, IA e gestão/UX têm exemplos concretos do app. | Arquitetura/ADRs, esquema/transações, isolamento, avaliação real de IA, jornada e participação dos até três integrantes; vincular conceitos ao critério interdisciplinar confirmado, sem inventar disciplinas obrigatórias. |
| A3 | Roteiro executável apresenta problema, público, solução, critérios, demo, dificuldades/resultados e limitações. | Ensaio local com dados sintéticos, evidências abertas e tempo medido; duração e formato final dependem da rubrica. |

### I - IA real local, somente de leitura

| ID | Entrega pequena e aceite observável | Verificação necessária |
| --- | --- | --- |
| I1 | Contrato aceita intervalo/contexto autorizado, resume somente compromissos acessíveis e calcula períodos livres com dados atuais. Explicita fuso, limites do intervalo, duração solicitada quando aplicável e o que significa “livre”. | Casos de intervalos vazios, ocupados, adjacentes, acordo empresarial, proposta reservada, saída/ausência/fechamento quando implementados; comparar com cálculo determinístico. Sem janela definida, pedir esclarecimento, não assumir disponibilidade 24h. |
| I2 | Modelo local real recebe fatos mínimos autorizados e os explica; agenda/banco determinam os intervalos. Saída não pode alterar reserva, convidar, cancelar, enviar mensagem ou acessar outra origem. | Transporte local, limite de recursos/timeout, modelo indisponível, saída inválida e pedido de escrita; mocks cobrem contrato, chamada real comprova inferência. Modelo e licença/capacidade são escolhas técnicas documentadas antes do uso; sem serviço pago ou download presumido. |
| I3 | Usuário percebe contexto/intervalo e limitação de atualização; erro recuperável não impede agenda manual. Resposta com horário inexistente ou fato sem fonte é rejeitada/identificada. | API negativa entre contas/empresas, revogação de vínculo/permissão, conteúdo malicioso de texto, solicitação ambígua, alteração da agenda durante consulta, nenhum log com dados pessoais. Comparar contagens/estados antes/depois para provar ausência de escrita. |
| I4 | Avaliação reprodutível preserva casos, resposta, duração, versão/modelo e resultado; demonstração faz chamada real na máquina local. | Casos sintéticos de resumo, períodos livres, conflitos, vazio, fusos, autorização, pedidos de escrita e modelo desligado. Todos os casos de isolamento/ausência de escrita devem passar; meta de utilidade e limiar de latência são registrados antes da avaliação, sem reutilizar o 18/20 da IA v1. Sem chamada real, manter “avaliação real pendente”. |

“Livre” não é garantia de marcação: criação continua revalidada no servidor/banco. Na empresa não revelar títulos/clientes de compromissos externos; na visão pessoal unificada incluir somente o que o usuário ainda pode consultar. Comparar a disponibilidade produzida com as regras existentes, incluindo reservas temporárias e períodos contratados, antes de apresentar sugestões como válidas.

### M - mudanças, ausência e fechamento

| ID | Entrega pequena e aceite observável | Verificação necessária |
| --- | --- | --- |
| M1 | Escala/saída integradas usadas como baseline: escala antiga até aceite; saída aprovada bloqueia novas reservas e conclui somente na data ou depois com zero atendimentos afetados ainda pendentes. | Regressões focadas de reservas passadas ainda `Agendado`, proposta pendente, transferência aceita, limite >100, dois workers e virada de data; não repetir publicação. |
| M2 | Exceção pontual ao horário contratado exige aceite do profissional e pessoa autorizada da empresa; não modifica acordo recorrente e pendência não confirma atendimento. | Aprovação nas duas ordens, recusa/revogação/expiração conforme contrato a definir, disputa de espaço/profissional, permissão revogada, saída aprovada e reserva criada na disputa. Prazos/UX não definidos exigem decisão antes de implementados. |
| M3 | Ausência permite bloquear novas marcações quando acordo dispensa aprovação, avisa empresa, lista reservas a resolver e preserva cadeira/horários; não suspende aluguel automaticamente. | Permissão/aprovação conforme condição acordada, período/data inválidos, conflitos com novas reservas/séries/propostas, histórico mantido e avisos locais. Regra quando exige aprovação deve ter fluxo/aceite explícito definido. |
| M4 | Dono fecha data após prévia/justificativa; bloqueia novas reservas, cancela por fechamento e cria pendências urgentes/avisos individuais. Reabertura libera novas reservas sem restaurar canceladas. | Atomicidade de cancelamentos/avisos, série/proposta afetada, corrida de criação/reabertura, isolamento, aceite do cliente para novo destino e pendência de acerto manual financeiro. Caixa local não é entrega externa. |

Condições financeiras de convite/acordo são tratadas em F3; saída sem resposta por sete dias é encaminhamento para análise manual, nunca encerramento automático. O pedido aprovado segue ADR-47. Qualquer incompatibilidade entre este plano e um SDD vigente exige reconciliação antes da implementação, preservando a decisão normativa.

### G - manutenção da agenda e cadastros

| ID | Entrega pequena e aceite observável | Verificação necessária |
| --- | --- | --- |
| G1 | Alteração distingue “somente este” e “este e próximos”; prévia enumera datas/impacto e decisão explícita para conflitos/quantidade menor. Não alterar passado/histórico ou confirmação do cliente em silêncio. | Particular/empresa, frequências aprovadas, fim de mês (último dia ou pular conforme escolha), cota por mês, cancelamento/liberação, concorrência, propostas e rollback integral. Registrar como cada ocorrência exige aceite, sem inferir que aceite de uma autoriza a série. |
| G2 | Coincidência de e-mail/celular oferece cadastro existente; urgência pode continuar com escolha explícita e pendência. Pessoa autorizada escolhe campos e unifica ou confirma pessoas diferentes sem apagar atendimentos. | Visibilidade restrita do profissional, isolamento de contextos, normalização segundo contrato, mesmo ID/associações/histórico, vínculos conflitantes e unificações concorrentes; não expor cadastro que a pessoa não pode ler. |
| G3 | Catálogo e snapshots continuam coerentes: alterações só afetam novas reservas; reserva confirmada exige proposta e revalidação. | Regressão preço/duração, catálogos centralizado/por profissional, inativação e histórico. Troca incompatível de catálogo mantém limitação registrada até fluxo aprovado, sem inventar substituição. |

### F e P - financeiro, condições e planos

| ID | Entrega pequena e aceite observável | Verificação necessária |
| --- | --- | --- |
| F1 | Registro integral após serviço mostra cliente/serviço/valor/recebedor; quem recebeu confirma, atendente depende de delegação. Desfazer pago exige motivo/auditoria; devolução só corresponde a dinheiro efetivamente devolvido. | Serviço não concluído, falta/cancelamento sem receita/comissão, dupla confirmação, recebedor incorreto, revogação, concorrência, valores e transação. Pagamento pendente identificado como exceção, sem sinal/parcial/fiado. |
| F2 | Despesa única/recorrente tem valor/data/categoria/descrição; comprovante opcional; prevista não reduz saldo realizado. | Recorrência semanal/quinzenal/mensal, pagamento/correção, isolamento particular/empresa, edição de futuras sem reescrever realizado e payload inválido. Não acrescentar estoque. |
| F3 | Convite/acordo informa aluguel fixo/periodicidade, comissão/base e acertos semanais/quinzenais/mensais; aceite preserva versões e vale dali em diante. Acertos/pagamentos permanecem manuais. | Proposta/aceite/recusa, revogação de leitura financeira, snapshot anterior, base “concluído” versus “recebido”, saída e fechamento; ausência voluntária mantém aluguel enquanto cadeira reservada, desconto só por ajuste explícito. |
| F4 | Dashboard distingue serviços concluídos de recebimentos; saldo/lucro realizado usa só recebido e despesa paga. Visão pessoal paga consolida próprios contextos; exportação formatada conforme direito. | Totais reconciliados com lançamentos, filtros/períodos, correções/devoluções, ausência de dupla contagem, acesso de atendente negado por padrão e isolamento de profissionais. Não inventar metas de negócio. |
| P1 | Particular gratuito conserva cota de 30 por mês do atendimento; empresa não consome cota. Planos 5/10/20 contam espaços, não contas; empresarial inclui financeiro particular do dono, sem dados dos demais. | Remarcação entre meses, cancelamento, concluído/falta, série e concorrência de limites. Direitos reais não são demonstrados como pagos quando só há piloto administrativo. |
| P2 | Downgrade vigora ao fim do pago com escolha de espaços; sem escolha bloqueia novas reservas/vínculos e conserva consulta/resolução. Plano pessoal gratuito conserva consulta/exportação do financeiro antigo, bloqueando novos lançamentos. | Virada de período, escolha ausente/tardia, reservas futuras, reativação, concorrência com convite/agenda e autorização exclusiva do dono. Preços/provedor não necessários para definir/testar o contrato de direitos. |
| P3 | Upgrade só após pagamento aprovado, proporcional com crédito pelos dias restantes; falha mantém plano atual. Cancelamento empresarial bloqueia novas operações após período pago e preserva consulta/exportação/pendências. | Estados de cobrança, datas/arredondamento/duplicidade/idempotência em ambiente de teste aprovado; definir preços/provedor/contrato financeiro antes da integração real. Não contratar, cobrar ou enviar dados externos nesta rodada. |

Decisões de apresentação, centavos/arredondamento, vigências e acesso financeiro devem estar no contrato técnico antes de serem tomadas em código. Testes de domínio com fatos sintéticos não comprovam pagamento processado. Repasses/cobranças automáticos não entram como função entregue na primeira versão.

### V e C - privacidade, administração e comunicação restante

| ID | Entrega pequena e aceite observável | Verificação necessária |
| --- | --- | --- |
| V1 | Exportação pessoal básica gratuita, inclusive gratuito; auditoria consultável segundo contexto/função e imutável ao usuário. | Dados só do titular/contexto permitido, revogação, histórico, nenhum segredo/token, limite de exportação e separação do relatório financeiro pago. |
| V2 | Dono propõe propriedade por sete dias; aceite conserva empresa/histórico/ciclo, sem transferir meio de pagamento nem particular. Antigo dono escolhe função/saída; nova empresa é vazia e não apaga dívida anterior. | Dono exclusivo, destinatário com conta, recusa/revogação/expiração, débito bloqueante versus assinatura encerrada sem débito, aceites concorrentes e isolamento. Fluxo de meio de pagamento depende de P3; não fingir que foi integrado. |
| V3 | Encerramento definitivo exclusivo do dono e exclusão de conta exigem resolução de vínculos/reservas; informar removido/conservado/motivo. Preservar referência profissional mínima na empresa, sem telefone/e-mail de login ou particular. | Inventário antes/depois, vínculos múltiplos, reservas/séries/propostas, histórico financeiro/auditoria, sessões revogadas e tentativa cruzada. Estratégia destrutiva e retenção aguardam política definida e autorização aplicável; nenhuma exclusão de dados reais nesta noite. |
| V4 | Política de retenção por finalidade tem decisão registrada e mecanismos demonstráveis em massa sintética, inclusive caixa local; ausência de finalidade não autoriza guarda indefinida. | Inventário finalidade/dono/acesso/prazo/ação, auditoria de execução, preservação mínima, exportação e restauração isolada. Não escolher prazos jurídicos por suposição. |
| C1 | Eventos novos entram na fila transacional; equipe vê pendências/avisos autorizados, urgência destaca WhatsApp manual editável/ligação quando aplicável. Link cancela só ocorrência aberta, expira após atendimento e pede confirmação. | Reenvio/correção, falha transitória/persistente, série com uma confirmação e lembretes por ocorrência, 24h/1h só futuros, proposta aceita/expirada, cancelamento e reabertura, autorização e texto sem segredos. Conferir atalhos já existentes antes de acrescentá-los. |
| C2 | Transporte externo, quando aprovado, comprova confirmação/lembrete/cancelamento/proposta no destino de teste; caixa local continua explicitamente distinta. | Provedor/consentimento/configuração autorizados, idempotência, endereço não verificado, bounce/falha e recuperação, nenhum dado real no ensaio. Sem envio nesta rodada; API automática de WhatsApp e chat completo continuam fora do escopo. |

## 7. Verificação proporcional e ambiente

Ambiente atualizado com evidências informadas pelo coordenador: clone oficial isolado na base `main 78891ef`, branch `feat/gabriel-rodada-noturna`; SDK portátil `10.0.400` e Node portátil `22.23.3`, com artefatos oficiais e checksums registrados em `task/toolchain` e versões confirmadas por execução. O restore NuGet em modo locked passou. Docker `4.74` tem engine operacional na execução com escalonamento; o `permission denied` anterior era restrição do sandbox, não indisponibilidade do engine. A baseline `main 78891ef` passou build Release com zero warnings, 11 testes unitários e 150 integrações; TRXs em `task/evidence/baseline-unit.trx` e `task/evidence/baseline-integration.trx`. Não reduzir requisito de concorrência a um mock para contornar o banco.

Fechamento local informado pelo coordenador: build Release com zero warnings/erros, `dotnet format --verify-no-changes` exit0, **30 unitários completos (19 novos) e 161 integrações completas (11 novas)** aprovados em 1m46; teste de drift `HasPendingModelChanges` e publish local em `work/qa/publish-noturno` aprovados. Frontend: **8 unitários, build/format e 8 jornadas Chromium mockadas (4 IA + 4 duplicidades)** aprovados com um worker, zero retries, em 19,1s. Avaliador Node `.mjs`: verificação sintática e 3 testes aprovados, incluindo 8 casos HTTP mockados e sanitização. Reconsulta de sessão `sid` corrigida e comprovada para cookie/bearer revogados/expirados e expiração de JWT sem `sid`; duas passagens de revisão aprovadas. O alerta de duplicidade não implementa pendência persistente/unificação. Inferência real não foi executada e IA empresarial segue aberta; testes mockados e publish local não comprovam modelo real, publicação ou aceite acadêmico.

O modelo desta colaboração foi aceito no lançamento por override explícito `gpt-6.1-sol`, reasoning `high`. Isso é distinto da IA local do produto: Ollama não foi encontrado nas duas localizações usuais verificadas e a conexão ao loopback na porta `11434` foi recusada. A inferência real do produto permanece não confirmada e bloqueada pela ausência do serviço local; a aceitação do modelo da colaboração não comprova inferência na aplicação.

Os comandos abaixo são referências do workflow atual. Os gates locais acima foram executados pelo coordenador e estão ligados ao relatório de fechamento; não foram repetidos por este autor documental. Usar resultado e código de saída de cada comando real; aprovação dos gates locais e de testes mockados não comprova inferência real ou publicação.

| Gate | Comando/procedimento de referência | Uso |
| --- | --- | --- |
| Dependências backend | `dotnet tool restore`; `dotnet restore Agendamentos.slnx --locked-mode` | Antes dos gates .NET, sem alterar o SDK do projeto por conveniência. |
| Formatação/build | `dotnet format Agendamentos.slnx --verify-no-changes --no-restore`; `dotnet build Agendamentos.slnx -c Release --no-restore` | Mudanças backend; preservar analisadores. |
| Backend/concorrência | `dotnet test Agendamentos.slnx -c Release --no-build --logger trx --results-directory TestResults` | Seleção focada primeiro; suíte exigida no fechamento de área sensível. PostgreSQL real/Testcontainers para isolamento/persistência/corrida. |
| Drift EF | `dotnet ef migrations has-pending-model-changes --project backend/Agendamentos.Api --configuration Release --no-build` | Mudança de modelo/migration; SQL inspecionado e ensaio no banco sintético com reaplicação e preservação. |
| Scripts | `python -m unittest discover -s scripts/tests -v` | Quando scripts/operação forem alterados; ler resultados e ajustar invocação ao Python disponível. |
| Frontend | Na pasta `frontend`: `npm ci`; `npm run format:check`; `npm run build` | Node 22 e lockfile preservado; escalar somente se risco concreto justificar. |
| Jornada real | Ambiente por `scripts/start-ui-qa.py` conforme documentação vigente; `npm run test:e2e` no frontend | Banco QA isolado, sessões separadas, massa nova; conferir captura desktop/mobile e estados vazio/erro/permissão. |
| IA real | Avaliador novo, com adaptador/modelo efetivamente usados pela v2 | Registrar comando, versão, dataset e resultados quando criado; não executar avaliador v1 histórico. |
| Documentação | `git diff --check`; conferência de links locais e estados/fontes | Alteração só documental não exige repetir aplicação; revisão do conteúdo e dos links é obrigatória. |

Falha de concorrência exige preservar status/corpos sanitizados e investigar; repetir passando não isola a causa. Não suprimir teste, relaxar assertion ou usar retries para declarar correção. Quando uma área sensível muda, comparar o cenário antes/depois e o comportamento anterior que deve ser preservado. Não abrir CI remota por push sem autorização desta sessão.

## 8. Decisões, riscos e bloqueios

| Item | Efeito | Próxima ação autorizada |
| --- | --- | --- |
| Critérios do guia confirmados; prazo exato/timing/pesos não informados | O guia está disponível e foi lido pelo coordenador; implementação segue os critérios confirmados. Aceite AV2 não é presumido. | Executar solução funcional/escopo/interdisciplinaridade, IA real, docs/evidências e demo/defesa; não inventar prazo, pesos ou obrigação de deploy público. |
| Gates locais e correção `sid` aprovados | Release zero warnings/erros, format exit0, 30 unitários/161 integrações, drift e publish local aprovados; frontend 8 unitários e 8 jornadas mockadas/build/format aprovados. Avaliador: sintaxe e 3 testes aprovados; duas revisões concluídas. | Preservar evidências por versão/diff no relatório; avançar avaliação real e fase empresarial sem estender mocks/publish local à inferência ou publicação. |
| Serviço local da IA do produto ausente | Ollama não encontrado nas duas localizações usuais; loopback `11434` recusou conexão. Inferência real do produto bloqueada; modelo da colaboração `gpt-6.1-sol/high` aceito é um contexto distinto. | Preparar runtime/modelo local conforme autorização e capacidade da máquina; medir/avaliar chamada real depois. Seguir contrato, casos sintéticos e demais partes independentes, sem declarar IA real concluída. |
| Semântica de “livre”, entrada/UI e limites de IA | Resposta útil pode inventar janela ou esconder bloqueio. | Contrato antes do código; cálculo determinístico e modelo limitado a explicar dados autorizados; nenhuma decisão silenciosa de UX. |
| Exceção fora do acordo/ausência com aprovação/série futura ainda sem SDD próprio | Estados e aceites não podem ser presumidos. | Especificar critérios derivados das regras; pedir apenas decisão indispensável e seguir partes independentes. |
| Preços/provedor e retenção | Integração comercial e exclusão definitiva não podem ser concluídas. | Inventariar/testar partes independentes com dados sintéticos; não escolher preço/prazo, contratar ou cobrar. |
| Publicação bloqueada anteriormente pelo Railway; escala/saída não publicadas | Branch nova não representa produção; banco ativo registrado em schema22. | Manter checkpoint, sem parar serviço/migrar/deploy nesta rodada; nova janela só após autorização própria. |
| Reservas/propostas/séries/worker compartilham regras | Novas funções podem produzir colisão, vazamento ou perda de histórico. | Recortes pequenos, transação/revalidação no servidor, PostgreSQL real, testes de corrida e revisão independente proporcional. |
| Dados pessoais e material de demonstração | Capturas/exports podem divulgar dados indevidos. | Usar somente massa sintética e evidência sanitizada; não ler `.env*`, dumps, credenciais ou sessões reais. |
| Critério acadêmico versus DoD do programa | Demo parcial pode ser apresentada como produto completo. | Mostrar matriz de estados e gaps; nenhuma redução de requisitos prometidos ou aceite humano inferido. |

## 9. Evidências, demonstração e fechamento

Para cada recorte, registrar uma linha na matriz de evidências com: **ID do critério; fonte normativa; arquivos/rotas; caso e comando; esperado; resultado real; commit; ambiente/toolchain/modelo; caminho do artefato sanitizado; limitações; responsável**. Relatórios de agente e texto de contrato são referências, não substitutos da execução. Evidência privada não deve ser copiada para Git, vault ou apresentação.

Roteiro inicial de ensaio local, a ajustar à rubrica sem inventar duração:

1. Mostrar o problema e a mesma identidade em particular/empresa; demonstrar sessão e isolamento de outra conta/empresa.
2. Cadastrar cliente/serviço sintéticos, criar reserva, observar preço/duração e recusar conflito real; mostrar série/prévia/cota conforme cenário selecionado.
3. Mostrar convite/acordo e proposta de mudança com aceite pelo link do cliente; apresentar escala/saída localmente somente depois dos testes correspondentes, dizendo que não estão publicadas.
4. Mostrar comunicação capturada na caixa local, falha/reenvio e cancelamento sem alegar e-mail enviado; expor limites de atalhos manuais.
5. Executar consulta real da nova IA local com resumo e períodos livres; comparar com calendário, pedir escrita e comprovar que não há alteração. Se o modelo não rodou, declarar este item pendente.
6. Demonstrar novos recortes M/G/F/P/V apenas quando tiverem evidência; manter os demais na matriz como pendentes, sem simular cobrança ou ocultar decisões.
7. Relacionar arquitetura, banco/transações, segurança, testes, IA e decisões às disciplinas confirmadas; apresentar contribuições dos integrantes, evidências e limites.

Saída de cada fase: fluxo observável e falhas tratados, contratos coerentes, testes aplicáveis executados ou bloqueios nomeados, revisão de áreas sensíveis e histórico preservado. O coordenador atualiza documentos afetados e vault, registra evidência no `PROGRESS.md` e prepara commits **locais**. Este plano não fecha esses arquivos por conta própria.

Saída acadêmica: critérios do guia confirmados pelo coordenador atendidos com solução funcional no escopo prometido, interdisciplinaridade rastreável, IA real integrada/avaliada, documentação/evidências organizadas e demonstração/defesa. A disponibilização/leitura do guia não bloqueia implementação; funções obrigatórias ou gates sem prova mantêm o aceite aberto. Não inventar prazo exato, pesos ou exigência de deploy público, nem presumir aprovação AV2.

Saída do programa v2: DoD do [roadmap](roadmap-execucao-v2.md) para todos os recortes, incluindo publicação/verificação e IA real avaliada, ou revisão formal de escopo. A rodada local não satisfaz automaticamente essa condição. Publicação futura precisa autorização, versão candidata, plataforma liberada, backup recente real restaurado/ensaiado, migration do pacote final, smoke, recuperação e monitoramento; o ensaio sintético da saída não substitui o backup real.
