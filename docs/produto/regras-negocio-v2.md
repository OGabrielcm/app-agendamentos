# Regras de negócio v2 — descoberta consolidada

> Estado: descoberta de produto concluída e aprovada. Este documento não substitui sozinho o PRD, o SDD ou a arquitetura atuais; reconciliar esses contratos por etapa de implementação.

Fechamento aprovado em 23/09/2026; análise da implementação e ordem de trabalho em [../evidencias/revisao-final-regras-v2.md](../evidencias/revisao-final-regras-v2.md).

## Nota de escopo — 21/10/2026

Decisão de Gabriel em [ADR-79](../../ADR.md#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge): foco atual somente no profissional autônomo. Empresa, dono, atendente, vínculos, M2, A2, transferência, escala, comunicação e planos empresariais ficam congelados na interface, sem abrir novas frentes. As regras e contratos abaixo são preservados; esta nota não apaga nem muda a autorização, os bloqueios ou os dados existentes do backend.

Modo profissional é aplicado por etapas apenas na interface, com `VITE_PROFESSIONAL_MODE=false` por padrão; false mantém a interface atual. Remarcar usa proposta e link do cliente já existentes. Remarcar direto fica para mudança futura de backend revisada por Codex. PRs #97 e #103–#106 ficam congeladas até pedido explícito. Implementação, integração e publicação somente conforme [PROGRESS](../../PROGRESS.md); produção e e-mail externo continuam fechados.

## 1. Visão do produto

O produto atende dois contextos sem exigir identidades separadas:

- **Atuação particular do autônomo:** agenda, clientes e, no plano pago, financeiro próprios.
- **Operação de uma empresa:** empreendedor, profissionais vinculados, atendentes, espaços físicos, agenda empresarial e financeiro da empresa.

A mesma pessoa pode ser proprietária de uma empresa, atuar como profissional nela, trabalhar em outras empresas e manter atividade particular. Cada contexto preserva sua privacidade.

Públicos principais incluem barbearias, salões, manicure, sobrancelhas e cílios, escolas com aulas individuais, clínicas e outros negócios de serviços com horários reservados.

## 2. Contas, planos e contexto

### 2.1 Autônomo

- Pode manter atividade particular e vínculos com várias empresas, desde que os horários não conflitem.
- O plano gratuito permite **30 agendamentos particulares por mês**.
- A agenda avisa ao chegar a 25 agendamentos no mês e explica o limite ao tentar marcar o 31º, decisão de 27/10/2026 ([ADR-88](../../ADR.md#adr-88--avisos-da-cota-e-teste-do-financeiro-no-plano-grátis)).
- O plano pessoal pago tem preço inicial de **R$ 50,00 por mês**, decisão de 19/10/2026 ([ADR-75](../../ADR.md#adr-75--planos-mensais-e-contratação-manual)).
- Atendimentos feitos dentro de empresas não consomem essa cota.
- O calendário unificado é gratuito e reúne os próprios compromissos particulares e empresariais.
- O financeiro pessoal, relatórios e lançamentos de despesas são benefícios do plano pessoal pago. No plano gratuito, ficam liberados como teste nos primeiros 30 dias depois da criação da conta ([ADR-88](../../ADR.md#adr-88--avisos-da-cota-e-teste-do-financeiro-no-plano-grátis)).
- Sem ciclo pago ativo e fora do teste, consulta e novos lançamentos do financeiro ficam bloqueados no servidor; a exportação dos dados continua disponível em qualquer plano.

### 2.2 Empresa

- A empresa sempre usa plano pago.
- Faixas iniciais de capacidade e preços mensais: **5 espaços físicos por R$ 150,00**, **10 por R$ 300,00** e **20 por R$ 500,00**, em BRL. Decisão de Gabriel em 19/10/2026 ([ADR-75](../../ADR.md#adr-75--planos-mensais-e-contratação-manual)).
- Para planos pessoal pago e empresariais, a periodicidade inicial é somente mensal. A contratação é manual: pagamento fora do app e administrador global com `CanManageUsers` atual registra o ciclo. A liberação ocorre em **até 1 dia útil após o pagamento**.
- A vigência mensal conta **um mês de calendário desde a liberação pelo administrador, ajustando ao último dia quando necessário**. O contrato técnico deve representar os instantes e a renovação com as garantias existentes; esta regra não é uma migration nem altera ciclos já registrados.
- Texto da forma de pagamento (PIX e beneficiário) e upgrade/downgrade dentro do ciclo continuam em aberto. A [proposta de contratação](https://github.com/OGabrielcm/app-agendamentos/pull/97) permanece em revisão técnica.
- Espaço significa cadeira, sala ou estação, e não quantidade de contas.
- Uma cadeira usada por pessoas diferentes em turnos distintos continua contando como um espaço.
- O plano empresarial inclui o financeiro pessoal do próprio empreendedor quando ele também atua como autônomo.
- Isso não concede acesso aos dados particulares dos demais profissionais.

### 2.3 Contagem da cota gratuita

- Conta pelo mês em que o atendimento acontece.
- Reagendamento no mesmo mês continua contando uma vez.
- Mudança de mês retira da origem e entra no destino após verificar capacidade.
- Cancelamento libera a vaga.
- Atendimento concluído e não comparecimento continuam contando.
- Uma recorrência que ultrapassar a cota deve mostrar as ocorrências excedentes e permitir escolher quais manter, mover datas ou contratar o plano pago. Não salvar parcialmente em silêncio.

## 3. Papéis e permissões

### 3.1 Empreendedor

- Administra empresa, espaços, vínculos, assinatura, catálogo centralizado, agenda empresarial, financeiro e permissões.
- Pode também atender como profissional com a mesma conta.
- Pode conceder ou revogar funções específicas, individualmente, a atendentes e profissionais.
- A delegação vale apenas naquela empresa e nunca alcança dados particulares nem outras empresas.

### 3.2 Atendente

- Por padrão, atua em clientes, agenda, cancelamentos e propostas de mudança.
- Consulta preços públicos dos serviços para orientar o cliente e criar agendamentos.
- Por padrão, não acessa dashboard, despesas, lucros, comissões, acordos nem pagamentos.
- O empreendedor pode delegar permissões financeiras específicas. A liberação é granular e fica registrada.

### 3.3 Profissional

- Organiza prioritariamente a própria agenda.
- Cria atendimentos para si nos períodos contratados pela empresa.
- Vê somente os clientes ligados aos próprios atendimentos, salvo permissão empresarial adicional.
- Não vê agendas de colegas nem o financeiro geral da empresa sem delegação explícita.

### 3.4 Ações exclusivas do proprietário

Mesmo com permissões flexíveis, apenas o empreendedor pode:

1. transferir a propriedade da empresa;
2. encerrar definitivamente a empresa;
3. administrar a assinatura.

## 4. Calendários, disponibilidade e espaços

- Empreendedor e atendentes autorizados veem o calendário completo da empresa, com filtros por profissional e espaço.
- O autônomo tem calendário próprio unificado, com identificação e filtros por atividade particular e por empresa.
- A empresa nunca vê compromissos particulares ou compromissos em outras empresas.
- Períodos acordados com uma empresa bloqueiam a agenda particular mesmo quando ainda não existe cliente marcado.
- Fora desses períodos, o profissional continua livre para trabalhar por conta própria.
- A mesma pessoa ou o mesmo espaço não podem ter atendimentos sobrepostos.
- Profissionais diferentes podem atender simultaneamente quando usam espaços diferentes.
- O aplicativo não calcula deslocamento nem cria intervalos automáticos de viagem; o profissional escolhe horários viáveis.

### 4.1 Ausência e fechamento

- Reserva de espaço não implica presença obrigatória, salvo condição expressa do acordo.
- Quando o acordo não exige aprovação, o profissional pode bloquear novos atendimentos; a empresa é avisada e os já marcados precisam ser resolvidos.
- Ausência não libera a cadeira para outra pessoa. Não haverá fluxo de empréstimo de espaço nesta versão.
- Ao fechar uma data da empresa, o empreendedor vê os atendimentos afetados e informa uma justificativa.
- Confirmado o fechamento, a data bloqueia novas marcações, os atendimentos são cancelados por fechamento, os clientes recebem e-mail individual e surgem pendências urgentes para remarcação.
- Nova data ou profissional exige aceite do cliente.
- Reabrir a data libera novos horários, mas não restaura cancelamentos anteriores.

## 5. Vínculos, convites e espaços contratados

- O empreendedor convida o profissional por e-mail com função, horários, espaço e condições financeiras.
- Convite válido por 7 dias.
- Enquanto pendente, a cadeira e os períodos propostos ficam reservados para o convite; a agenda pessoal só é bloqueada após o aceite.
- Recusa, revogação ou expiração liberam a reserva.
- No aceite, conflitos são verificados novamente. Um conflito impede o aceite até que o horário proposto ou o compromisso existente seja ajustado.
- Mudanças em horários ou condições do vínculo exigem nova proposta e aceite do profissional.
- O acordo anterior continua valendo até o novo aceite.
- Pessoa sem conta pode criar conta gratuita pelo convite, revisar tudo e aceitar sem assinar plano pessoal.

### 5.1 Encerramento do vínculo

- O profissional solicita saída e informa a data desejada.
- O administrador precisa aprovar porque o vínculo é um acordo entre as partes.
- Após 7 dias sem resposta, o profissional pode pedir análise manual do suporte. Não há saída automática.
- Aprovada a data, novas marcações empresariais a partir dela ficam bloqueadas.
- Atendimentos posteriores já existentes viram pendências para cancelamento ou transferência com aceite do cliente.
- O vínculo só termina quando as pendências futuras forem resolvidas.
- No encerramento, cadeira e bloqueios contratuais são liberados a partir da data de saída.
- A empresa preserva seu histórico; o profissional perde o acesso empresarial e conserva os dados particulares.

## 6. Clientes e cadastros

- Nome, e-mail e celular são obrigatórios.
- Cada empresa tem um cadastro central próprio.
- Cada autônomo mantém cadastros particulares separados.
- A mesma pessoa pode existir em contextos diferentes sem compartilhamento automático de dados ou histórico.
- Profissional sempre pode cadastrar cliente novo ao criar atendimento para si.
- Empreendedor configura se profissionais podem editar dados dos clientes ligados aos próprios atendimentos.
- Empreendedor e atendentes autorizados administram o cadastro empresarial.
- Toda alteração registra autor e horário.

### 6.1 Duplicidade

- Coincidência de e-mail ou celular mostra o cadastro existente como primeira opção.
- A duplicidade não bloqueia um atendimento urgente.
- Quem agenda escolhe explicitamente entre reutilizar o cadastro ou continuar para revisão posterior.
- Possíveis duplicidades ficam como pendência até unificação ou confirmação de que são pessoas diferentes.
- Empreendedor ou atendente autorizado pode unificar registros, escolhendo os dados corretos sem apagar atendimentos nem histórico.

## 7. Serviços e catálogo

- A empresa escolhe entre catálogo centralizado pelo empreendedor ou catálogos administrados por cada profissional.
- Atendente consulta preços, duração e serviços, mas não altera o catálogo.
- Na atividade particular, o autônomo administra o próprio catálogo.
- Cada agendamento conserva o preço e a duração combinados na marcação.
- Mudanças posteriores de catálogo afetam somente novos agendamentos.
- Alterar atendimento confirmado exige proposta ao cliente e nova verificação de disponibilidade.

## 8. Agendamentos e recorrências

Estados do atendimento:

- agendado;
- concluído;
- cancelado;
- não compareceu.

O horário passar não conclui automaticamente; profissional ou atendente autorizado registra o resultado.

### 8.1 Recorrência

- Frequências: semanal, vários dias da semana, a cada duas semanas, a cada quinze dias e mensal.
- “A cada duas semanas” preserva o dia da semana; “a cada quinze dias” usa quinze dias corridos e pode mudar o dia.
- A recorrência termina por quantidade de atendimentos; o sistema calcula a data final.
- Antes de salvar, mostrar todas as datas, horários, quantidade e término.
- Em meses sem o dia escolhido, permitir usar o último dia ou pular o mês.
- Conflito nunca sobrescreve atendimento existente nem muda o dia automaticamente.
- Quem agenda ajusta ou remove somente a ocorrência conflitante.
- Se uma ocorrência for removida, permite confirmar quantidade menor ou escolher outra data para completar.
- Alterações oferecem “somente este atendimento” e “este e os próximos”, com prévia das datas afetadas.
- Link do cliente cancela apenas a ocorrência aberta. Cancelar as próximas exige contato com a equipe.

## 9. Comunicação com o cliente

- Cliente não possui conta completa nem chat dentro do aplicativo.
- Cada atendimento possui página simples por link exclusivo, sem senha, para consultar, cancelar ou responder a proposta.
- O link mostra somente os dados necessários, exige confirmação antes da ação e expira após o atendimento.
- E-mail é automático; WhatsApp é manual, por botão que abre mensagem preenchida e editável na conta do usuário.
- Também haverá atalho de ligação.
- Abrir o WhatsApp não comprova envio, leitura nem aceite.
- WhatsApp automático e API oficial ficam fora desta etapa.

### 9.1 E-mails

- Confirmação imediata da marcação.
- Em série recorrente, confirmação inicial única com todas as datas.
- Lembretes individuais 24 horas e 1 hora antes de cada ocorrência.
- Agendamento próximo recebe confirmação e apenas lembretes cujo horário de envio ainda não passou.
- Cancelamento interrompe lembretes; reagendamento recalcula os próximos.
- Cancelamentos, propostas de mudança e confirmações também geram e-mail.
- Falha temporária gera novas tentativas automáticas.
- Falha persistente cria pendência com opções de reenviar ou corrigir o endereço e reenviar.

## 10. Cancelamentos, faltas e mudanças

- Cliente pode cancelar pelo link, inclusive em cima da hora.
- Dentro da antecedência configurada, o cancelamento é regular; depois, é classificado como tardio.
- Em ambos os casos, libera o horário, avisa responsáveis e aceita justificativa opcional.
- Não há cobrança automática por cancelamento ou falta na primeira versão.
- Cancelamento libera cota gratuita; não comparecimento continua contando porque ocupou a agenda.
- Cancelamento e falta não geram receita nem comissão.
- Cancelamento feito pela empresa ou profissional é urgente a menos de 24 horas por padrão.
- Empreendedor configura o prazo empresarial; autônomo configura o particular.
- Em urgência, além do e-mail, destacar contato manual por WhatsApp ou ligação.

### 10.1 Transferência ou troca de atendimento

- Troca é uma proposta quando o atendimento original ainda puder acontecer.
- O original permanece válido até aceite do cliente.
- Vaga alternativa fica reservada por até 24 horas, sem ultrapassar o atendimento mais próximo.
- Sem resposta, a proposta expira e o original permanece.
- Se houver impossibilidade real de atender, cancelar imediatamente com justificativa e aviso.
- Novo horário ou profissional sempre exige confirmação do cliente.

## 11. Financeiro

### 11.1 Pagamento do cliente

- Pagamento integral somente depois do atendimento.
- Sem sinal, antecipação ou pagamento parcial nesta versão.
- Quem recebeu confirma: profissional quando recebe diretamente; empreendedor quando entra no caixa da empresa.
- Atendente só confirma pagamento se tiver permissão financeira delegada.
- Antes da confirmação, mostrar cliente, serviço, valor e recebedor.
- Marcação incorreta como pago é desfeita com motivo e auditoria.
- Devolução só existe quando dinheiro realmente recebido foi devolvido.
- Pagamento pendente é exceção operacional, não venda fiada.
- Dashboard separa serviços concluídos de valores recebidos; lucro e saldo usam somente recebimentos confirmados.

### 11.2 Acordo entre empresa e profissional

- Pode usar aluguel fixo do espaço, comissão por atendimento ou ambos.
- Aluguel define valor e periodicidade.
- Comissão define percentual e base: serviço concluído ou valor recebido.
- Acertos podem ser semanais, quinzenais ou mensais.
- Condições aparecem no convite e exigem aceite do profissional.
- Alterações valem somente dali em diante e preservam o histórico anterior.
- Pagamentos e acertos são manuais na primeira versão.

### 11.3 Financeiro pessoal pago

- Consolida recebimentos, pendências e despesas particulares e empresariais do próprio profissional, com filtros por contexto.
- Despesas exigem valor, data, categoria e descrição; comprovante é opcional.
- Permite despesa única ou recorrente semanal, quinzenal ou mensal.
- Despesas previstas não reduzem saldo realizado; somente as pagas.
- Insumos, equipamentos, aluguel e investimentos entram como custo financeiro.
- Não haverá controle de estoque.
- Dashboard mostra recebimentos, despesas, pendências e resultado líquido com filtros de período e exportação.

## 12. Assinaturas empresariais

**Atualização de 19/10/2026:** upgrade/downgrade dentro do ciclo está em aberto ([ADR-75](../../ADR.md#adr-75--planos-mensais-e-contratação-manual)). Os itens abaixo sobre upgrade e proporcionalidade preservam a descoberta de 23/09; não autorizam implementar essa fatia na contratação manual atual. Os comportamentos já integrados de direitos e fim de ciclo conservam seus contratos.

- Upgrade entra em vigor após pagamento aprovado.
- Cobrar o valor proporcional do novo plano pelos dias restantes, abatendo o crédito já pago do plano atual pelo mesmo período.
- Na renovação seguinte, cobrar o valor integral do novo plano.
- Se a cobrança falhar, manter o plano atual e não liberar capacidade adicional.
- Downgrade entra em vigor ao fim do período já pago.
- Antes da redução, empreendedor escolhe quais espaços continuam ativos.
- Se não escolher até a vigência, bloquear novos agendamentos e vínculos na empresa até resolver, mantendo acesso à consulta e às pendências.
- Cancelamento empresarial bloqueia novas marcações e convites após o período pago, preservando consulta, exportação e resolução do que já existe.

### 12.1 Registro administrativo A2

Decisões de Gabriel em 15–17/10/2026, registradas em [ADR-70](../../ADR.md#adr-70--registro-de-ciclo-pago-empresarial-exige-administrador-global) e [ADR-71](../../ADR.md#adr-71--correção-a2-conserva-histórico-e-limita-a-vigência-inicial):

- Somente administrador global com `CanManageUsers` atual registra pagamento empresarial já aprovado e administra sua correção. Propriedade e funções financeiras delegadas não concedem esse poder.
- Ciclo errado, inclusive já encerrado, pode ser anulado por um novo fato com motivo obrigatório e substituído pelo registro correto dentro dos limites aprovados, preservando histórico, fatos originais e recebimentos. [ADR-73](../../ADR.md#adr-73--anulação-a2-inclui-ciclos-encerrados).
- Limites iniciais: duração de 1 a 366 dias, início até 15 minutos no passado ou até 90 dias no futuro. Início futuro somente como renovação adjacente ao ciclo vigente, com início igual ao fim dele.
- O A2 integrado conserva o registro do período aprovado e seus limites. Para a nova contratação mensal, preços e vigência seguem a decisão de 19/10 na §2.2; upgrade/downgrade dentro do ciclo permanece em aberto, sem reescrever fatos A2 antigos.

O contrato técnico de anulação, não sobreposição e direitos foi aprovado na [PR A2](https://github.com/OGabrielcm/app-agendamentos/pull/85#issuecomment-6235071864); implementação e seus gates continuam próprios. O contrato e [estado de execução](../../PROGRESS.md) distinguem produto, contrato, implementação e publicação.

## 13. Transferência de propriedade

- Preserva a mesma empresa, histórico, clientes, vínculos, agenda e configurações.
- Destinatário precisa de uma conta, mas não de assinatura empresarial prévia.
- A assinatura pertence à empresa; o ciclo pago acompanha a transferência.
- Meio de pagamento do antigo dono não é transferido.
- Novo proprietário cadastra o próprio meio de pagamento antes da renovação.
- Se possuir outra empresa, cada uma mantém assinatura separada.
- Proposta válida por 7 dias, revogável e sem efeito antes do aceite.
- Antigo dono escolhe se permanece com outra função ou encerra o vínculo.
- Dados particulares nunca são transferidos.
- Se houver cobrança vencida na empresa, o proprietário atual deve regularizá-la antes da transferência. Uma assinatura apenas encerrada, sem débito, não impede a transferência; o novo proprietário escolhe um plano para reativar a operação.
- Uma pessoa pode abrir outra empresa com nova assinatura, inclusive usando a mesma conta. Essa nova empresa começa sem clientes, vínculos, agenda ou histórico da anterior. Abrir outra empresa não elimina cobranças pendentes da operação anterior.

## 14. Privacidade, exclusão, exportação e auditoria

- Usuário pode exportar dados pessoais básicos gratuitamente, inclusive no plano gratuito.
- Relatórios financeiros formatados continuam como benefício pago.
- Antes de excluir conta, resolver vínculos ativos e atendimentos futuros.
- Eliminar ou anonimizar dados particulares sem necessidade de conservação.
- Empresa preserva somente referência profissional mínima: nome profissional, função, período e autoria de atendimentos e lançamentos empresariais.
- Remover telefone pessoal, e-mail de acesso, agenda particular, financeiro pessoal e dados de outras empresas.
- Informar o que foi eliminado, o que foi conservado e o motivo.
- Aplicar política de retenção por finalidade e obrigação aplicável; não guardar indefinidamente sem finalidade.

### 14.1 Auditoria

- Registrar autor, data e alteração em atendimentos, clientes, permissões e correções financeiras.
- Empreendedor vê auditoria da empresa; profissional vê ações que afetam sua agenda.
- Registros não podem ser editados ou apagados individualmente por usuários.
- Após exclusão da conta, preservar somente a referência profissional mínima necessária no histórico empresarial.

## 15. Inteligência artificial

- A implementação atual não é útil nem intuitiva para o usuário.
- Não deve orientar a experiência futura nem entrar na primeira versão reformulada.
- IA permanece prevista, mas será redesenhada depois que contas, permissões, agenda, vínculos, clientes, comunicação e financeiro estiverem estáveis.
- Nenhuma remoção ou alteração no código atual foi autorizada nesta etapa de descoberta.

## 16. Fora do escopo atual

- pagamento, cobrança e repasse automáticos;
- WhatsApp automático por API;
- conta completa ou chat para cliente;
- controle de estoque;
- cálculo de rota ou intervalo automático de deslocamento;
- empréstimo temporário de cadeira durante ausência;
- definição final dos preços dos planos;
- implementação de código antes da reconciliação documental.

## 17. Decisões finais aprovadas

1. **Cliente no mesmo horário:** no mesmo contexto, impedir por padrão dois atendimentos ativos do mesmo cadastro em horários sobrepostos. A empresa pode habilitar exceção para serviços simultâneos em profissionais e espaços diferentes; quem agenda confirma e o sistema audita. O autônomo pode confirmar exceção viável na agenda particular. Conflito do mesmo profissional ou espaço continua sempre proibido. Dados de clientes não são cruzados entre contextos. Suspeita de cadastro duplicado vira pendência sem travar atendimento urgente.
2. **Exceção ao horário contratado:** atendimento empresarial fora do acordo habitual exige aceite do profissional e de pessoa autorizada pela empresa, com revalidação de espaço e profissional no aceite final. É pontual e não muda o acordo recorrente; proposta pendente não confirma reserva.
3. **Mudança de horário do vínculo:** redução ou mudança exige proposta e aceite do profissional. Atendimentos futuros afetados são resolvidos explicitamente antes da nova vigência, com confirmação do cliente para remarcação ou transferência. O acordo anterior permanece até lá.
4. **Aluguel durante ausência:** ausência voluntária não suspende aluguel fixo enquanto o espaço fica reservado. Desconto ou suspensão requer ajuste explícito das partes, válido dali em diante. Fechamento decidido pela empresa cria pendência de acerto manual, sem aplicar automaticamente a regra da ausência voluntária.
5. **Prazo do cancelamento pelo cliente:** valor inicial de 12 horas, editável pela empresa para atendimentos dela e pelo autônomo para os particulares. O prazo classifica regular ou tardio, mas não impede cancelar nem cria multa automática.

6. **Exceção M2 fora do acordo (regra aprovada em 14/10/2026):** exige aceite explícito do profissional do acordo atual e do proprietário atual da empresa; somente o proprietário atual aprova pela empresa. `AgendaGerir`, delegação, papel financeiro e propriedade histórica não substituem esse aceite. A proposta expira no início do atendimento e não reserva nem mantém o horário enquanto aguarda os dois aceites. Qualquer uma das partes pode desistir livremente antes da efetivação. Esta regra específica M2 restringe a formulação geral de pessoa autorizada no item 2.
7. **Primeira despesa F2 (regra aprovada em 14/10/2026):** a primeira fatia cobre despesa única no financeiro pessoal. O próprio titular registra a despesa e a marca paga. O valor é positivo, em BRL/centavos, e a data informada é a de ocorrência, não a do pagamento. Categoria e descrição são obrigatórias; comprovante continua opcional. Como já previsto em §11.3, somente despesa paga reduz o realizado. O lançamento permanece no histórico pessoal do mesmo titular após sair da empresa, sem dar à empresa, ao proprietário, a colegas ou a terceiros acesso ao lançamento. Isso não decide exclusão de conta nem prazo de retenção.

As premissas de execução e os critérios para a primeira etapa foram aprovados junto do [pacote de revisão](../evidencias/revisao-final-regras-v2.md) e dos [cenários de aceite](criterios-aceite-v2-fundacao.md). Preços, provedor de cobrança, prazos jurídicos de retenção e desenho futuro da IA permanecem decisões das etapas correspondentes, sem travar a fundação.
