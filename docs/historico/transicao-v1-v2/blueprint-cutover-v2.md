Fonte histórica: [a92f7ff / docs/blueprint-cutover-v2.md](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/docs/blueprint-cutover-v2.md). Texto/evidências pertencem ao contexto de origem; produto e procedimentos atuais estão no [índice](../../README.md). Os endereços locais foram reconciliados sem renovar o aceite da origem.

# Blueprint: v2 como arquitetura única

> Corte concluído e publicado em 28/09/2026 no commit 5614a97. Registro de execução em entrega-v2-interna.md; este blueprint preserva o plano usado.

**Decisão de Gabriel em 28/09/2026:** todos os dados de domínio da v1 eram fictícios. Não migrar suas linhas. Retirar o assistente de IA antigo e fazer o corte total da v1; a v2 passa a ser o modelo do aplicativo.

**Base técnica:** `main` em `016444f8b9dba9898c00ac87331a7fa179624a13`, com CI anterior aprovado (37 testes unitários, 193 de integração e 13 de interface; o teste de IA real antigo era ignorado). A validação desse corte exigirá testes novos dos contratos mantidos. Não usar a aprovação anterior como prova da implementação nova.

## Dupla auditoria

| O que existe | Por que conflita com a decisão | Destino |
| --- | --- | --- |
| `Agendamentos`, `Clientes`, `Servicos`, `Prestadores`, `ServicoDisponibilidades` | Guardam os cadastros e intervalos sem dono de contexto; suas constraints não protegem `AgendamentosContextuais`. | Remover do modelo atual por nova migration estrutural. Manter arquivos das migrations históricas para criação reproduzível de um banco vazio. |
| Rotas `/api/agendamentos`, `/api/clientes`, `/api/servicos`, `/api/prestadores`, horários e disponibilidade da v1 | Aceitam escritas por papel global e podem oferecer uma segunda agenda. | Retirar controladores, serviços e interfaces exclusivos do protótipo. Testar que não criam reservas nem dados. |
| `Usuario.Papel` e `Usuario.PrestadorId` | Impõem uma função global e ligação a um prestador fictício; bloqueiam o mesmo usuário de operar a v2. | Preservar `AspNetUsers`, credenciais, links, sessões, auditoria e `CanManageUsers`. Retirar as duas colunas e os claims correspondentes. Permissões de empresa continuam no vínculo. |
| Telas Agenda, Clientes, Prestadores, Serviços e Disponibilidade da v1 | Mantêm dois caminhos para os mesmos conceitos. | Tornar o calendário contextual a entrada principal; manter Empresas, Atuação, Minha conta, Contas e Operação. Retirar telas e tipos exclusivos da v1. |
| Assistente `AssistantService` + Ollama atual | Só prepara reserva com IDs da v1; mantê-lo criaria uma ação morta ou uma segunda agenda. | Remover código, rota, UI, configuração e testes exclusivos. Uma futura IA v2 terá contrato próprio, conforme decisão de produto. |
| API de autenticação e operações | Pertencem às duas gerações; não dependem da agenda antiga como regra de negócio. | Reutilizar com conta pessoal única, gerência global de contas restrita e permissões empresariais por vínculo. |

O modelo v2 já possui exclusões GiST para profissional e espaço dentro de `AgendamentosContextuais`. Com os controladores de escrita antigos removidos e a tabela v1 retirada, não há segundo destino de reserva. Migrations históricas permanecem no repositório para aplicar `InitialCreate` e depois a migration de remoção em um banco novo.

## Contratos de saída

1. **Dados:** `AspNetUsers`, `BrowserSessions`, `AccountLinks`, `AuditEvents`, `OperationStates` e as tabelas contextuais permanecem. A migration nova remove somente tabelas/colunas específicas do protótipo e seus índices/constraints. Os registros antigos foram classificados como fictícios pelo responsável, mas um backup verificável precede qualquer aplicação na base hospedada.
2. **Identidade:** `sub` identifica a pessoa; `manageUsers` identifica o gestor de contas do sistema. Ter acesso a uma empresa depende de propriedade ou vínculo ativo e função consultados no banco. Um token antigo com claim `papel` não concede papel empresarial.
3. **Agenda:** entradas de calendário e cadastros usam `/api/v2`; a página do cliente pelo link continua pública apenas para o atendimento autorizado por token. Rotas antigas deixam de estar mapeadas. O assistente antigo deixa de ser exibido.
4. **Interface:** não há requisição à agenda antiga na inicialização. Link antigo de hash da SPA encaminha à agenda contextual sem criar escrita. Formulários manuais v2 permanecem utilizáveis.
5. **Operação:** health checks, backups, restauração, CORS, sessão e auditoria continuam. O painel não anuncia disponibilidade de uma IA retirada.

## Verificações obrigatórias antes de um commit ou PR

- Build Release e formatação sem diferenças; frontend compila e não contém import/rota v1.
- Migration gerada em nova revisão, SQL `Up` inspecionado e `Down` explicitamente bloqueado conforme ADR-37, modelo EF sem drift, aplicação em PostgreSQL descartável e em cópia de backup com contas/sessões preservadas. Não alterar migrations já aplicadas.
- Testes HTTP mostram 404 para rotas de negócio v1 e demonstram criação, isolamento, concorrência, série, cancelamento e link do cliente na v2. Testes de autenticação preservam bloqueio, recuperação de senha e revogação de sessão sem depender de `PrestadorId`.
- Navegação real exercita login, calendário particular/empresa, cadastro contextual e operação. O fluxo antigo de IA não aparece.
- Verificação dos scripts locais e do CI com dados contextuais; nenhuma semente ou smoke envia reservas às rotas retiradas.
- Diff sem segredos, sem dados fictícios da produção copiados para Git e sem mudanças de produto fora deste corte.

## Fatiamento e publicação

1. Remover o acoplamento das contas ao prestador e ao papel global, mantendo Identity e operações.
2. Retirar controladores/serviços/IA antigos e trocar a navegação pela v2. Extrair somente o saneamento de texto que serviços v2 ainda usam.
3. Gerar a migration estrutural; revisar a ordem dos drops e a preservação das tabelas compartilhadas.
4. Ajustar testes, scripts de QA e documentação; validar em PostgreSQL descartável e navegador real. Enviar a branch para revisão por PR. Não fazer merge automático em `main`.
5. A publicação hospedada requer janela de manutenção: o Railway hoje executa `migrate` em *pre-deploy*, quando a versão antiga pode ainda estar atendendo. Parar a escrita/instância antiga antes da migration destrutiva, migrar em ambiente controlado, subir a API e a UI novas, conferir `/health/ready` e smoke de autenticação/agenda. A ordem será revisada antes de qualquer comando na base publicada.

**Limites:** a decisão sobre qual nova função de IA ajudará na v2 continua pendente. O piloto manual sem cobrança foi aprovado depois deste corte e está no ADR-38. Essas escolhas não alteram a retirada da v1. Enquanto estiverem pendentes, não apresentar IA ou operação empresarial ampla como entregas completas.
