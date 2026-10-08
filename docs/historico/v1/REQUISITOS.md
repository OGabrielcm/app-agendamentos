Fonte histórica: [a92f7ff / REQUISITOS.md](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/REQUISITOS.md). Texto/evidências pertencem ao contexto de origem; produto e procedimentos atuais estão no [índice](../../README.md). Os endereços locais foram reconciliados sem renovar o aceite da origem.

# Levantamento de Requisitos — app-agendamentos

> Contrato do MVP original para funcionalidades ainda não migradas. O [PRD v2](../../../PRD-v2.md) e as [regras aprovadas](../../produto/regras-negocio-v2.md) prevalecem para a evolução por etapas descrita no [plano](../transicao-v1-v2/plano-implementacao-v2.md).

> Requisitos funcionais e não funcionais do Sistema de Agendamento de Serviços, extraídos do PRD e das decisões técnicas já fechadas em [SDD.md](SDD.md) e [ADR.md](../../../ADR.md). Cada requisito é específico deste sistema — nenhum item genérico foi incluído.

**Revisão de 2026-09-05:** RF10 consolida permissões já previstas; RF11–RF14 incorporam as decisões aprovadas por Gabriel (ADR-10). RNF10 especifica a proteção técnica dessas regras (ADR-11). O arquivo `REQUISITOS.pdf` preserva a versão anterior; este Markdown é a versão vigente e o PDF ainda não foi reemitido.

## Requisitos Funcionais

**RF01 – Cadastro de prestadores**
O sistema deve permitir que o atendente cadastre, edite e remova prestadores de serviço, informando nome e status (ativo/inativo). Um prestador inativo não pode receber novos agendamentos. Exclusão e inativação seguem RF11.

**RF02 – Cadastro de serviços e disponibilidade**
O sistema deve permitir que o atendente cadastre, edite e remova serviços, definindo nome, duração em minutos, se o serviço exige vínculo com um profissional específico (`RequerPrestador`) e a disponibilidade do serviço por dia da semana (horário de abertura, horário de fechamento e se o serviço funciona naquele dia), além do status ativo/inativo do cadastro. Alterações, inativação e exclusão seguem RF11–RF12.

**RF03 – Cadastro de clientes**
O sistema deve permitir que o atendente cadastre e edite clientes informando nome, telefone e status ativo/inativo, sem exigir conta de acesso para o cliente. Exclusão e inativação seguem RF11.

**RF04 – Criação de agendamento**
O sistema deve permitir que o atendente crie um agendamento escolhendo cliente, serviço e data, selecionando um horário dentre os calculados automaticamente a partir da disponibilidade do serviço naquele dia da semana, e vinculando um prestador quando o serviço exigir. Nesse caso, o prestador é selecionado antes da consulta de horários. Sem exigência de prestador, o vínculo deve ser nulo; cliente, serviço e prestador selecionados devem estar ativos.

**RF05 – Prevenção de conflito de horário**
O sistema deve impedir a criação de dois agendamentos ativos cujos intervalos de horário se sobreponham: (a) para o mesmo prestador, quando o serviço exigir profissional vinculado; (b) entre quaisquer agendamentos sem prestador vinculado, independentemente do serviço, quando o serviço não exigir profissional.

**RF06 – Cancelamento e reagendamento**
O sistema deve permitir que o atendente cancele um agendamento existente ou o reagende para um novo horário disponível. Um agendamento cancelado deve liberar o intervalo de horário para novo uso. Reagendamento mantém cliente e serviço, cancela o original e cria a substituta atomicamente; uma falha preserva a reserva original. Estados permitidos seguem SDD §6.5.

**RF07 – Visualização da agenda**
O sistema deve exibir a agenda de agendamentos de um dia específico, com opção de filtrar por prestador para o atendente. Prestador autenticado consulta somente a própria agenda, incluindo histórico, sem permissões de escrita (RF10).

**RF08 – Cálculo automático de horário de término e validação de janela**
O sistema deve calcular automaticamente o horário de término do agendamento (`hora_fim`), somando a duração do serviço ao horário de início, e deve impedir que um agendamento seja criado fora da janela de disponibilidade do serviço naquele dia da semana.

**RF09 – Autenticação de acesso**
O sistema deve permitir o acesso apenas a usuários autenticados (atendente ou prestador), por meio de login com credenciais (e-mail/usuário e senha).

**RF10 – Permissões por papel**
Atendente administra cadastros e agendamentos; Prestador apenas lê sua própria agenda. O servidor deve impedir escrita por prestador e consulta da agenda de outro profissional, mesmo com requisição manual fora da interface.

**RF11 – Preservação de histórico e inativação**
Cliente, serviço e prestador só podem ser excluídos definitivamente sem qualquer agendamento vinculado, inclusive cancelado/concluído, e respeitando outros vínculos. Cadastros com histórico podem ser inativados, desde que não tenham reservas futuras em estado Agendado. Reservas futuras precisam ser resolvidas antes da inativação. Cadastros inativos continuam visíveis no histórico e não podem participar de novas reservas; reativação é permitida.

**RF12 – Alterações de serviço e disponibilidade**
Alterações de duração ou de exigência de prestador são bloqueadas enquanto houver reservas futuras do serviço. Nome e preço continuam editáveis. Horários/vínculos de reservas existentes não são recalculados. Reduzir ou desativar uma janela semanal mantém o comportamento já previsto: cancelar atomicamente os agendamentos futuros afetados e retornar sua lista para contato manual. Não cancelar automaticamente atendimentos já iniciados.

**RF13 – Regras temporais e conclusão**
Agendamentos novos e destinos de reagendamento devem começar no futuro e terminar no mesmo dia, no fuso único configurado para a unidade. Duração deve ser inteira e positiva, a janela deve ter abertura anterior ao fechamento e o início deve pertencer à grade do serviço. O atendente marca manualmente o estado Concluido somente após o horário final. Concluídos não podem ser cancelados ou reagendados; agenda passada permanece consultável.

**RF14 – Provisionamento administrativo de contas**
Primeiro atendente e demais usuários são criados por procedimento administrativo documentado, usando Identity, sem senha fixa no código. A conta de prestador vincula um cadastro de prestador existente. Cadastro público e tela/API de gestão de usuários ficam fora do MVP.

---

## Requisitos Não Funcionais

**RNF01 – Integridade sob concorrência**
O sistema deve garantir, mesmo com múltiplas requisições simultâneas tentando o mesmo horário, que dois agendamentos com intervalos conflitantes nunca sejam salvos ao mesmo tempo. Essa garantia é implementada por uma constraint de exclusão a nível de banco de dados (PostgreSQL, `EXCLUDE USING gist`), e não apenas por validação na camada de aplicação — ver SDD §6.

**RNF02 – Segurança de autenticação**
O acesso ao sistema deve ser controlado por token de autenticação (JWT), com senhas de usuário armazenadas de forma segura (hash via ASP.NET Core Identity). Todos os endpoints de negócio da API, exceto o de login, devem exigir um token válido no cabeçalho da requisição. Health checks sem dados de negócio são exceções de infraestrutura (ADR-13).

**RNF03 – Revalidação no servidor**
Todo horário de agendamento selecionado pelo atendente deve ser revalidado no servidor no momento de salvar; o sistema não deve confiar apenas na lista de horários disponíveis previamente calculada e exibida ao cliente.

**RNF04 – Clareza nas mensagens de erro**
O sistema deve retornar mensagens de erro de negócio compreensíveis (ex.: "horário indisponível para este prestador"), num formato padronizado que as distinga de erros técnicos internos, para orientar corretamente o atendente durante o uso.

**RNF05 – Portabilidade de hospedagem**
O backend deve ser executável em ambiente containerizado, compatível com a plataforma de hospedagem Railway (junto com o banco PostgreSQL); o frontend deve ser hospedável de forma independente na Vercel, comunicando-se com o backend via HTTP.

**RNF06 – Manutenibilidade da arquitetura**
O backend deve seguir uma arquitetura em camadas (Controller → Service → Repository) com interfaces bem definidas entre elas, permitindo que cada camada seja compreendida, testada e modificada isoladamente — ver ADR-01.

**RNF07 – Testabilidade da regra de concorrência**
A garantia de não sobreposição de horários deve ser validada por testes automatizados de integração executados contra um banco de dados PostgreSQL real (não simulado), incluindo um teste que dispara duas requisições concorrentes para o mesmo horário e verifica que exatamente uma delas é aceita.

**RNF08 – Compatibilidade de banco de dados**
O sistema depende do banco de dados PostgreSQL com suporte à extensão `btree_gist`, necessária para a constraint de exclusão que garante a regra de não sobreposição (RNF01).

**RNF09 – Desempenho no cálculo de disponibilidade**
O cálculo dos horários disponíveis de um serviço numa data deve responder em tempo hábil para uso interativo pelo atendente, considerando o volume de agendamentos esperado para uma única unidade de atendimento (dezenas de agendamentos por dia, não milhares).

**RNF10 – Consistência entre configuração e reserva**
A criação/reagendamento concorrente à alteração de disponibilidade, duração, exigência de prestador, inativação ou exclusão de cadastro não pode deixar uma reserva futura inválida. As validações e escritas envolvidas devem compartilhar a fronteira transacional definida em SDD §6.4, com tratamento de falhas de concorrência sem expor detalhes de banco.

---

## Rastreabilidade

RF01–RF09 e RNF01–RNF09 preservam a base anterior, atribuída ao PRD pelos documentos originais; o PRD externo não foi revalidado nesta rodada. RF10 consolida o papel de prestador já descrito em docs/fluxo-telas.md. RF11–RF14 incorporam as cinco decisões aprovadas por Gabriel em 2026-09-05 e a cascata já definida no SDD. RNF10 é o detalhamento técnico necessário para proteger essas regras. Ver ADR-10/11 e [matriz de aceite](criterios-aceite.md).


## Evolução aprovada — E1/E2 (08/09/2026)

RF15 — Assistência por IA local: interpretar pedido de um novo atendimento em português, esclarecer dados ausentes/ambíguos, consultar disponibilidade real e preencher formulário. A escrita continua exigindo confirmação humana e validação do servidor. IA remota adiada pelo usuário.

RF16 — Gestão de contas: gestor autorizado convida, vincula prestador, bloqueia/desbloqueia e fornece link temporário de recuperação. A pessoa define a própria senha. Não remover o último gestor habilitado, nem conceder gestão automaticamente a atendentes antigos. Essa evolução amplia explicitamente RF14, cujo texto anterior descreve o MVP original.

RF17 — Sessão do navegador: recarga preserva acesso dentro da validade absoluta de quatro horas; logout, bloqueio e troca/recuperação de senha revogam os acessos correspondentes. JWT não é gravado no storage do navegador. Cookies de sessão exigem proteção contra requisições de outra origem.
