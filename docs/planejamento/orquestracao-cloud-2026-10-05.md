# Plano de orquestração e revisão — app-agendamentos

Data: 05/10/2026, America/Fortaleza.
Estado: função ativada por Gabriel em 05/10/2026.
Repositório: OGabrielcm/app-agendamentos.
Base inicial: c21acd7ce9ee2aa2532d5130eca4051c0d56641e.
A PR #36 está integrada; publicação e schema de produção continuam sem verificação.

## Retomada vigente — 08/10/2026, America/Sao_Paulo

Gabriel confirmou a continuação após a documentação de requisitos e pediu manter Devs/auxiliares em **Luna/Max**, preservando os três chats cloud existentes; preferência XHigh do orquestrador registrada sem comprovação do runtime. [AGENTS](../../AGENTS.md) e [padrão de agentes](../../padroes/agentes.md) concentram a configuração e seus limites de verificação.

A ordem é agenda/unificação → financeiro/planos → administração, com auditoria/inventários e refatorações locais acompanhando cada fatia. A [primeira rodada](roadmap-execucao-v2.md#primeira-rodada-de-continuação) define os resultados paralelos e a [parada explícita](roadmap-execucao-v2.md#parada-antes-do-fechamento). Estado e evidências correntes ficam em [PROGRESS](../../PROGRESS.md); os checkpoints abaixo conservam suas datas e não reabrem HOLDs de integração já superados.

As ferramentas desta retomada permitem ler os chats e operar GitHub, mas não enviar o comando que inicia nova execução nos chats externos. Preparar as orientações para encaminhamento; não declarar os Devs em implementação enquanto estiverem ociosos. Título contendo L/Max não comprova configuração efetiva do modelo.

## Checkpoint vigente e próxima fila — 06/10/2026 UTC (05/10 em Fortaleza)

O ciclo dos três Devs foi entregue; os chats estão `completed/idle`. O [checkpoint de coordenação](checkpoint-orquestracao-2026-10-05.md) registra #47/#46/#45 integradas e main `9dce9c8`, com CI das pontas finais e gate pós-merge da main final `37387488590` aprovados. #42/`cd96d85` e #44/`1a9b84d` estão publicadas em rascunho, sem merge, com CI final da PR e do push de ambas aprovada; #42/#44 mantêm **MERGE HOLD** enquanto o comando real de pre-deploy/migration no Railway não estiver confirmado. Consumir main/protocolo/SHAs efetivos; comentários não retomam chats. Blocos datados abaixo preservam consultas anteriores; CI/merge não comprovam produção.

Ordem concluída: #47 → #46 → #45, com revisão e CI das pontas finais aprovados e comparação das árvores integradas. Pós-merges intermediários cancelados pela concorrência após avanço da main; gate pós-merge da main final #45 aprovado. #42/#44 avançam na composição e correções já verificadas, preservando o gate factual de schema. A próxima rodada está preparada e revisada, ainda não iniciada: Dev #01 contrato/prévia readonly M2 de exceção pontual ao acordo; Dev #02 contrato F1 de recebimento manual integral após Concluido; Dev #03 contrato/prévia estreita de auditoria profissional com associação temporal. Contratos cedo e partes independentes avançam durante a revisão; o HOLD financeiro limita merge/publicação de schema dependente, sem pausa geral. Os prompts ficam fora do Git e exigem encaminhamento manual, sem gatilho por PR ou acompanhamento contínuo. M3/M4/G2/G3/F2 e decisões pendentes permanecem abertos.

## Responsáveis e identificação

| Chat                       | Escopo                            | Branch acordada                                  | Primeira entrega                                       |
| -------------------------- | --------------------------------- | ------------------------------------------------ | ------------------------------------------------------ |
| Cloud Agent - Dev #01      | Agenda e cadastros                | feat/cloud-agenda-2026-10-05                     | Contrato G2.2 e prévia de unificação sem escrita       |
| Cloud Agent - Dev #02      | Financeiro e planos               | feat/cloud-financeiro-2026-10-05                 | Direitos por contexto e termos financeiros versionados |
| Cloud Agent - Dev #03      | Administração e privacidade       | feat/cloud-privacidade-2026-10-05                | Inventário e prévia de encerramento sem escrita        |
| Cloud Agent - Orquestrador | Coordenação, revisão e integração | Branch própria quando precisar compor alterações | Registro de contratos, dependências e fila de PRs      |

Checkpoint de ativação: os três chats receberam seus escopos e publicaram contratos.
A [PR #37 de privacidade](https://github.com/OGabrielcm/app-agendamentos/pull/37) está em rascunho e a implementação estava em andamento durante a consulta.
Esses estados são um checkpoint, não acompanhamento permanente.
[Protocolo de consulta e retomada](protocolo-revisao-cloud-2026-10-05.md).

## Autorizações e responsabilidades

Gabriel autorizou merge e fechamento de PRs deste repositório.
Gabriel ativou a função após avaliar o plano. Revisão, correções de integração, testes, commits,
push, merges e fechamento justificado de PRs ocorrem autonomamente dentro do escopo autorizado;
não pedir confirmação por PR. Dev #01/#02/#03 não recebem autorização de merge próprio.

Os desenvolvedores mantêm a responsabilidade pelas funcionalidades e publicam contratos/PRs.
O orquestrador resolve a ordem, revisa, compõe arquivos compartilhados e confirma o resultado integrado.
Correções extensas devem voltar à frente responsável; correções localizadas de integração podem
ser realizadas em branch própria, com rastreabilidade e revisão independente.

Contratação ou consumo de serviços pagos, preços, política de retenção, alteração de credenciais,
migrations manuais de produção e eliminação de dados reais mantêm seus limites anteriores.
Não transformar desconhecimento de dívida, autorização ou inventário em permissão.
Como há publicação automática ligada em algum provedor, seu efeito entra na avaliação do merge.
Merge e CI não comprovam publicação ou schema correto no provedor.

## Ciclo de trabalho

1. Reconciliar o estado: ler os três chats, a main e as PRs; confirmar escopo, bloqueios e evidências.
2. Conferir os contratos publicados: versão, maturidade, commit exato, consumidores e critérios.
3. Organizar a fila: permitir avanço independente; colocar integrações dependentes depois do núcleo exigido.
4. Revisar cada PR: regras aprovadas, diff, autorização, isolamento, histórico, transações, interface e documentação.
5. Exigir e executar verificação proporcional: testes reais no SHA candidato e composição contra a main atual.
6. Integrar uma PR por vez: verificar novamente o HEAD aprovado e usar proteção contra mudança concorrente.
7. Confirmar merge, CI da main e evidências disponíveis de publicação; atualizar a fila e os documentos.
8. Repetir nas próximas fatias, consolidando somente as decisões de produto realmente pendentes.

Registro por fatia:
responsável, escopo/aceite, PR, base, SHA, contrato produzido/consumido, dependências,
arquivos compartilhados, migrations, evidências, bloqueios e próximo passo.
Estados distintos: em desenvolvimento, aguardando dependência, em revisão, ajustes solicitados,
apta para merge, integrada e publicada/verificada. Fechado com pendência não significa concluído.

## Ordem de integração por dependência

- Publicar cedo os três contratos; revisão desses contratos pode acontecer em paralelo.
- G2.2/G3 e inventário/prévias de privacidade podem avançar com suas limitações explícitas.
- Direitos e acordos financeiros integrados precedem as partes dependentes de M2/M3.
- Unificação persistente deve preservar também as referências financeiras efetivamente existentes.
- Transferência de propriedade final depende dos estados financeiros exigidos.
- Encerramento/exclusão final dependem de resolução de compromissos, inventário financeiro e retenção aprovada.
- A ordem não é terminar todo o Dev #02 antes dos demais; é integrar cada dependência necessária e liberar consumidores.

## Critérios de revisão e merge

Cada PR precisa de escopo útil, critérios de aceite, diff revisado e CI obrigatório verde no SHA final.
PR exclusivamente documental excluída pelo filtro de caminhos registra CI não acionado e suas verificações documentais; isso não representa uma execução de CI aprovada.
Persistência, isolamento, permissões revogadas, concorrência e rollback usam PostgreSQL real quando aplicáveis.
Mudança de fluxo exige jornada real afetada, além dos checks existentes.
Mock ou relatório de agente não substitui evidência de persistência, pagamento ou publicação.
Não repetir todos os testes do projeto por rotina: rodar os exigidos e os relevantes à composição e ao risco.
Qualquer mudança após a revisão exige rever o diff afetado e renovar a verificação necessária.

Arquivos compartilhados são compostos explicitamente, sem aceitar mecanicamente conflitos de snapshots.
Migrations já aplicadas são preservadas; novas provisórias são coordenadas antes da aplicação final.
Mudança de schema exige coerência do modelo, aplicação em QA real e preservação dos dados sintéticos;
teste de restauração é exigido quando a mudança afeta essa garantia.
Não rodar migration de produção para viabilizar merge sem a autorização correspondente.
Se o schema de produção não puder ser consultado, registrar a limitação e avaliar a compatibilidade concreta.

PRs substituídas, duplicadas ou abandonadas só são fechadas com motivo, vínculo da sucessora quando houver
e preservação do trabalho útil. Merge já encerra a PR integrada.
Não apagar branches ou histórico por rotina. Regressão após integração gera correção ou reversão
avaliada quanto ao schema e aos dados; não aplicar Down destrutivo automaticamente.

## Comunicação e decisões

Relatar resultados: integrado, aguardando revisão, dependência concreta, falha encontrada e próxima entrega.
Agrupar escolhas de negócio para Gabriel; não repetir regras aprovadas.
O Dev #02 já levantou cálculo/arredondamento, marco de vigência e primeiro ciclo dos acertos.
Antes de perguntar novamente, conferir as regras e se houve resposta no chat de origem.

As ferramentas atuais permitem ler e aguardar os chats, e operar o GitHub.
Não permitem enviar novos comandos diretamente aos três chats.
Contratos e pedidos de correção ficam no Git/PR; os responsáveis precisam consultar essas fontes.
Quando necessário, fornecer uma orientação curta pronta para encaminhar ao chat.
Não alegar que um comentário na PR acorda ou comanda automaticamente outro chat.

Acompanhamento e espera ocorrem durante as execuções deste chat.
Não prometer monitoramento contínuo fora das execuções sem um mecanismo de agendamento disponível.

## Fechamento do projeto

Manter para o fim: IA com modelo real, transporte externo de e-mail e campanha global de UX,
acessibilidade, outros navegadores e demonstração. Testes por funcionalidade continuam em cada fatia.
Após integrar as frentes, executar as jornadas que atravessam módulos e conferir cálculos,
retenção, migrações, restauração, documentação e evidências de publicação.
Separar implementado, integrado e publicado/verificado até o aceite final.

## Execução inicial da função ativa

Registrar o papel e a autorização vigente nos documentos pertinentes do repositório, em branch própria.
Criar o quadro inicial de frentes, contratos e PRs; conferir decisões pendentes e ferramentas.
Revisar as primeiras entregas disponíveis, começar pela próxima fatia apta e atualizar o estado.
