# Recorte v2: opções para marcação empresarial

Estado: API em branch de revisão empilhada sobre a operação particular. Nenhuma alteração foi publicada.

## Contrato

`GET /api/v2/empresas/{companyId}/agendamentos/opcoes?date=YYYY-MM-DD` retorna `subscriptionActive`, `canCreate` e uma lista `professionals`. Cada profissional traz `id`, `name` e `periods` com `spaceId`, `spaceName`, `startsAt` e `endsAt` referentes ao dia da semana solicitado.

- A consulta exige acesso atual à empresa. Proprietário ou membro com `AgendaGerir` vê os profissionais com vínculo ativo e período aceito no dia; profissional sem essa função vê apenas a própria opção. Quem perdeu o vínculo e pessoas externas recebem 404.
- Contas profissionais sem acesso ativo, pendentes ou ainda ligadas ao prestador do MVP ficam fora. O período precisa pertencer ao convite aceito do vínculo atual, ao mesmo profissional e empresa, e usar um espaço ativo da empresa.
- Sem assinatura ativa ou sem opção contratada na data, `canCreate` é falso. O retorno não contém agenda particular de ninguém, dados de clientes ou horários de outras empresas.

Esses períodos indicam a janela **contratada**, não garantem uma vaga livre. A escrita continua a revalidar assinatura, permissões, cliente, serviço, duração, horário e conflitos sob transação. A [interface de marcação](sdd-v2-marcacao-empresa.md) confere o resultado da escrita antes de oferecer a confirmação final, sem criar um atendimento com base apenas nesta consulta.

## Limites

A API não gera horários livres, não cria nem altera reservas e não substitui a reconciliação com a agenda antiga. A interface empresarial foi adicionada em recorte posterior; comunicação automática e escolha guiada de vaga ainda aguardam implementação. Não há tabela ou migração nova.
