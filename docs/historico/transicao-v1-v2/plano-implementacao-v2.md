Fonte histórica: [a92f7ff / docs/plano-implementacao-v2.md](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/docs/plano-implementacao-v2.md). Texto/evidências pertencem ao contexto de origem; produto e procedimentos atuais estão no [índice](../../README.md). Os endereços locais foram reconciliados sem renovar o aceite da origem.

# Plano de implementação do produto v2

Estado: plano histórico das fases aditivas aprovado em 23/09/2026. As funcionalidades v2 já foram integradas à `main` pela PR #17. Gabriel decidiu em 28/09/2026 que todos os registros de domínio do MVP antigo são fictícios e autorizou seu corte total; a sequência atual, os dados compartilhados a preservar e os limites de publicação estão no [blueprint do corte](blueprint-cutover-v2.md) e no ADR-36. Este plano conserva as decisões históricas sem autorizar migração ou deploy da base publicada por si só.

## Problema, resultado e medida

O sistema atual foi construído para uma operação interna única, com papel global de atendente ou prestador. A nova proposta precisa servir à atuação particular de uma pessoa e a várias empresas, com agenda, clientes, permissões e financeiro isolados. O resultado esperado é uma pessoa usar uma conta só e conseguir agir em cada contexto sem conflitos de horário ou vazamento de dados. A adoção será medida por fluxos completos de agendamento particular e empresarial, testes de isolamento e concorrência, e validação humana do fluxo em dispositivos reais. Não há meta numérica de negócio aprovada além dos limites de plano; não inventar conversão ou receita alvo.

## Fonte e hierarquia dos contratos

- [Regras aprovadas](../../produto/regras-negocio-v2.md) e [decisões finais](../../evidencias/revisao-final-regras-v2.md): contrato de produto v2.
- [Critérios F01–F18](../../produto/criterios-aceite-v2-fundacao.md): aceite da fundação. Cada PR indica os critérios que de fato comprova.
- `REQUISITOS.md`, `SDD.md` e `RoadMap.md`: contrato e histórico do MVP original. Continuam válidos para comportamento legado até a migração da área correspondente; divergências foram identificadas na revisão final.
- `ARCHITECTURE.md`: fotografia do código que existe, atualizada somente depois de a estrutura correspondente existir.
- `ADR.md`: decisões técnicas em sequência; não reescrever decisões históricas.

## Auditoria dupla antes da mudança estrutural

1. **Produto e dados:** conferir para cada recurso quem é o titular, quem pode ler/escrever, contexto, estado anterior sem contexto, retenção e impacto de downgrade/saída. Registrar decisões sem inferir que o primeiro gestor é proprietário de todos os dados antigos.
2. **Código e banco:** inventariar endpoints, checagens de papel, chaves estrangeiras, índices, exclusões GiST, migrações, testes, UI e serviços externos. Fazer ensaio em banco de teste com dados legados e comparar contagens, FKs e acesso antes/depois. Manter script de retorno compatível; não aplicar a primeira tentativa em produção.

### Desenho alvo

`Usuario` representa uma pessoa. A atuação particular pertence a ela. `Empresa` possui proprietário, capacidade contratada e espaços. `Vinculo` liga pessoa e empresa com papel empresarial e estado; uma pessoa pode ter vários vínculos. Permissões são concedidas por vínculo, sempre dentro da empresa. Cliente, serviço, agendamento, notificação, despesa e auditoria têm dono/contexto explícito. Um atendimento empresarial também aponta profissional e espaço. A disponibilidade global do profissional considera todos os contextos, mas para terceiros revela somente o intervalo ocupado.

Requisições informam contexto explicitamente; a API verifica identidade, vínculo ativo, permissão e propriedade do recurso no banco. O cliente nunca escolhe sozinho um contexto que lhe dê acesso. As três ações exclusivas do proprietário são transferência, encerramento definitivo e assinatura. Papéis antigos continuam como compatibilidade temporária; endpoints legados não devem adquirir acesso automático aos dados v2. A troca de contexto da UI é um seletor de intenção, não uma fronteira de segurança.

## Fases e backlog por dependência

| Ordem | Entrega verificável | Histórias e critérios de saída | Depende de |
| --- | --- | --- | --- |
| 0 | Contratos e inventário | Como equipe, conhecemos diferenças do MVP e v2; mapa de dados, permissões e reversão revisáveis. Este plano, ADR e especificação da fundação publicados. | Regras aprovadas. |
| 1A | Identidade e empresa, sem alterar reservas | Como pessoa, mantenho identidade única e posso possuir ou integrar empresas. Modelos aditivos, proprietário, espaço, vínculo e permissão por empresa, com API autorizada e auditoria. Preservar contas legadas. Cobrir F02–F09, F13–F14 e F16 no recorte implementado. | 0 |
| 1B | Contexto em todos os dados e interface mínima | Como profissional ou atendente, seleciono contexto e recebo apenas recursos autorizados. Migrar clientes, serviços e reservas com plano explícito para registros antigos; negar acesso cruzado e mostrar contexto na UI. Cobrir F01–F04, F10–F12, F15, F17–F18. | 1A e ensaio de migração. |
| 2 | Convites e disponibilidade | Como empreendedor, proponho vínculo, espaço e horários; o profissional aceita após verificar conflitos. Convites de 7 dias, horários contratados, quatro espaços em paralelo e proteção concorrente de profissional/espaço. | 1B |
| 3 | Clientes, agenda e recorrência | Como equipe/profissional, cadastro cliente por contexto, marco, remarco e concluo sem perder histórico. Nome/e-mail/celular obrigatórios para novos cadastros; cota particular de 30; ausências, estados e séries com prévia/decisão explícita. | 2 |
| 4 | Comunicação e resolução | Como cliente sem conta, recebo link por atendimento e confirmo ou cancelo; e-mails, lembretes, falha/reenvio, notificações internas e WhatsApp manual. Saída de vínculo e fechamento não abandonam reservas. | 3 |
| 5 | Financeiro e planos | Como empreendedor/profissional pago, registro pagamento integral após serviço, despesas e acertos manuais, vejo dashboard isolado; limites de espaços 5/10/20 e downgrade seguro. Cobrança real espera preços e provedor definidos. | 1B–4 |
| 6 | IA redesenhada | Como operador, recebo ajuda que reduz trabalho de fato. Primeiro testar alternativas com usuários; substituir o preenchimento atual somente com fluxo aprovado e métricas de utilidade. | Fluxos básicos estáveis. |

Cada fase pode ter mais de uma PR pequena. A PR só afirma critérios cobertos por teste e evidência. Deploy, migração de produção e integração paga são decisões operacionais posteriores; a aprovação de produto não as executa.

## Requisitos não funcionais e riscos

- **Segurança:** autorização no servidor por contexto e recurso, inclusive ID estrangeiro em URL; concessão/revogação imediata; testes negativos entre empresas e particular. Não usar a visibilidade da UI como proteção.
- **Integridade:** transações para operações compostas; restrições no PostgreSQL para colisão de profissional/espaço sob duas requisições concorrentes. Não remover exclusões antigas antes de substituir e testar as novas.
- **Privacidade:** dados de outra empresa e compromissos particulares nunca entram no payload empresarial. Auditoria conserva referência mínima no histórico permitido.
- **Migração:** dados legados sem titular/contexto confiável ficam em estado de reconciliação; nunca atribuir em massa por suposição. Executar ensaio com cópia, inventário e retorno testado antes de produção.
- **Operação:** sem segredos no Git. CI deve comprovar build, testes backend/UI, formatação e ausência de divergência modelo/migração. Testes humanos de e-mail/WhatsApp/celular só entram como concluídos após execução.
- **Dependências externas:** preço e provedor de assinatura, política de retenção jurídica e valor do novo assistente de IA permanecem decisões futuras, sem impedir a fundação.

## Próxima revisão

Revisar a primeira PR pelos contratos de API, isolamento demonstrado, migração/retorno ensaiados e diferença entre comportamento legado preservado e recursos v2 realmente utilizáveis. Atualizar `PROGRESS.md` com evidência, não com expectativa.
