# Levantamento de Requisitos — app-agendamentos

> Requisitos funcionais e não funcionais do Sistema de Agendamento de Serviços, extraídos do PRD e das decisões técnicas já fechadas em [SDD.md](./SDD.md) e [ADR.md](./ADR.md). Cada requisito é específico deste sistema — nenhum item genérico foi incluído.

## Requisitos Funcionais

**RF01 – Cadastro de prestadores**
O sistema deve permitir que o atendente cadastre, edite e remova prestadores de serviço, informando nome e status (ativo/inativo). Um prestador inativo não pode receber novos agendamentos.

**RF02 – Cadastro de serviços e disponibilidade**
O sistema deve permitir que o atendente cadastre, edite e remova serviços, definindo nome, duração em minutos, se o serviço exige vínculo com um profissional específico (`RequerPrestador`) e a disponibilidade do serviço por dia da semana (horário de abertura, horário de fechamento e se o serviço funciona naquele dia).

**RF03 – Cadastro de clientes**
O sistema deve permitir que o atendente cadastre clientes informando nome e telefone, sem exigir conta de acesso para o cliente.

**RF04 – Criação de agendamento**
O sistema deve permitir que o atendente crie um agendamento escolhendo cliente, serviço e data, selecionando um horário dentre os calculados automaticamente a partir da disponibilidade do serviço naquele dia da semana, e vinculando um prestador quando o serviço exigir.

**RF05 – Prevenção de conflito de horário**
O sistema deve impedir a criação de dois agendamentos ativos cujos intervalos de horário se sobreponham: (a) para o mesmo prestador, quando o serviço exigir profissional vinculado; (b) entre quaisquer agendamentos sem prestador vinculado, independentemente do serviço, quando o serviço não exigir profissional.

**RF06 – Cancelamento e reagendamento**
O sistema deve permitir que o atendente cancele um agendamento existente ou o reagende para um novo horário disponível. Um agendamento cancelado deve liberar o intervalo de horário para novo uso.

**RF07 – Visualização da agenda**
O sistema deve exibir a agenda de agendamentos de um dia específico, com opção de filtrar por prestador.

**RF08 – Cálculo automático de horário de término e validação de janela**
O sistema deve calcular automaticamente o horário de término do agendamento (`hora_fim`), somando a duração do serviço ao horário de início, e deve impedir que um agendamento seja criado fora da janela de disponibilidade do serviço naquele dia da semana.

**RF09 – Autenticação de acesso**
O sistema deve permitir o acesso apenas a usuários autenticados (atendente ou prestador), por meio de login com credenciais (e-mail/usuário e senha).

---

## Requisitos Não Funcionais

**RNF01 – Integridade sob concorrência**
O sistema deve garantir, mesmo com múltiplas requisições simultâneas tentando o mesmo horário, que dois agendamentos com intervalos conflitantes nunca sejam salvos ao mesmo tempo. Essa garantia é implementada por uma constraint de exclusão a nível de banco de dados (PostgreSQL, `EXCLUDE USING gist`), e não apenas por validação na camada de aplicação — ver SDD §6.

**RNF02 – Segurança de autenticação**
O acesso ao sistema deve ser controlado por token de autenticação (JWT), com senhas de usuário armazenadas de forma segura (hash via ASP.NET Core Identity). Todos os endpoints da API, exceto o de login, devem exigir um token válido no cabeçalho da requisição.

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

---

## Rastreabilidade

Todos os requisitos acima têm origem direta no PRD (seções 5 e 7) e nas decisões técnicas do [SDD.md](./SDD.md) e [ADR.md](./ADR.md) — nenhum item foi incluído sem relação com o sistema efetivamente especificado para este projeto.
