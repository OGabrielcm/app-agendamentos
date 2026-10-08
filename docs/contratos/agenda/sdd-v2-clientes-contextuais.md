# SDD — clientes por contexto, primeiro recorte 1B

Estado: implementação em branch empilhada sobre a fundação 1A. Este recorte cria clientes v2 e uma escolha explícita de atuação na tela. Serviços, reservas, disponibilidade e o calendário ainda usam os cadastros do MVP e serão migrados em etapas posteriores do [plano v2](../../historico/transicao-v1-v2/plano-implementacao-v2.md).

## Propriedade e migração

`ClientesContextuais` é uma tabela nova. Cada linha tem exatamente um dono: `PersonalOwnerId` para a atuação particular ou `CompanyId` para a empresa, garantido por `CK_ClienteContextual_Dono`. `RegisteredById` identifica quem criou o cadastro, e nome, e-mail e celular são obrigatórios. A migração não copia nem atribui clientes antigos: o MVP só guardava nome e telefone e não identifica com confiança empresa, profissional ou e-mail. `Clientes` e os agendamentos anteriores permanecem intactos. Os endpoints legados não leem a tabela nova, e os endpoints v2 não leem `Clientes`.

Na API, o identificador do usuário vem da sessão autenticada; não é aceito do corpo. O identificador da empresa na rota é verificado no banco em cada operação. Leituras e escritas filtram o recurso pelo dono antes de retornar qualquer dado. Outro usuário ou outra empresa não obtém um cliente por conhecer seu UUID; a resposta é 404.

## Acesso empresarial

O proprietário e o atendente ativo com `ClientesGerir` veem os clientes da empresa. O profissional ativo sem essa função vê os clientes dos próprios atendimentos empresariais, independentemente de quem cadastrou o contato. Também vê cadastros que acabou de criar e ainda não estão ligados a nenhum atendimento, para poder marcar o primeiro horário. Um cadastro feito por ele que passe a ter apenas atendimentos de outra pessoa deixa de aparecer. Ele pode cadastrar um novo cliente, mas não alterar o cadastro central. A função `ClientesGerir` pode ser concedida e revogada pelo proprietário para ampliar esse acesso; a verificação consulta o vínculo e a permissão atuais. Nenhum vínculo empresarial dá acesso aos clientes particulares ou de outra empresa.

Revogar `ClientesGerir` do atendente também impede novos cadastros feitos por ele. Isso não retira do profissional a possibilidade de cadastrar um cliente novo para seus atendimentos; o proprietário continua autorizado.

Empresa em rascunho permite ler seus dados existentes, mas não criar ou alterar cliente enquanto `AssinaturaAtiva` for falsa. A implementação de cobrança/ativação não faz parte deste recorte. A atuação particular pode cadastrar clientes sem assinatura empresarial.

## Contratos

As rotas autenticadas `GET/POST /api/v2/particular/clientes`, `GET/PUT /api/v2/particular/clientes/{id}` e as equivalentes em `/api/v2/empresas/{empresaId}/clientes` usam:

- POST: `{ "name": "Maria", "email": "maria@example.test", "mobile": "85999999999" }`;
- PUT: os mesmos campos mais `"active": true|false` obrigatório;
- resposta: `{ "id", "name", "email", "mobile", "active" }`.

POST retorna 201 com Location relativa; GET retorna 200; PUT retorna 200. Entrada inválida recebe 400. Recurso ou contexto alheio, ou profissional sem permissão de alteração, recebe 404. Escrita empresarial sem assinatura ativa recebe 409 `ASSINATURA_INATIVA`. E-mail é normalizado em minúsculas. Não há exclusão física ou unicidade automática de e-mail/celular: a identificação de possíveis duplicidades e sua pendência de revisão serão implementadas no fluxo de clientes completo.

Criação e alteração gravam evento de auditoria na mesma operação, com autor, recurso, data e empresa quando aplicável, sem dados de contato no texto do evento. O frontend oferece escolha entre atuação particular e empresas visíveis e lista/cadastra somente clientes do contexto escolhido. Ele não altera a agenda antiga nem a apresenta como agenda v2.

## Verificação e continuidade

Testes de integração devem exercer as rotas reais e provar separação entre particular, empresa A, empresa B e MVP; função empresarial concedida/revogada; bloqueio de escrita da empresa inativa; entrada inválida; e preservação dos dados legados ao migrar. O teste de interface deve criar contato particular e demonstrar que um rascunho empresarial não o exibe. Migração de produção requer inventário, ensaio com cópia, verificação e plano de retorno separados.

Próximos recortes: contexto nos serviços e reservas, vínculo do cliente ao profissional por atendimento, calendário unificado e regras de conflito. A tela atual é uma escolha de intenção, não a fronteira de autorização; a API continua sendo a autoridade.
