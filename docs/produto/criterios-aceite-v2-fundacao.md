# Critérios de aceite propostos — fundação do produto v2

> Critérios aprovados para orientar a primeira etapa em 23/09/2026. Leia junto de [regras-negocio-v2.md](regras-negocio-v2.md) e [../evidencias/revisao-final-regras-v2.md](../evidencias/revisao-final-regras-v2.md). Este documento não afirma que os cenários já funcionam na aplicação e não substitui o SDD.

## Escopo da primeira etapa de código

Estabelecer identidade única, contextos particular/empresa, propriedade, vínculos, espaços e permissões. Convites completos, reservas recorrentes, e-mails, financeiro e cobrança ficam para as etapas seguintes. A implementação pode criar os modelos e uma interface mínima de troca de contexto sem fingir que os fluxos posteriores estão prontos.

## Cenários que precisam passar

| ID | Dado | Quando | Então |
| --- | --- | --- | --- |
| F01 | Pessoa sem empresa | cria uma conta | pode entrar na atuação particular gratuita sem criar segunda identidade. |
| F02 | Pessoa com atividade particular | cria ou assume uma empresa | conserva agenda e clientes particulares separados dos dados empresariais. |
| F03 | Pessoa proprietária que também atende | acessa a empresa e a própria atuação | usa a mesma conta, mas escolhe o contexto de cada ação; seu atendimento empresarial pertence à empresa. |
| F04 | Pessoa vinculada a duas empresas | alterna entre elas | só enxerga dados concedidos em cada uma, sem mistura de clientes ou financeiro. |
| F05 | Empreendedor | cria espaços físicos dentro da empresa | cada cadeira/sala tem identidade própria; compartilhar uma cadeira em turnos não aumenta a contagem de espaços. |
| F06 | Plano empresarial de cinco espaços | tenta criar o sexto espaço ativo | sistema recusa a ativação e explica o limite; contas de profissionais ou atendentes não consomem espaço. |
| F07 | Atendente sem delegação financeira | tenta abrir dashboard ou API financeira | acesso é negado no servidor, mesmo por chamada direta; preços públicos de serviços continuam consultáveis. |
| F08 | Empreendedor | concede uma função empresarial específica a um atendente | somente aquela função passa a funcionar naquela empresa, com registro de autor e data. |
| F09 | Empreendedor | revoga a função | próximas operações são negadas; histórico do que o atendente já fez é preservado. |
| F10 | Profissional sem permissão extra | acessa clientes e agenda da empresa | vê apenas clientes dos próprios atendimentos e a própria agenda; não vê agenda dos colegas. |
| F11 | Empreendedor ou atendente autorizado | consulta a agenda empresarial | vê os compromissos daquela empresa e pode filtrar por profissional e espaço; nunca recebe detalhes particulares ou de outra empresa. |
| F12 | Outro proprietário ou membro de empresa diferente | usa um identificador de cliente, espaço ou atendimento alheio na API | resposta não revela os dados; autorização é checada pelo contexto e pelo recurso. |
| F13 | Usuário com papéis em empresas diferentes | recebe permissão em uma delas | a concessão não se propaga à outra nem ao particular. |
| F14 | Atendente ou profissional com permissões delegadas | tenta transferir ou encerrar a empresa, ou alterar a assinatura | operação é recusada; as três ações continuam exclusivas do proprietário. |
| F15 | Usuário que troca de contexto | consulta novamente agenda ou clientes | o servidor usa o contexto solicitado e sua autorização real, sem confiar apenas no estado da tela. |
| F16 | Ação de concessão/revogação ou edição de vínculo | é concluída | auditoria registra ator, empresa, tipo de ação, recurso e data; usuário comum não consegue editar o registro. |
| F17 | Conta antiga ou reserva da versão anterior | passa pelo ensaio de migração | dados e relações anteriores continuam recuperáveis; nenhuma exclusão silenciosa é aceita. |
| F18 | Migração falha em ensaio com cópia de dados | processo é interrompido | o plano de reversão restaura o estado anterior; não se experimenta primeiro na base publicada. |

## Limites explícitos desta etapa

- A primeira entrega não cobra assinatura real nem muda a forma como o cliente paga pelo serviço.
- A primeira entrega não publica a página do cliente nem dispara e-mails.
- A primeira entrega não remove o assistente de IA; sua revisão pertence a etapa posterior.
- A primeira entrega não migra produção sem inventário, ensaio, conferência e autorização separados.
- Dados sem contexto confiável na base antiga exigem tratamento documentado antes da migração; não atribuir automaticamente tudo ao primeiro empreendedor.

## Evidência mínima para revisão da implementação

A PR da fundação deverá apontar os contratos atualizados, migrações, testes de isolamento entre empresas e particular, testes de permissão pela API, ensaio de migração com dados de teste e tela mínima que mostre em qual contexto a pessoa está. O resultado de cada cenário F01–F18 deve ser verificável; uma tela escondida não prova segurança de acesso.
