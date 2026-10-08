# SDD — serviços por contexto, segundo recorte 1B

Estado atual: catálogo contextual utilizado pela agenda v2. Este documento registra a fundação 1B, originalmente empilhada sobre [clientes contextuais](sdd-v2-clientes-contextuais.md), quando o MVP ainda estava separado e reservas v2 não faziam parte desse recorte. O lifecycle atual está na seção G3 abaixo; as rotas do protótipo foram retiradas no corte v2.

## Propriedade e migração

`ServicosContextuais` guarda nome, duração inteira de 1 a 1439 minutos, preço não negativo com duas casas e estado ativo. Cada serviço tem exatamente um dono: pessoa na atuação particular ou empresa. No catálogo empresarial por profissional, `ProfessionalOwnerId` identifica quem administra aquele serviço; no centralizado é nulo. O banco exige um único contexto e impede profissional proprietário em serviço particular. A empresa inicia em `Centralizado`.

Criação de serviço empresarial e troca do modo do catálogo usam transações serializáveis. Falha de serialização ou deadlock identificada pelo PostgreSQL retorna 409 `CONCORRENCIA_REPETIR`, sem salvar parte da alteração.

A migração da fundação adicionou a tabela e a coluna `Empresas.ModoCatalogo`, com valor padrão, sem ler ou converter `Servicos`: o catálogo antigo não informava a propriedade v2 com segurança. Durante a coexistência, rotas e reservas do MVP usavam a tabela anterior; esse protótipo foi retirado depois. Na agenda v2 atual, nome, preço e duração combinados são congelados na reserva e atualizar o catálogo não modifica esses snapshots.

## Acesso e regras

- Atuação particular: só a pessoa autenticada lista, cria ou altera seus serviços.
- Empresa centralizada: todos os membros ativos consultam nome, preço e duração. Proprietário ou membro com `CatalogoGerir` cria e altera. Atendente sem concessão apenas consulta.
- Empresa por profissional: cada profissional ativo cria e altera os próprios serviços; proprietário e atendente consultam todos. Profissional sem função de gestão só consulta os próprios, mas a função `AgendaGerir` permite ler os serviços dos colegas para agendar sem permitir editá-los. O proprietário ou membro com `CatalogoGerir` pode corrigir qualquer serviço da empresa, mas isso não transforma a propriedade de um serviço em outra.
- Sem assinatura empresarial ativa: leitura do catálogo já existente continua; criação e edição respondem 409 `ASSINATURA_INATIVA`. Dados de outra empresa ou pessoa respondem 404 mesmo com UUID conhecido.
- Mudar o modo do catálogo é permitido ao proprietário ou a quem recebeu `CatalogoGerir` somente antes de existir qualquer serviço contextual daquela empresa. Se já houver serviços, a API responde 409 `CATALOGO_COM_SERVICOS`; a migração guiada entre modelos fica para um fluxo posterior, sem reatribuição silenciosa.

Concessões/revogações são verificadas no banco em cada requisição. Criação, alteração e troca de modo são auditadas com ator, empresa quando aplicável, recurso e data; o texto da auditoria não contém preço nem cliente.

A propriedade histórica do serviço não concede edição depois que o vínculo deixa de ser profissional ativo. Se a pessoa retorna como atendente, lista/detalhe calculam `canEdit:false` e PUT responde 404, salvo concessão atual de `CatalogoGerir`. O catálogo e as reservas anteriores conservam suas referências; a alteração de papel não reatribui o serviço. Proprietário da empresa e gestão explicitamente concedida mantêm os direitos previstos acima.

## Lifecycle de catálogo e reservas v2 — G3

As reservas v2 conservam os snapshots de nome, preço e duração combinados. Editar o catálogo afeta novas marcações; inativar bloqueia novas marcações sem modificar reservas confirmadas, resultados terminais ou histórico. Uma proposta de horário para o mesmo profissional utiliza os snapshots e a duração da reserva, mesmo após alteração/inativação do catálogo; mantém o original até o aceite individual revalidado. Remarcação direta continua respondendo 409 `PROPOSTA_OBRIGATORIA`.

Transferência entre profissionais conserva o contrato de [transferência](sdd-v2-transferencia-atendimento.md): catálogo centralizado e serviço ativo compatível, revalidados no aceite. Inativação antes do aceite rejeita a transferência sem alterar o original ou consumir a proposta. Catálogo por profissional continua bloqueando essa transferência; selecionar novo serviço/preço ou migrar o modo requer recorte próprio. [Contrato desta fatia](contrato-agenda-g3-catalogo-2026-10-05.md).

## API e interface

`GET/POST /api/v2/particular/servicos` e `GET/PUT /api/v2/particular/servicos/{id}`; equivalentes sob `/api/v2/empresas/{empresaId}/servicos`. POST `{ "name": "Corte", "durationMinutes": 45, "price": 50.00 }`; PUT acrescenta `"active": true|false`. A resposta traz `id`, esses campos, `professionalOwnerId` e `canEdit` calculado para o usuário autenticado. POST responde 201 com Location relativa; entrada inválida, 400.

`GET /api/v2/empresas/{empresaId}/servicos/acesso` retorna modo e direitos de criação/gestão para a tela. `PUT /api/v2/empresas/{empresaId}/catalogo/configuracao` recebe `{ "modoCatalogo": "Centralizado"|"PorProfissional" }`; valores fora do enum recebem 400. A tela **Atuação** mostra os serviços do contexto selecionado, permite cadastro/edição quando autorizado e deixa o modelo visível. A marcação v2 usa o catálogo do próprio contexto.

## Verificação e limites

Testes de integração exercem rotas com PostgreSQL, separação particular/empresa, dois profissionais na mesma empresa, leitura por atendente, concessão e revogação, entrada inválida e impedimento da troca de modo com serviços. As regressões G3 e jornadas reais comprovam o lifecycle nos limites do [contrato](contrato-agenda-g3-catalogo-2026-10-05.md). O modelo EF deve corresponder às migrations existentes; esta fatia não altera o esquema ou migra dados de produção.

Variantes com escolha de novo serviço/preço e migração guiada entre modos exigem contrato próprio. Esta fatia não declara G3 inteiro concluído.
