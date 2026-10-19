Fonte histórica: [a92f7ff / docs/plano-evolucao.md](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/docs/plano-evolucao.md). Texto/evidências pertencem ao contexto de origem; produto e procedimentos atuais estão no [índice](../../README.md). Os endereços locais foram reconciliados sem renovar o aceite da origem.

# Plano de evolução do app-agendamentos

Plano aprovado — 08/09/2026. As sete fases do MVP permanecem concluídas. E1–E5 abaixo compõem uma nova rodada, sem divisão por pessoa. Este documento propõe trabalho futuro; não registra funcionalidades implementadas ou testes já executados dessa evolução.

**Ajuste autorizado na implementação:** IA local real primeiro, sem consumo pago. Publicação de inferência remota adiada por Gabriel para evolução futura. As demais etapas seguem autorizadas.

## Objetivo

Evoluir o MVP para uma ferramenta mais autônoma e confortável para uma equipe de atendimento de uma única unidade, entregando obrigatoriamente uma funcionalidade de inteligência artificial real, integrada e demonstrável.

Requisito confirmado por Gabriel em 08/09/2026: a entrega precisa conter uma funcionalidade com IA dentro do app que ajude o usuário. Não há exigência de modelo específico, treinamento próprio ou outra regra de avaliação.

Premissa: preservar o objetivo de aprendizagem e o sistema interno operado por atendentes. Autoagendamento público, pagamentos e atendimento a múltiplas empresas não são pressupostos desta rodada.

## Ponto de partida

| Já entregue | Oportunidade de evolução |
|---|---|
| Login e perfis Atendente/Prestador | Contas e recuperação dependem de procedimento administrativo |
| JWT mantido em memória | Atualizar a página exige entrar novamente |
| Cadastros, disponibilidade semanal e agenda diária | Melhorar leitura semanal, histórico do cliente e atualização de dados |
| Consulta real de horários e proteção de conflitos no banco | Aproveitar esses serviços em um assistente de IA |
| Publicação Vercel/Railway, testes e restauração de backup comprovados | Automatizar proteção operacional e verificar recuperação periodicamente |
| Validação em Chromium e tamanho móvel simulado | Observar usuários e testar navegadores/dispositivos reais |

A busca por nome e o filtro de cadastros ativos já existem; não são tratados como novas funcionalidades. O modelo atual permite uma janela por serviço/dia, e os serviços sem prestador compartilham a capacidade global prevista nos requisitos. Alterar essas regras exige decisão específica.

As evidências históricas são as registradas na entrega de 08/09/2026: 135 testes backend e 14 cenários consolidados aprovados. Elas serão complementadas por novos testes e não garantem antecipadamente a qualidade das próximas funcionalidades.

## Ordem proposta

| Etapa | Resultado esperado | Prioridade | Dependência | Esforço relativo* |
|---|---|---|---|---|
| E1 — Assistente de agendamento com IA | Requisito de IA funcionando sobre dados reais | Obrigatória para a entrega | MVP atual e definição do acesso ao modelo | Médio |
| E2 — Contas e acesso | Equipe administra usuários e entra sem apoio técnico rotineiro | Alta | Decisão sobre quem administra acessos | Alto |
| E3 — Agenda e uso diário | Operador encontra e organiza atendimentos com menos esforço | Alta | API atual; incorporar achados de uso | Médio |
| E4 — Operação e rastreabilidade | Recuperar dados e diagnosticar falhas de forma repetível | Alta antes de uso real | Serviços publicados; custos definidos | Médio |
| E5 — Validação e entrega demonstrável | Evolução aceita, documentada e reproduzível | Obrigatória para fechamento | Etapas incluídas na versão final | Médio |

*Comparação de complexidade, não estimativa de prazo. E4 pode avançar junto das demais; cada etapa deve receber validação própria antes de publicar. Testes não ficam acumulados para E5.

## E1 — Assistente de agendamento com IA

### Função escolhida

Adicionar ao fluxo do atendente a ação **“Agendar com ajuda da IA”**. O atendente descreve a intenção em português. O assistente transforma o pedido em campos estruturados, pede esclarecimentos quando necessário e ajuda a encontrar horários reais.

Exemplo: “Quero um corte amanhã à tarde com João para a Maria.”

1. A IA identifica serviço, data/período e referências ao profissional/cliente.
2. O servidor resolve essas referências nos cadastros autorizados. Havendo duas Marias ou dois Joões, a interface pede que o atendente escolha.
3. O sistema consulta a disponibilidade pela mesma regra usada no agendamento atual.
4. A interface apresenta até três opções reais, com data e horários explícitos no fuso da unidade.
5. O atendente escolhe uma opção, revisa os dados e confirma.
6. O comando existente revalida disponibilidade e persiste a reserva. Se outra pessoa ocupou o horário, informa o conflito e consulta novas opções.

O componente de IA interpreta linguagem; a API continua sendo a fonte dos horários, permissões e regras. A primeira versão atende somente ao perfil Atendente. O Prestador mantém acesso apenas à própria agenda.

### Entregáveis

- Integração real com um modelo de linguagem, chamada exclusivamente pelo backend, com configuração e chave fora do frontend/Git.
- Contrato de saída estruturada validado pelo servidor: intenção, referências a cadastros, data e preferências de horário. Saída inválida não vira uma operação.
- Consulta a serviços/profissionais/clientes somente no escopo autorizado. Sempre que possível, resolver nomes localmente e enviar ao modelo apenas o contexto mínimo; não enviar telefone nem uma cópia completa da base.
- Tratamento de pedido incompleto, nome ambíguo, data passada, serviço inexistente e ausência de vaga.
- Preenchimento do fluxo atual de revisão/confirmação, evitando duplicar as regras de reserva.
- Limites de tamanho, chamadas por usuário, tempo de resposta e orçamento. Registrar resultado técnico, versão do modelo, consumo e latência sem gravar credenciais ou conversas pessoais completas por padrão.
- Indicação clara quando o assistente estiver indisponível e continuidade pelo formulário manual.

O assistente não recebe ferramenta para criar, cancelar ou reagendar diretamente. A confirmação explícita do atendente continua obrigatória. Instruções inseridas no texto ou no nome de um cadastro não concedem permissões nem mudam as regras do servidor.

### Critérios de conclusão

| Cenário | Resultado exigido |
|---|---|
| Pedido válido | Campos interpretados e opções correspondentes à consulta real |
| Pedido sem cliente/profissional obrigatório | Solicitar informação; não inventar cadastro |
| Nome ambíguo | Pedir escolha entre candidatos autorizados |
| Dia sem disponibilidade | Informar ausência e permitir escolher outro período |
| Horário disputado após sugestão | Retornar conflito e preservar uma única reserva válida |
| Pedido para ignorar regras ou obter dados restritos | Nenhuma mudança de permissão nem exposição indevida |
| Modelo indisponível, resposta inválida ou limite excedido | Falha compreensível; nenhum agendamento automático; formulário utilizável |
| Confirmação ausente | Zero gravações de agendamento |

Montar um conjunto fixo de pelo menos 20 pedidos em português, incluindo variações de linguagem e ambiguidades. Meta inicial proposta: interpretação correta ou esclarecimento apropriado em pelo menos 18/20 casos, com 100% de aprovação nos controles de autorização, disponibilidade e confirmação. Essa meta é um critério a medir, não um resultado obtido.

Separar dois tipos de evidência: testes determinísticos da integração/regras, com respostas controladas, e execução real do modelo no ambiente publicado. Uma simulação isolada não cumpre a demonstração de IA.

### Evidência acadêmica

Entregar uma demonstração de ponta a ponta, diagrama do caminho texto → modelo → consulta → confirmação, explicação da contribuição da IA, conjunto de avaliação com resultados, limitações e registro aproximado de consumo por cenário. O requisito informado é a presença de IA útil no aplicativo; a demonstração deve tornar visível como a interpretação do pedido ajuda a encontrar opções reais.

O provedor/modelo ainda será escolhido por qualidade em português, custo e tratamento de dados. Treinamento próprio não é necessário para o requisito confirmado. A integração deve executar inferência real; respostas fixas apresentadas como IA não atendem à proposta.

## E2 — Contas e acesso

### Entregáveis

- Definir uma permissão de gestão de usuários para o responsável. Proposta: não concedê-la automaticamente a todo atendente.
- Tela para listar contas, convidar Atendente/Prestador, vincular um prestador existente e bloquear/desbloquear acesso.
- Separar o estado da conta do estado do profissional: não receber novas reservas é diferente de perder acesso ao sistema.
- Primeiro acesso e recuperação por mecanismo temporário e de uso único; troca de senha pelo próprio usuário, sem exibir a senha atual.
- Revogar sessões após bloqueio ou recuperação de senha e impedir remoção acidental do último responsável pela gestão de acessos.
- Melhorar continuidade da sessão após recarga, com expiração, encerramento e revogação definidos.

A sessão persistente exige uma decisão de arquitetura compatível com as origens separadas Vercel/Railway e com os navegadores alvo. Validar o fluxo no ambiente publicado antes de consolidá-lo; persistir o token atual no armazenamento do navegador não é o plano proposto.

### Critérios de conclusão

Responsável convida um prestador e ele acessa a própria agenda sem comando administrativo; atendente sem permissão e prestador recebem recusa do servidor ao tentar gerir contas; convite vencido/reutilizado falha; bloquear conta revoga seu acesso; recarga funciona conforme a política de sessão e logout encerra o acesso.

Dependências: decisão de permissão, canal de entrega de convites/recuperação e limites de sessão. A criação da conta responsável inicial continua por procedimento administrativo controlado.

## E3 — Agenda e experiência de uso

### Entregáveis

- Visão semanal, preservando a visão diária e os filtros por profissional/status.
- Representação legível no celular e navegação por teclado, sem depender de arrastar eventos.
- Histórico do cliente com próximos atendimentos e registros anteriores, respeitando as permissões existentes.
- Atualização ao retornar à agenda e ação de recarregar, reduzindo a exibição prolongada de dados antigos. Revalidar sempre ao salvar.
- Orientações no primeiro uso para a sequência prestador → serviço/disponibilidade → cliente → reserva; mensagens de tela vazia que indiquem a próxima ação.
- Comparar o fluxo manual e o assistido por IA, observando se a assistência reduz esforço em pedidos reais.

### Critérios de conclusão

Semana e dia exibem os mesmos registros e estados; a navegação de período não altera o fuso; Prestador continua restrito à própria agenda; histórico não permite alterar registros terminais; testes com dois operadores continuam impedindo dupla reserva.

Consultas por período devem ter limites e retornar somente dados necessários. Paginação/busca no servidor entram quando medições com o volume alvo mostrarem necessidade, e não como substituição gratuita da busca já existente.

### Regras que precisam de validação de necessidade

Feriados, almoço, férias e bloqueios por profissional são candidatos importantes para uso real. Antes de incluí-los, decidir se afetam serviço, profissional ou unidade e o que acontece com reservas já existentes. Essa mudança altera o cálculo e as disputas de disponibilidade; não deve entrar escondida em uma melhoria visual. Se o piloto demonstrar que são indispensáveis, priorizar uma entrega própria com revisão do modelo e testes concorrentes.

## E4 — Operação e rastreabilidade

### Entregáveis

- Automatizar backup, retenção e aviso de falha, com restauração em ambiente isolado verificada periodicamente. Definir quanto dado se aceita perder e quanto tempo a recuperação pode levar antes de escolher frequência e armazenamento.
- Monitorar disponibilidade e erros com destinatário definido. O health check de publicação existente não é monitoramento contínuo.
- Registrar autor, data e mudança nas ações importantes: contas, reservas e alterações de disponibilidade, limitando dados pessoais nos registros.
- Criar ambiente de homologação com dados sintéticos e procedimento de publicação/retorno à versão compatível anterior.
- Separar dados e contas de demonstração dos usados na operação, preservando o histórico necessário.
- Acompanhar armazenamento, custo de infraestrutura e consumo da IA, com limites de gasto definidos.

### Critérios de conclusão

Falha controlada gera alerta acionável; um backup automático restaura e confere o inventário; ações relevantes têm autoria consultável por quem tem permissão; homologação não escreve no banco publicado; limite de IA não interrompe agendamento manual.

Serviços pagos, destinatários de alertas, frequência de backup e políticas de retenção precisam de definição antes de configuração externa. A execução foi autorizada por Gabriel; qualquer contratação ou aumento de plano continua proibido sem autorização específica.

## E5 — Validação final e entrega

- Executar regressão proporcional às mudanças, preservando os testes de concorrência e permissões já existentes.
- Validar Chromium, Firefox e Safari, além de ao menos um celular real disponível; registrar explicitamente o que não puder ser executado.
- Observar pelo menos uma pessoa no papel de atendente e uma no de prestador executando tarefas sem orientação passo a passo.
- Medir conclusão das tarefas, erros, pedidos de ajuda e duração de fluxos manuais/assistidos. Comparar com a linha de base, sem prometer ganho antes da medição.
- Medir a IA com os mesmos casos antes/depois de mudanças de modelo ou instruções, incluindo custo, latência e falhas.
- Atualizar requisitos, decisões, operação e relatórios; preparar instruções de demonstração e dados sintéticos reproduzíveis.
- Publicar somente após critérios obrigatórios aprovados; registrar versão, CI, evidências e limitações. Envio remoto e revisão da branch devem acompanhar a entrega, sem presumir merge automático em main.

Conclusão: a funcionalidade de IA real foi demonstrada, as mudanças incluídas passaram nos critérios de aceite e outra pessoa consegue reproduzir a demonstração a partir da documentação.

## Escopo mínimo caso haja prazo curto

Priorizar **E1 + a parte de E5 necessária para comprovar a IA**, mantendo as proteções operacionais existentes. Isso entrega uma evolução demonstrável sobre o MVP atual. Contas pela interface, semana visual e melhorias operacionais completas formam a sequência seguinte; não declarar essas etapas concluídas se forem adiadas.

Não adicionar nesta rodada, sem necessidade validada: chatbot genérico, diagnóstico clínico, previsão de faltas sem base histórica adequada, pagamentos, aplicativo nativo, autoagendamento público, WhatsApp automático ou múltiplas empresas. O requisito de IA será satisfeito por uma função ligada ao objetivo do sistema.

## Decisões para iniciar a implementação

Já definido: IA útil integrada ao app, sem tecnologia obrigatória.

1. Definir prazo da apresentação e limite de gasto para o modelo/serviços externos.
2. Escolher o modelo após uma prova curta com os pedidos em português previstos para a função.
3. Confirmar, para E2, quem poderá administrar contas e como o usuário receberá seu primeiro acesso.

Recomendação de partida: fechar essas informações essenciais de E1, registrar sua especificação e implementar uma primeira fatia completa — pedido em português, consulta real, escolha e confirmação no fluxo existente. Fazer a demonstração cedo evita descobrir no encerramento que a solução não atende ao requisito da avaliação.

## Fontes locais conferidas

- [Entrega do MVP](entrega-final.md)
- [Requisitos vigentes](REQUISITOS.md)
- [Contas e autenticação](../../contratos/auth.md)
- [Operação](../../operacao/operacao.md)
- [Sessão da interface](../../../frontend/src/app/App.tsx)
- [Agenda atual](https://github.com/OGabrielcm/app-agendamentos/blob/016444f8b9dba9898c00ac87331a7fa179624a13/frontend/src/pages/AgendaPage.tsx)
- [Disponibilidade atual](https://github.com/OGabrielcm/app-agendamentos/blob/016444f8b9dba9898c00ac87331a7fa179624a13/frontend/src/pages/AvailabilityPage.tsx)

Alguns trechos antigos dos documentos de autenticação/operação ainda descrevem fases anteriores; para o estado de publicação, prevalece o registro consolidado da entrega. As recomendações acima são decisões propostas a partir do projeto, não resultados de pesquisa de mercado nem compromissos de prazo.
