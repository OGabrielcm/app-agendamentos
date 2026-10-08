# SDD — fundação v2, recorte 1A

Estado: especificação do recorte em implementação. O [SDD do MVP](../../historico/v1/SDD.md) ainda descreve os endpoints legados; onde conflita com o [PRD v2](../../../PRD-v2.md), a migração segue por etapas conforme [ADR-22](../../../ADR.md). Este arquivo não afirma que reservas já usam contextos.

## Objetivo e fronteira

Adicionar empresa, espaço, vínculo e permissão sem alterar as tabelas nem as regras de agendamento legadas. Este recorte permite configurar empresas em rascunho, listar empresas às quais a pessoa tem acesso, criar espaços até o limite e conceder/revogar funções de vínculos ativos. Convite/aceite e criação pública de conta particular serão recortes posteriores. Nenhuma empresa criada por esta API começa com assinatura ativa; não há ativação artificial antes da integração de plano/cobrança.

## Modelo e arquivos

- `Companies/CompanyEntities.cs`: `Empresa` (proprietário, nome, limite 5/10/20, assinatura inativa por padrão), `EspacoEmpresa`, `VinculoEmpresa` e `PermissaoVinculo`. Chaves para `Usuario` são restritivas; vínculos por pessoa/empresa são únicos. A permissão só existe no vínculo, nunca globalmente na pessoa. `PermissaoVinculo.Permitida` registra concessão ou revogação explícita sobre o padrão do papel.
- `Data/AppDbContext.cs`: conjuntos adicionais e configurações aplicadas pela montagem.
- `Accounts/AccountEntities.cs`: `AuditEvent.EmpresaId` opcional para não invalidar eventos antigos; novos eventos empresariais usam esse identificador.
- `Companies/CompanyService.cs`: leitura por proprietário ou membro ativo, criação de empresa pelo proprietário, gestão de espaços pelo proprietário ou membro autorizado, limite transacional de espaços e concessão/revogação auditadas. Funções exclusivas do proprietário não constam da lista de delegáveis.
- `Controllers/CompaniesController.cs`: endpoints `/api/v2/empresas` autenticados. O ator vem do token validado, não do corpo da requisição.
- `Data/Migrations/*AddCompanyFoundation*`: somente novas tabelas, índices e coluna opcional. Não altera conta, cliente, serviço ou reserva antiga.
- `frontend/src/pages/CompaniesPage.tsx`: área mínima para listar empresas, criar rascunho e cadastrar espaços. Mostra assinatura inativa e informa que a agenda legada ainda não pertence à empresa; não é o seletor de contexto final.

## Contratos HTTP deste recorte

| Operação | Regra |
| --- | --- |
| `GET /api/v2/empresas` | Lista próprias e vínculos ativos da pessoa; não retorna empresas alheias. |
| `POST /api/v2/empresas` com `nome` | Cria rascunho com limite nominal de cinco espaços e assinatura inativa. |
| `GET /api/v2/empresas/{id}` | Proprietário ou membro ativo; identificador alheio resulta em 404. |
| `GET /api/v2/empresas/{id}/espacos` | Mesmo acesso, sem agenda/clientes. |
| `POST /api/v2/empresas/{id}/espacos` com `nome` | Proprietário ou membro ativo com `EspacosGerir`; sexto espaço ativo retorna 409. Sob concorrência, transação serializável impede ultrapassar o limite. |
| `GET /api/v2/empresas/{id}/vinculos` | Só proprietário; retorna funções efetivas, considerando padrão do papel e alterações individuais, sem dados privados da pessoa. |
| `PUT /api/v2/empresas/{id}/vinculos/{vinculoId}/funcoes/{funcao}` com `conceder` | Só proprietário e vínculo ativo da mesma empresa. Lista fechada de funções; conceder/revogar é auditado. |

As funções padrão de atendente são leitura/gestão da agenda empresarial e gestão de clientes empresariais; profissional não recebe acesso geral por padrão. O proprietário pode revogar individualmente inclusive essas funções padrão e restaurá-las depois. Funções financeiras exigem concessão explícita. A checagem reutilizável `HasPermissionAsync` consulta estado atual do banco para que revogação valha na operação seguinte. Endpoints legados seguem protegidos pelo papel global antigo e não consultam dados destas tabelas.

## Integridade, migração e verificação

O limite de espaços usa transação PostgreSQL `Serializable` e devolve conflito quando outra escrita disputa a capacidade. Falhas de serialização ou deadlock identificadas pelo PostgreSQL retornam 409 `CONCORRENCIA_REPETIR`, sem criação parcial; quem chamou deve atualizar a capacidade antes de tentar novamente. A migration inicial é aditiva: em banco antigo, as novas tabelas começam vazias e `AuditEvent.EmpresaId` fica nulo nos eventos anteriores. `AddMembershipPermissionOverrides` acrescenta `Permitida` com padrão verdadeiro, preservando as concessões existentes. Não inferir proprietário ou contexto de registros legados. A reversão das migrações deve ser ensaiada somente em base de teste; depois que houver dados v2, usar backup/restauração planejada em vez de `Down()` cego.

Conceder ou revogar uma função também usa transação serializável. Falhas de serialização ou deadlock identificadas pelo PostgreSQL retornam 409 `CONCORRENCIA_REPETIR` sem alterar a concessão anterior.

Testes HTTP/PostgreSQL verificam empresa alheia invisível, empresa inicialmente inativa, quinto/sexto espaço inclusive sob disputa, permissão financeira desligada, concessão/revogação limitada à empresa, auditoria e preservação de registros legados na migração. Teste de interface percorre criação do rascunho e de um espaço. CI executa também testes legados, formatação e verificação de modelo/migration. Não aplicar em produção antes de inventário, ensaio com cópia e aprovação de publicação.

## Fora deste recorte

Cadastro pessoal público, convites, aceite de vínculo, edição de papel, ativação de assinatura, agenda/calendário v2, isolamento de clientes/reservas por contexto, disponibilidade, e-mails, financeiro e UI de troca de contexto operacional. Esses itens não ficam implicitamente liberados por aparecerem neste modelo.
