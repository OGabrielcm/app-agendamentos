# PRD — evolução do app de agendamentos

Estado: regras de produto aprovadas em 23/09/2026; implementação por fases. Congelado para o MVP do staging sintético em 27/10/2026, conforme o plano das 2 sprints ([avaliação](docs/planejamento/avaliacao-plano-mvp-2026-10-27.md)): mudança de escopo até o MVP exige decisão de Gabriel registrada no ADR. Mudança registrada: avisos da cota e teste de 30 dias do Financeiro no plano grátis ([ADR-88](ADR.md#adr-88--avisos-da-cota-e-teste-do-financeiro-no-plano-grátis)). O [MVP anterior](docs/historico/v1/REQUISITOS.md) permanece como histórico do protótipo. A decisão posterior de Gabriel no [ADR-36](ADR.md) classifica seus dados de domínio como fictícios e autoriza a retirada integral do modelo antigo; a v2 passa a ser o único contrato ativo após o corte.

## Problema e objetivo

O produto atual organiza uma operação interna única. Ele precisa atender o profissional individual e empresas com vários profissionais, espaços e atendentes, sem exigir contas duplicadas nem misturar agendas, clientes e finanças. A pessoa deve saber em qual contexto age; a empresa vê apenas o que acontece nela.

## Usuários e histórias

1. **Profissional autônomo:** mantém agenda e clientes particulares; usa gratuitamente calendário unificado e até 30 agendamentos particulares por mês; plano pago acrescenta financeiro próprio. Atendimentos em empresas não consomem sua cota.
2. **Empreendedor:** possui uma empresa paga, administra 5, 10 ou 20 espaços conforme plano, convida profissionais, define acordos e delega funções. Também pode atender com a mesma identidade e consultar seu particular separado.
3. **Atendente:** organiza clientes e reservas da empresa, consulta preços públicos; funções financeiras estão desligadas por padrão e só são concedidas individualmente.
4. **Cliente:** não cria conta; recebe confirmação e lembretes por e-mail e usa link exclusivo do atendimento para consultar, cancelar ou responder a uma proposta.

## Regras verificáveis

- Identidade única com múltiplos vínculos empresariais; o contexto delimita toda leitura e escrita. A empresa não recebe dados particulares nem de outra empresa.
- A agenda do profissional impede compromisso simultâneo entre contextos sem revelar detalhes externos. Profissional e espaço nunca podem atender dois agendamentos sobrepostos. Espaços distintos podem operar em paralelo.
- Convite e mudança do acordo exigem aceite do profissional; horários são revalidados no aceite. Atendimentos futuros não desaparecem na saída ou redução de horários.
- Cliente tem nome, e-mail e celular obrigatórios em novos cadastros. Cadastro empresarial é compartilhado na empresa, com acesso do profissional restrito aos próprios clientes por padrão.
- Cada atendimento conserva preço, duração, profissional, espaço e condições acordadas na marcação. Pagamento do cliente é integral após o serviço e registrado manualmente.
- Cancelamento pelo cliente é permitido mesmo fora das 12 horas padrão configuráveis; nesse caso é tardio, libera a vaga e notifica responsáveis. Não há multa automática.
- Repetição semanal, várias vezes por semana, quinzenal por semanas, a cada quinze dias corridos e mensal mostra prévia, conflitos e consumo de cota; nenhuma ocorrência é omitida sem escolha explícita.
- A empresa pode delegar funções granulares por vínculo com auditoria. Transferência, encerramento definitivo e escolha da assinatura são exclusivos do proprietário.
- O registro administrativo de pagamento empresarial aprovado e a correção de ciclo exigem administrador global atual. A2 preserva os fatos originais e corrige por anulação em novo fato e registro correto, com os limites iniciais de vigência de [assinaturas empresariais](docs/produto/regras-negocio-v2.md#121-registro-administrativo-a2).

Detalhes normativos, exemplos e exceções aprovadas estão em [regras-negocio-v2.md](docs/produto/regras-negocio-v2.md) e [revisao-final-regras-v2.md](docs/evidencias/revisao-final-regras-v2.md). Os [cenários F01–F18](docs/produto/criterios-aceite-v2-fundacao.md) são o aceite da fundação. Cada entrega posterior deve adicionar critérios próprios antes de implementação.

## Requisitos de qualidade

- Autorização validada pelo servidor e pelo recurso solicitado; negar acesso cruzado mesmo com identificador conhecido.
- Concorrência garantida no banco para profissional e espaço; reservas e séries mantêm integridade sob corrida.
- Migrações preservam contas, sessões, auditoria e dados contextuais. Os cadastros e agendamentos fictícios do protótipo antigo são removidos pela decisão ADR-36, após backup e ensaio isolado; não há atribuição presumida de dados antigos à v2.
- Auditoria registra autor, empresa, ação, recurso e data sem expor dados particulares a terceiros.
- E-mails falhos geram pendência e reenvio; falha de comunicação não apaga atendimento confirmado.

## Fora do escopo inicial

Cobrança e repasse automáticos, API de WhatsApp automático, conta/chat completo do cliente, estoque, cálculo de deslocamento e empréstimo temporário de espaços. Preços de assinatura, retenção jurídica e experiência futura de IA serão decididos nas respectivas etapas. A IA atual não será usada como desenho do novo fluxo.

## Ordem de entrega

Ver [plano de implementação](docs/historico/transicao-v1-v2/plano-implementacao-v2.md). Uma empresa recém-criada pode ser configurada em rascunho; operar ou ativar capacidade paga depende da etapa de assinatura. Nenhuma etapa é considerada concluída apenas por existir modelo ou tela.
