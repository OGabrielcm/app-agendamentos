# Contrato HTTP — MVP de agendamentos

Status em 2026-09-08: os endpoints de login, cadastros, disponibilidade, horários e operações de reserva estão implementados até a fase 4; verificação local concluída. Interface e publicação permanecem posteriores. Complemento normativo do [SDD](../SDD.md), especialmente §§4–8. Procedimento do núcleo em [agendamentos.md](agendamentos.md); a implementação deve continuar respeitando os contratos abaixo.

## Convenções

- JSON camelCase. IDs são UUID; data `YYYY-MM-DD`; hora local `HH:mm`, no fuso da unidade. Preço é decimal não negativo ou nulo, com até duas casas decimais e máximo 9999999999,99. Enums são strings nos valores exatos definidos no SDD.
- Nome obrigatório após trim, até 150 caracteres; telefone obrigatório, até 30 caracteres. Não impor unicidade de nome/telefone nem inferir país. E-mail de login é normalizado pelo Identity. Não devolver senha, hash ou informações internas de autenticação.
- `POST` de cadastro/reserva: 201 + DTO e Location para o GET por ID. `PUT`: 200 + DTO; `DELETE`: 204. Não usar DELETE para cancelar agendamentos.
- Listagens retornam arrays ordenados (cadastros por nome e ID; agenda por início e ID), incluindo inativos para gestão; seletores usam filtro `ativo=true`. Paginação é evolução posterior caso o volume justifique.
- Body não define ID, status de reserva, fim calculado, papel do executor nem identidade autenticada. Campos calculados/protegidos enviados indevidamente são rejeitados com 400, sem sobreposição de entidades por binding.
- Validações de estado e conflito são reexecutadas no servidor dentro da operação transacional. Obter horários livres não reserva um slot.

## Permissões por rota

| Método e rota | Anônimo | Atendente | Prestador |
|---|---|---|---|
| POST `/api/auth/login` | Permitido | Permitido | Permitido |
| GET/POST `/api/prestadores`, `/api/servicos`, `/api/clientes` | 401 | Permitido | 403 |
| GET/PUT/DELETE `/api/prestadores/{id}`, `/api/servicos/{id}`, `/api/clientes/{id}` | 401 | Permitido | 403 |
| GET `/api/servicos/{id}/disponibilidades` | 401 | Permitido | 403 |
| PUT `/api/servicos/{id}/disponibilidades/{diaSemana}` | 401 | Permitido | 403 |
| GET `/api/servicos/{id}/horarios-disponiveis` | 401 | Permitido | 403 |
| GET `/api/agendamentos?data=...&prestadorId=...` | 401 | Toda agenda ou filtro | Somente o vínculo autenticado |
| GET `/api/agendamentos/{id}` | 401 | Permitido | 403 |
| POST `/api/agendamentos` | 401 | Permitido | 403 |
| PUT `/api/agendamentos/{id}/cancelar`, `/reagendar`, `/concluir` | 401 | Permitido | 403 |

Na consulta diária, filtro omitido por Prestador é substituído pelo seu vínculo; filtro diferente recebe 403. Não confiar em restrição visual. Prestador sem vínculo válido não recebe agenda global. A listagem diária já contém os dados necessários à leitura da própria agenda; GET por ID é usado pelo painel do atendente.

## DTOs de cadastro

| Recurso | POST / PUT por ID | Resposta |
|---|---|---|
| Prestador | `{ nome, ativo }` | `{ id, nome, ativo }` |
| Cliente | `{ nome, telefone, ativo }` | `{ id, nome, telefone, ativo }` |
| Serviço | `{ nome, duracaoMinutos, preco, requerPrestador, ativo }` | mesmos campos + `id` |
| Disponibilidade | `{ horarioAbertura, horarioFechamento, ativo }` | `{ disponibilidade, agendamentosCancelados }` |

No POST de cadastro, `ativo` omitido assume true; no PUT os campos são completos/obrigatórios, exceto preço que aceita null. Duração: inteiro de 1 a 1439. Exclusão retorna 409 se houver qualquer agendamento ou outro vínculo impeditivo. `ativo=false` retorna 409 se houver agendamento futuro pendente. PUT do serviço retorna 409 se duração ou `requerPrestador` mudarem com reservas futuras. Alteração somente de nome/preço não aciona esse bloqueio.

O objeto `disponibilidade` da resposta contém `{ id, servicoId, diaSemana, horarioAbertura, horarioFechamento, ativo }`.

Disponibilidade usa PUT por serviço + dia (enum `Domingo` a `Sabado`, sem acentos), criando ou atualizando uma única janela. GET retorna um array desses objetos de disponibilidade, ordenado por dia; dia ausente não funciona. PUT exige abertura anterior ao fechamento, mesmo se inativa. Em atualização, redução/desativação cancela reservas futuras afetadas na mesma transação. A resposta sempre inclui `agendamentosCancelados` como array (vazio quando não houver), com ID, data, início/fim, cliente (ID/nome/telefone), serviço e prestador, para contato manual. Não há DELETE de janela: desativar usa PUT para passar pela cascata.

## Login

`POST /api/auth/login` recebe `{ email, senha }`. Sucesso 200:

```json
{
  "accessToken": "<JWT>",
  "tokenType": "Bearer",
  "expiresAt": "2026-09-05T20:00:00Z",
  "usuario": {
    "id": "<UUID>",
    "nome": "<nome>",
    "papel": "Atendente",
    "prestadorId": null
  }
}
```

`expiresAt` é UTC, calculado a partir da emissão; valor acima é ilustrativo. Senha/e-mail incorretos retornam a mesma mensagem 401 `CREDENCIAIS_INVALIDAS`. Sem refresh token. O contrato de armazenamento do token na UI será escolhido na fase de frontend; o servidor já exige Authorization: Bearer em todas as rotas protegidas.

## Horários disponíveis

`GET /api/servicos/{id}/horarios-disponiveis?data=YYYY-MM-DD&prestadorId=UUID&reagendamentoDe=UUID`

- `data` obrigatória. `prestadorId` obrigatório para serviço que exige profissional; deve estar ausente para serviço que não exige. IDs inexistentes: 404; formato/vínculo incorreto: 400; prestador inativo: 409.
- 200 `{ servicoId, data, prestadorId, fusoHorario, horarios: [{ horaInicio, horaFim }] }`.
- Serviço inativo, dia sem janela ativa, data passada ou ausência de horários: 200 com `horarios: []`. Horários iguais/passados em relação ao relógio da unidade não são retornados.
- `reagendamentoDe` é opcional, usado somente na consulta para reagendamento: deve identificar uma reserva Agendado do mesmo serviço (404 se inexistente, 409 se estado incompatível, 400 se de outro serviço). Desconsiderar somente essa reserva para calcular a lista. O formulário mantém esse ID ao chamar a rota de reagendar. A consulta não autoriza o POST a ignorar conflitos: na gravação, somente o ID da rota de reagendamento determina a reserva substituída, com todas as validações e exclusões reexecutadas. Não aceitar esse campo no POST de criação.

## Agenda e comandos

DTO de agendamento: `{ id, clienteId, clienteNome, clienteTelefone, servicoId, servicoNome, prestadorId, prestadorNome, data, horaInicio, horaFim, status }`. PrestadorId/nome são nulos no grupo sem profissional. Não expor dados de outras reservas na agenda de um prestador. Os nomes são obtidos dos cadastros atuais; horários e vínculos são os gravados na reserva.

- `GET /api/agendamentos`: `data` obrigatória, `prestadorId` opcional conforme permissão. Retorna `{ data, fusoHorario, agendamentos: [...] }`, incluindo cancelados e concluídos identificados pelo status; UI distingue os estados.
- `GET /api/agendamentos/{id}`: 200 com DTO; 404 se inexistente, após autorização da rota.
- `POST /api/agendamentos`: `{ clienteId, servicoId, prestadorId, data, horaInicio }`. Serviço sem profissional exige `prestadorId: null` ou omitido. Resposta 201 com DTO e Location para GET por ID.
- `PUT /api/agendamentos/{id}/cancelar`: sem body. 200 com DTO Cancelado; repetir cancelamento retorna o mesmo estado. Concluido retorna 409.
- `PUT /api/agendamentos/{id}/reagendar`: `{ data, horaInicio, prestadorId }`; cliente/serviço vêm da reserva original. Resposta 200 `{ agendamentoOriginalId, novoAgendamento }` após commit. Só Agendado pode ser substituído; destino passa por todas as validações. Repetir a requisição sobre original já cancelado retorna 409, sem criar outra reserva.
- `PUT /api/agendamentos/{id}/concluir`: sem body. Só Atendente, somente após o fim. 200 com DTO Concluido; repetição sobre Concluido não gera efeito; Cancelado retorna 409.

## Erros

Formato `{ "codigo": "...", "mensagem": "..." }` para erros gerados pela API, inclusive validação de binding e respostas de autenticação/autorização. Mensagens são legíveis; frontend decide pelo código estável, não pelo texto. Falhas de rede/proxy podem não seguir esse envelope e precisam de tratamento genérico na UI.

| HTTP | Código / condição |
|---|---|
| 400 | `DADOS_INVALIDOS`: formato, obrigatoriedade, duração, preço ou janela inválida |
| 400 | `PRESTADOR_OBRIGATORIO` / `PRESTADOR_NAO_PERMITIDO`: vínculo incompatível com serviço |
| 400 | `HORARIO_INVALIDO`: início não futuro, fora da grade/janela, ambíguo/inexistente ou término em outro dia |
| 401 | `CREDENCIAIS_INVALIDAS` no login; `NAO_AUTENTICADO` nas rotas protegidas |
| 403 | `ACESSO_NEGADO`: papel ou vínculo não autorizado |
| 404 | `RECURSO_NAO_ENCONTRADO`: ID válido sem registro |
| 409 | `CADASTRO_INATIVO`: reserva usando cliente/serviço/prestador inativo |
| 409 | `CADASTRO_COM_VINCULOS`: exclusão impedida por histórico ou FK |
| 409 | `RESERVAS_FUTURAS_EXISTENTES`: inativação ou mudança de duração/vínculo bloqueada |
| 409 | `HORARIO_INDISPONIVEL`: sobreposição na pré-checagem ou constraint |
| 409 | `TRANSICAO_INVALIDA` / `ATENDIMENTO_NAO_TERMINADO`: comando incompatível com status/tempo |
| 409 | `CONCORRENCIA_REPETIR`: limite de tentativas transacionais atingido |
| 429 | `TENTATIVAS_EXCEDIDAS`: limite de login atingido, com Retry-After |
| 500 | `ERRO_INTERNO`: mensagem genérica; detalhes apenas no log interno sem credenciais |

Não converter toda falha do PostgreSQL em conflito de horário: reconhecer os nomes das constraints e os SQLSTATE esperados. Exceção direta e encapsulada devem ser tratadas pela camada de persistência, conforme [Npgsql — exceções](https://www.npgsql.org/doc/diagnostics/exceptions_notices.html). O cliente deve recarregar horários após 409 e permitir nova escolha; não repetir automaticamente um POST cujo resultado ficou desconhecido.


## Infraestrutura disponível a partir da fase 2

GET `/health/live`: 200 `Healthy` quando o processo responde. GET `/health/ready`: 200 `Healthy` com banco acessível e migrations aplicadas; 503 `Unhealthy` caso contrário. Rotas anônimas somente de infraestrutura, com texto simples e sem informações de negócio, fora do envelope JSON dos endpoints acima. Não aplicam migrations automaticamente. Na fase 2 apenas health checks existiam. A fase 3 acrescentou acesso/cadastros/leitura; a fase 4 acrescenta horários e operações de reserva.

## Fundação v2 em revisão

Os endpoints `/api/v2/empresas` estão especificados em [sdd-v2-fundacao.md](sdd-v2-fundacao.md). Eles exigem autenticação e checam proprietário ou vínculo ativo no banco. Escrita de permissões exige proprietário; empresa alheia responde 404. `POST /api/v2/empresas` cria somente rascunho sem assinatura ativa. `POST /api/v2/empresas/{id}/espacos` aceita proprietário ou membro com `EspacosGerir`, respeita o limite de cinco espaços nesta etapa e retorna 409 `LIMITE_ESPACOS` quando atingido. Conceder/revogar função usa `PUT /api/v2/empresas/{id}/vinculos/{vinculoId}/funcoes/{funcao}` com `{"conceder":true|false}`; função fora da lista fechada retorna 400. `GET /api/v2/empresas/{id}/vinculos` retorna funções efetivas, incluindo padrões do papel e revogações individuais. Convites e reservas contextuais têm rotas próprias em revisão; ativação de assinatura ainda não tem fluxo de produto.

## Clientes por contexto v2 em revisão

`GET/POST /api/v2/particular/clientes` e `GET/PUT /api/v2/particular/clientes/{id}` operam somente sobre os clientes da pessoa autenticada. As mesmas operações existem em `/api/v2/empresas/{empresaId}/clientes`; proprietário e atendente autorizado veem o cadastro empresarial, enquanto o profissional sem delegação vê clientes dos próprios atendimentos e cadastros que criou antes da primeira marcação. Ele pode criar, mas só altera dados centrais com `ClientesGerir`. A empresa precisa de assinatura ativa para criar ou alterar, embora possa ler o histórico existente quando inativa. Empresa ou ID alheio responde 404.

POST exige `name`, `email` e `mobile`; PUT exige esses três e `active` explícito. Resposta contém `id` e os mesmos campos. POST retorna 201 e Location relativa. O e-mail é normalizado em minúsculas. O cadastro antigo em `/api/clientes` continua separado e não recebe nem expõe clientes v2. Ver [SDD de clientes contextuais](sdd-v2-clientes-contextuais.md) para modelo, autorização e limitações.

## Serviços por contexto v2 em revisão

`GET/POST /api/v2/particular/servicos` e `GET/PUT /api/v2/particular/servicos/{id}` operam somente sobre a atuação particular autenticada. As mesmas operações existem sob `/api/v2/empresas/{empresaId}/servicos`. POST exige `name`, `durationMinutes` (1–1439) e `price` (0 a 9999999999,99, duas casas); PUT acrescenta `active` explícito. A resposta inclui `id`, `professionalOwnerId` quando o catálogo empresarial é individual e `canEdit` para o ator. Empresa inativa permite leitura, mas bloqueia escrita com 409 `ASSINATURA_INATIVA`. Recurso alheio responde 404.

`GET /api/v2/empresas/{empresaId}/servicos/acesso` informa modo e direitos do usuário. `PUT /api/v2/empresas/{empresaId}/catalogo/configuracao` recebe `{"modoCatalogo":"Centralizado"|"PorProfissional"}`. Troca de modo após o primeiro serviço empresarial recebe 409 `CATALOGO_COM_SERVICOS`. Em catálogo centralizado, só proprietário ou usuário com `CatalogoGerir` escreve; no individual, o profissional escreve os próprios serviços, e a equipe autorizada pode corrigir. O catálogo anterior `/api/servicos` não lê nem altera estes serviços. Ver [SDD dos serviços](sdd-v2-servicos-contextuais.md).

## Agendas contextuais v2 em revisão

As rotas particulares `/api/v2/particular/agendamentos` e empresariais `/api/v2/empresas/{id}/agendamentos` estão descritas nos [SDD particular](sdd-v2-agenda-particular.md) e [empresarial](sdd-v2-agenda-empresa.md). Ambas usam clientes/serviços v2 e não alteram a agenda do MVP. A agenda empresarial exige vínculo profissional ativo e período semanal aceito no espaço; proprietário e membros com `AgendaGerir` podem operar no contexto da empresa. `GET/PUT /api/v2/empresas/{id}/agenda/configuracao` lê e altera, respectivamente, a política de simultaneidade do cliente e o prazo de aviso de cancelamento. O calendário já cria atendimentos particulares e empresariais, além de registrar conclusão/falta no particular, mas ainda não envia comunicação nem reconcilia o MVP. Ver [SDD da marcação empresarial](sdd-v2-marcacao-empresa.md).

`GET /api/v2/empresas/{id}/agendamentos/opcoes?date=YYYY-MM-DD` informa se é possível iniciar uma marcação e quais profissionais/espaços possuem períodos contratados nesse dia. Profissional sem `AgendaGerir` vê somente a própria opção; sem vínculo ativo, acesso à empresa é recusado. Isso não calcula vagas livres, e a escrita revalida conflitos. Ver [SDD das opções empresariais](sdd-v2-opcoes-agenda-empresa.md).

A listagem e o detalhe de agendamentos empresariais incluem `canManage`, calculado para a pessoa autenticada. Ele orienta os botões de conclusão/falta, mas a permissão é conferida novamente no `PUT` da transição. `AgendaCompletaLer` isoladamente não permite agir nos atendimentos de colegas. Ver [SDD do resultado empresarial](sdd-v2-resultado-empresa.md).

`POST /api/v2/particular/agendamentos/serie/previa` e `POST /api/v2/particular/agendamentos/serie` recebem `{customerId,serviceId,occurrences:[{date,startTime},...]}` com 1–120 datas explícitas. A prévia retorna `canCreate` geral e motivo por ocorrência, sem escrever. A criação responde 201 com `{seriesId,bookings}` e não possui `Location` de série; revalida e grava todas ou nenhuma. Os DTOs particulares incluem `seriesId` e `seriesIndex` opcionais. Conflito após prévia retorna 409 para revisão; não repetir escrita de resultado incerto sem conferir a agenda. Ainda não há e-mail inicial agregado. Ver [SDD da série particular](sdd-v2-recorrencia-particular.md).

`POST /api/v2/empresas/{id}/agendamentos/serie/previa` e `POST /api/v2/empresas/{id}/agendamentos/serie` recebem `{customerId,serviceId,professionalId,spaceId,occurrences:[{date,startTime,confirmSimultaneous},...]}` com 1–120 ocorrências. A prévia devolve conflito por data, sem reservar; a criação responde 201 com `{seriesId,bookings}` e grava integralmente após nova validação. `confirmSimultaneous` vale apenas para a ocorrência indicada e exige a política empresarial favorável. Os DTOs empresariais incluem `seriesId` e `seriesIndex` opcionais. Série inválida ou alterada entre prévia e confirmação responde 409, sem criação parcial. A interface exige nova conferência e ainda não envia e-mail agregado. Ver [SDD da série empresarial](sdd-v2-recorrencia-empresa.md).

`GET /api/v2/minha-agenda?from=YYYY-MM-DD&to=YYYY-MM-DD` retorna `bookings` particulares/empresariais próprios e `contractedBlocks` dos vínculos profissionais ativos no período (até 31 dias). Não aceita selecionar outra pessoa. `GET /api/v2/fuso-horario` retorna `timeZoneId`. A rota empresarial de agendamentos inclui `professionalName` e `spaceName` em cada item. A interface **Calendário v2** lê esses dados e oferece criação particular/empresarial e registro de resultado em ambos os contextos; ver [SDD do calendário](sdd-v2-calendario.md), [operação particular](sdd-v2-operacao-particular.md), [marcação empresarial](sdd-v2-marcacao-empresa.md) e [resultado empresarial](sdd-v2-resultado-empresa.md).

## Link individual do cliente v2 em revisão

- `POST /api/v2/particular/agendamentos/{id}/link-cliente` e `POST /api/v2/empresas/{empresaId}/agendamentos/{id}/link-cliente` exigem autenticação e direito sobre o atendimento. Respondem `{token,customerName,mobile}`; nova emissão invalida o link anterior. Só é possível para atendimento futuro agendado.
- `POST /api/v2/cliente/atendimento/consultar` com `{token}` funciona sem conta e devolve cliente, serviço, profissional, empresa opcional, data, horário, situação, `canCancel`, `lateIfCancelledNow` e `lateCancellation`. Não devolve histórico ou dados financeiros.
- `POST /api/v2/cliente/atendimento/cancelar` com `{token,note?}` exige token vigente e atendimento ainda não iniciado. `note` aceita até 500 caracteres; a resposta tem o mesmo formato da consulta. Replicação da ação ou estado já alterado retorna 409. Token inválido, substituído, invalidado por remarcação ou depois do fim do atendimento retorna 404. Uma remarcação efetiva exige gerar e compartilhar outro link; reenviar o mesmo horário preserva o link. Transições em disputa com uma remarcação retornam 409 sem alterar o novo atendimento. As duas rotas públicas são limitadas por IP, com resposta sem cache.
- As agendas autorizadas mostram `cancelledByCustomer` e `cancellationNote` para a equipe. Não há envio automático de e-mail nem central de avisos neste recorte. Ver [SDD do link](sdd-v2-link-cliente.md).
