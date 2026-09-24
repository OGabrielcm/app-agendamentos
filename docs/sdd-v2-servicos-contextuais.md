# SDD — serviços por contexto, segundo recorte 1B

Estado: implementação em branch empilhada sobre [clientes contextuais](sdd-v2-clientes-contextuais.md). A agenda do MVP continua separada. Este recorte ainda não cria reservas v2.

## Propriedade e migração

`ServicosContextuais` guarda nome, duração inteira de 1 a 1439 minutos, preço não negativo com duas casas e estado ativo. Cada serviço tem exatamente um dono: pessoa na atuação particular ou empresa. No catálogo empresarial por profissional, `ProfessionalOwnerId` identifica quem administra aquele serviço; no centralizado é nulo. O banco exige um único contexto e impede profissional proprietário em serviço particular. A empresa inicia em `Centralizado`.

Criação de serviço empresarial e troca do modo do catálogo usam transações serializáveis. Falha de serialização ou deadlock identificada pelo PostgreSQL retorna 409 `CONCORRENCIA_REPETIR`, sem salvar parte da alteração.

A migração adiciona a tabela e a coluna `Empresas.ModoCatalogo`, com valor padrão. Ela não lê nem converte `Servicos`: o catálogo antigo não informa a propriedade v2 com segurança. Rotas `/api/servicos` e reservas antigas continuam usando a tabela anterior. O preço e a duração de reservas v2 serão congelados quando essas reservas forem implementadas; atualizar o catálogo agora não modifica reservas antigas.

## Acesso e regras

- Atuação particular: só a pessoa autenticada lista, cria ou altera seus serviços.
- Empresa centralizada: todos os membros ativos consultam nome, preço e duração. Proprietário ou membro com `CatalogoGerir` cria e altera. Atendente sem concessão apenas consulta.
- Empresa por profissional: cada profissional ativo cria e altera os próprios serviços; proprietário e atendente consultam todos. Profissional sem função de gestão só consulta os próprios, mas a função `AgendaGerir` permite ler os serviços dos colegas para agendar sem permitir editá-los. O proprietário ou membro com `CatalogoGerir` pode corrigir qualquer serviço da empresa, mas isso não transforma a propriedade de um serviço em outra.
- Sem assinatura empresarial ativa: leitura do catálogo já existente continua; criação e edição respondem 409 `ASSINATURA_INATIVA`. Dados de outra empresa ou pessoa respondem 404 mesmo com UUID conhecido.
- Mudar o modo do catálogo é permitido ao proprietário ou a quem recebeu `CatalogoGerir` somente antes de existir qualquer serviço contextual daquela empresa. Se já houver serviços, a API responde 409 `CATALOGO_COM_SERVICOS`; a migração guiada entre modelos fica para um fluxo posterior, sem reatribuição silenciosa.

Concessões/revogações são verificadas no banco em cada requisição. Criação, alteração e troca de modo são auditadas com ator, empresa quando aplicável, recurso e data; o texto da auditoria não contém preço nem cliente.

## API e interface

`GET/POST /api/v2/particular/servicos` e `GET/PUT /api/v2/particular/servicos/{id}`; equivalentes sob `/api/v2/empresas/{empresaId}/servicos`. POST `{ "name": "Corte", "durationMinutes": 45, "price": 50.00 }`; PUT acrescenta `"active": true|false`. A resposta traz `id`, esses campos, `professionalOwnerId` e `canEdit` calculado para o usuário autenticado. POST responde 201 com Location relativa; entrada inválida, 400.

`GET /api/v2/empresas/{empresaId}/servicos/acesso` retorna modo e direitos de criação/gestão para a tela. `PUT /api/v2/empresas/{empresaId}/catalogo/configuracao` recebe `{ "modoCatalogo": "Centralizado"|"PorProfissional" }`; valores fora do enum recebem 400. A tela **Atuação v2** mostra os serviços do contexto selecionado, permite cadastro/edição quando autorizado e deixa o modelo visível. Ela informa que os serviços ainda não entram na agenda do MVP.

## Verificação e limites

Testes de integração exercem rotas com PostgreSQL, separação particular/empresa/MVP, dois profissionais na mesma empresa, leitura por atendente, concessão e revogação, entrada inválida e impedimento da troca de modo com serviços. O teste de navegador prova que serviço particular não aparece no rascunho empresarial. O modelo EF deve corresponder à migração aditiva. Nenhum dado de produção é migrado nesta etapa.

Próximos recortes: disponibilidade e reservas v2 apontando para cliente e serviço do mesmo contexto, com proteção concorrente de profissional/espaço; reconciliação assistida do catálogo MVP antes de desativá-lo.
