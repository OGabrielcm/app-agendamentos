# ADR.md — Architecture Decision Record

**Convenção:** cada decisão nova entra como uma nova entrada (append-only). Decisão descartada NÃO é apagada — vira histórico com status `superseded by ADR-N`. Todas as entradas abaixo foram decididas ao vivo durante a sessão de brainstorming de 2026-08-29 (não são reconstruções).

## Índice de decisões

Estados: **vigente**; **parcial** (parte particular vigente, parte empresarial congelada na interface); **congelado pelo ADR-79**; **substituído pelo ADR-N**. O estado descreve o escopo da decisão, não comprova implementação, teste ou publicação. Congelar a interface não desliga workers, remove regras de disponibilidade, revoga segurança ou apaga código e contratos do backend. O modo profissional continua sendo uma flag de interface.

Substituições de trechos específicos são indicadas na própria linha e preservam as demais regras. As [ADR-51](#adr-51--revisão-de-contato-coincidente-preserva-cadastros-e-decisão-explícita), [ADR-52](#adr-52--prévia-de-unificação-mantém-a-decisão-e-as-associações-intactas) e [ADR-76](#adr-76--registro-aberto-exige-contrato-próprio) ficam sem nova classificação (—), aguardando decisão de Gabriel; isso não desliga a detecção de duplicados existente nem reabre as PRs de autenticação congeladas.

A tabela segue a ordem histórica das entradas: ADR-65–67 aparecem depois da ADR-69. A ADR-78 registra a frente de autenticação das PRs #103 a #106, retomada pela [ADR-89](#adr-89--entrada-pública-cadastro-e-conversa-com-a-ia-no-mvp).

| ADR | Título curto | Situação |
| --- | --- | --- |
| [ADR-01](#adr-01--backend-em-c--net-8-com-arquitetura-em-camadas-versão-do-net-corrigida-ver-adr-09) | Backend .NET em camadas | vigente; runtime superado pela [ADR-09](#adr-09--correção-net-8--net-10) |
| [ADR-02](#adr-02--entity-framework-core-como-orm) | Entity Framework Core | vigente |
| [ADR-03](#adr-03--hospedagem-railway-backend--postgres--vercel-frontend) | Railway e Vercel | substituído pela [ADR-81](#adr-81--retirada-da-vercel-e-centralização-da-hospedagem-no-railway) quanto à Vercel; produção aguarda corte |
| [ADR-04](#adr-04--concorrência-via-constraint-de-exclusão-no-postgres-exclude-using-gist) | Exclusões de concorrência no PostgreSQL | vigente; schema v1 encerrado pela [ADR-36](#adr-36--v2-assume-o-domínio-e-encerra-o-protótipo-v1) |
| [ADR-05](#adr-05--autenticação-jwt-próprio-via-aspnet-core-identity) | JWT com Identity | vigente |
| [ADR-06](#adr-06--monorepo) | Monorepo | vigente |
| [ADR-07](#adr-07--vínculo-opcional-entre-usuário-e-prestador) | Vínculo de usuário com prestador v1 | substituído pelo [ADR-36](#adr-36--v2-assume-o-domínio-e-encerra-o-protótipo-v1) (vínculo de identidade v1) |
| [ADR-08](#adr-08--estratégia-de-branches-main--staging-bancada-de-teste--feat-por-tarefa) | Branches por tarefa | vigente conforme [AGENTS](AGENTS.md) |
| [ADR-09](#adr-09--correção-net-8--net-10) | Runtime .NET 10 | vigente |
| [ADR-10](#adr-10--regras-operacionais-aprovadas-na-revisão-do-mvp) | Regras operacionais do MVP | vigente; regras do MVP atualizadas pelas [ADR-18](#adr-18--evolução-autorizada-e-assistente-de-ia-sem-escrita), [ADR-36](#adr-36--v2-assume-o-domínio-e-encerra-o-protótipo-v1) e [ADR-80](#adr-80--agenda-profissional-expediente-fatos-de-presença-e-bloqueios-pessoais) |
| [ADR-11](#adr-11--detalhamento-técnico-dos-contratos-e-consistência-das-escritas) | Contratos e escritas consistentes | vigente; fundamentos transacionais preservados, código v1 retirado pela [ADR-36](#adr-36--v2-assume-o-domínio-e-encerra-o-protótipo-v1) |
| [ADR-12](#adr-12--roteiro-por-entregas-e-autorização-entre-fases) | Entregas e autorização entre fases | vigente; pausas entre fases superadas pela [ADR-16](#adr-16--interface-reactvite-e-sessão-em-memória) |
| [ADR-13](#adr-13--base-executável-da-fase-2) | Base executável da fase 2 | vigente |
| [ADR-14](#adr-14--autenticação-cadastros-e-fronteira-transacional-da-fase-3) | Autenticação e transações da fase 3 | vigente; Identity e segurança preservados pela [ADR-36](#adr-36--v2-assume-o-domínio-e-encerra-o-protótipo-v1), negócio v1 retirado |
| [ADR-15](#adr-15--núcleo-de-agendamento-e-garantia-de-overlap) | Agendamento e overlap | substituído pelo [ADR-36](#adr-36--v2-assume-o-domínio-e-encerra-o-protótipo-v1) no núcleo v1; garantias de concorrência preservadas nas [ADR-25](#adr-25--agenda-particular-v2-aditiva-antes-do-vínculo-empresarial) e [ADR-27](#adr-27--agendamento-empresarial-restrito-ao-acordo-aceito) |
| [ADR-16](#adr-16--interface-reactvite-e-sessão-em-memória) | React/Vite e sessão em memória | vigente |
| [ADR-17](#adr-17--publicação-e-respostas-seguras-atrás-do-proxy) | Publicação e proxy | vigente; migração preparada na [ADR-74](#adr-74--preparar-frontend-e-api-na-mesma-imagem-railway) |
| [ADR-18](#adr-18--evolução-autorizada-e-assistente-de-ia-sem-escrita) | Evolução e IA sem escrita | vigente; parcialmente substituída pelas [ADR-36](#adr-36--v2-assume-o-domínio-e-encerra-o-protótipo-v1) e [ADR-48](#adr-48--primeira-fase-da-ia-ordena-fatos-de-leitura-autorizados) |
| [ADR-19](#adr-19--gestão-de-contas-e-sessão-revogável-do-navegador) | Contas e sessão revogável | parcial; sessão/administração global preservadas; identidade e papéis globais v1 substituídos pela [ADR-36](#adr-36--v2-assume-o-domínio-e-encerra-o-protótipo-v1); interface empresarial congelada pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) |
| [ADR-20](#adr-20--operação-local-e-auditoria-transacional) | Operação local e auditoria | vigente |
| [ADR-21](#adr-21--nome-models-para-classes-de-domínio) | Classes de domínio em Models | vigente |
| [ADR-22](#adr-22--evolução-para-múltiplos-contextos-por-etapas) | Evolução para múltiplos contextos | parcial; atuação particular vigente, empresa congelada pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge); transição v1 encerrada pela [ADR-36](#adr-36--v2-assume-o-domínio-e-encerra-o-protótipo-v1) |
| [ADR-23](#adr-23--clientes-v2-com-propriedade-explícita-sem-atribuição-automática-dos-legados) | Clientes v2 com proprietário explícito | parcial; clientes particulares vigentes, empresa congelada pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge); transição v1 encerrada pela [ADR-36](#adr-36--v2-assume-o-domínio-e-encerra-o-protótipo-v1) |
| [ADR-24](#adr-24--catálogo-v2-isolado-e-modelo-empresarial-explícito) | Catálogo v2 por contexto | parcial; catálogo particular vigente, empresa congelada pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge); transição v1 encerrada pela [ADR-36](#adr-36--v2-assume-o-domínio-e-encerra-o-protótipo-v1) |
| [ADR-25](#adr-25--agenda-particular-v2-aditiva-antes-do-vínculo-empresarial) | Agenda particular v2 | vigente; transição v1 encerrada pela [ADR-36](#adr-36--v2-assume-o-domínio-e-encerra-o-protótipo-v1) |
| [ADR-26](#adr-26--convite-como-proposta-e-origem-dos-períodos-contratados) | Convite e períodos contratados | congelado pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) na interface |
| [ADR-27](#adr-27--agendamento-empresarial-restrito-ao-acordo-aceito) | Agenda empresarial pelo acordo | congelado pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) na interface |
| [ADR-28](#adr-28--calendário-pessoal-agregado-sem-ampliar-escopo-empresarial) | Calendário pessoal agregado | parcial; calendário particular vigente, interface empresarial congelada pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge); bloqueios contratuais existentes preservados |
| [ADR-29](#adr-29--escrita-particular-inicial-sem-antecipar-comunicação-ao-cliente) | Escrita particular inicial | vigente |
| [ADR-30](#adr-30--opções-empresariais-derivadas-do-acordo-vigente) | Opções empresariais pelo acordo | congelado pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) na interface |
| [ADR-31](#adr-31--marcação-empresarial-guiada-pelo-acordo-com-confirmação-da-exceção) | Marcação empresarial guiada | congelado pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) na interface |
| [ADR-32](#adr-32--ação-empresarial-por-atendimento-visível) | Ações por atendimento empresarial | congelado pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) na interface |
| [ADR-33](#adr-33--prévia-revisável-e-gravação-atômica-de-série-particular) | Série particular atômica | vigente; backend e criação de série presentes no código da interface profissional |
| [ADR-34](#adr-34--série-empresarial-usa-o-acordo-vigente-por-ocorrência) | Série empresarial por ocorrência | congelado pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) na interface |
| [ADR-35](#adr-35--link-do-cliente-como-segredo-individual-e-revogável) | Link individual do cliente | vigente |
| [ADR-36](#adr-36--v2-assume-o-domínio-e-encerra-o-protótipo-v1) | Corte da v1 para a v2 | vigente |
| [ADR-37](#adr-37--corte-sem-reversão-por-down-e-backups-por-versão) | Backup e correção sem Down | vigente |
| [ADR-38](#adr-38--piloto-interno-não-representa-assinatura-paga) | Piloto e assinatura paga | congelado pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) na interface |
| [ADR-39](#adr-39--vault-obsidian-vivo-e-portátil) | Vault Obsidian | vigente |
| [ADR-40](#adr-40--proprietário-atende-mediante-acordo-explícito-e-espaço-preserva-compromissos) | Acordo do proprietário e espaços | congelado pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) na interface |
| [ADR-41](#adr-41--convite-empresarial-não-redefine-senha-de-conta-existente) | Convite sem redefinir senha existente | congelado pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) na interface |
| [ADR-42](#adr-42--comunicação-começa-em-fila-durável-e-caixa-de-testes-local) | Comunicação em caixa local | congelado pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) na interface; fila de captura local do backend preservada, inclusive no particular |
| [ADR-43](#adr-43--proposta-conserva-o-atendimento-e-reserva-a-alternativa-separadamente) | Proposta e reserva alternativa | parcial; proposta particular vigente, interface empresarial congelada pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) |
| [ADR-44](#adr-44--transferência-registra-origem-e-exige-serviço-compatível) | Transferência com origem | congelado pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) na interface |
| [ADR-45](#adr-45--acordo-semanal-muda-por-proposta-versionada-sem-perder-reservas) | Alteração versionada do acordo | congelado pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) na interface |
| [ADR-46](#adr-46--saída-aprovada-bloqueia-reservas-e-só-conclui-sem-pendências) | Saída com pendências resolvidas | congelado pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) na interface |
| [ADR-47](#adr-47--conclusão-automática-da-saída-exige-resolução-explícita) | Gatilho da conclusão de saída | congelado pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) na interface |
| [ADR-48](#adr-48--primeira-fase-da-ia-ordena-fatos-de-leitura-autorizados) | IA local com leitura autorizada | vigente |
| [ADR-49](#adr-49--exportação-pessoal-básica-usa-snapshot-e-projeção-explícita) | Exportação pessoal por projeção | vigente |
| [ADR-50](#adr-50--propostas-futuras-de-série-preservam-decisão-individual) | Propostas futuras de série | parcial; backend particular vigente e interface empresarial congelada pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge); propostas em lote ocultas no modo profissional |
| [ADR-51](#adr-51--revisão-de-contato-coincidente-preserva-cadastros-e-decisão-explícita) | Revisão de contato coincidente | — |
| [ADR-52](#adr-52--prévia-de-unificação-mantém-a-decisão-e-as-associações-intactas) | Prévia de unificação | — |
| [ADR-53](#adr-53--inventário-readonly-não-concede-elegibilidade-de-exclusão-ou-encerramento) | Inventário sem execução destrutiva | parcial; inventário pessoal vigente, encerramento empresarial congelado pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge); execução destrutiva continua bloqueada |
| [ADR-54](#adr-54--auditoria-particular-associa-ação-e-recurso-ao-titular) | Auditoria particular por recurso | vigente |
| [ADR-55](#adr-55--direitos-pagos-e-condições-futuras-com-origem-verificável) | Direitos pagos e origem financeira | parcial; direito pago particular vigente, capacidade e planos empresariais congelados pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) |
| [ADR-56](#adr-56--exportação-empresarial-operacional-básica-separa-o-recorte-financeiro) | Exportação empresarial operacional | congelado pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) na interface |
| [ADR-57](#adr-57--termos-completos-e-captura-financeira-preservam-origem) | Termos e captura financeira | parcial; captura de preço particular vigente, termos de acordo empresariais congelados pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) |
| [ADR-58](#adr-58--consulta-profissional-usa-prova-da-raiz-atual-e-declara-cobertura-parcial) | Auditoria profissional com prova temporal | congelado pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) na interface |
| [ADR-59](#adr-59--declaração-manual-de-recebimento-conserva-captura-e-autoria) | Recebimento manual | parcial; recebimento particular vigente, modalidades empresariais congeladas na interface pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) |
| [ADR-60](#adr-60--prévia-m2-isola-a-consulta-fora-do-acordo) | Prévia M2 fora do acordo | congelado pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) na interface |
| [ADR-61](#adr-61--identidade-corrente-preserva-referências-históricas-e-resposta-persistida) | Identidade corrente e fatos históricos | parcial; identidade particular e referências históricas preservadas, interface empresarial congelada pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge); sem novo congelamento da unificação particular |
| [ADR-62](#adr-62--exceção-m2-depende-de-dois-aceites-atuais-e-não-retém-o-horário) | M2 com dois aceites e sem hold | congelado pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) na interface |
| [ADR-63](#adr-63--f2-começa-pela-despesa-única-pessoal-do-titular) | Despesa pessoal única F2 | vigente |
| [ADR-64](#adr-64--ci-usa-runner-self-hosted-enquanto-a-franquia-actions-estiver-bloqueada) | Runner self-hosted | substituído pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) como política obrigatória de CI; executor self-hosted dos workflows manuais preservado |
| [ADR-68](#adr-68--separar-integração-da-main-e-publicação-git-do-frontend) | Guarda Git do frontend | substituído pela [ADR-81](#adr-81--retirada-da-vercel-e-centralização-da-hospedagem-no-railway) quanto à guarda Vercel; limite de produção preservado |
| [ADR-69](#adr-69--guarda-vercel-acompanha-o-root-directory-efetivo) | Guarda Vercel na raiz efetiva | substituído pela [ADR-81](#adr-81--retirada-da-vercel-e-centralização-da-hospedagem-no-railway) |
| [ADR-65](#adr-65--prova-de-consentimento-m2-conserva-fatos-e-identidade-histórica) | Consentimento e identidade M2 | congelado pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) na interface |
| [ADR-66](#adr-66--f2-protege-dois-fatos-financeiros-e-sua-visibilidade-pessoal) | Despesa e pagamento F2 | vigente |
| [ADR-67](#adr-67--auditoria-m2f2-usa-prova-nominal-do-produtor-e-raiz-corrente) | Auditoria nominal M2/F2 | parcial; F2 pessoal vigente, M2 empresarial congelada na interface pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) |
| [ADR-70](#adr-70--registro-de-ciclo-pago-empresarial-exige-administrador-global) | Ciclo pago por administrador global | congelado pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) na interface |
| [ADR-71](#adr-71--correção-a2-conserva-histórico-e-limita-a-vigência-inicial) | Correção e limites iniciais A2 | congelado pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) na interface; vigência mensal definida na [ADR-75](#adr-75--planos-mensais-e-contratação-manual) |
| [ADR-72](#adr-72--ritmo-de-entrega-proporcional-ao-risco) | Entrega proporcional ao risco | vigente; requisitos de CI substituídos pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) |
| [ADR-73](#adr-73--anulação-a2-inclui-ciclos-encerrados) | Anulação de ciclo encerrado | congelado pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) na interface |
| [ADR-74](#adr-74--preparar-frontend-e-api-na-mesma-imagem-railway) | Frontend e API na imagem Railway | vigente |
| [ADR-75](#adr-75--planos-mensais-e-contratação-manual) | Planos mensais e contratação manual | parcial; plano pessoal preservado, planos empresariais congelados pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge); PR #97 continua congelada |
| [ADR-76](#adr-76--registro-aberto-exige-contrato-próprio) | Cadastro aberto com contrato próprio | — |
| [ADR-77](#adr-77--staging-sintético-isolado-no-railway) | Staging sintético isolado | vigente; Wait for CI substituído pelo [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge), que define flag profissional e seed sem vínculo |
| [ADR-78](#adr-78--cadastro-confirmado-e-implementação-sintética-de-autenticação) | Cadastro confirmado e autenticação sintética | vigente; integrada pelas #103 a #106 após a [ADR-89](#adr-89--entrada-pública-cadastro-e-conversa-com-a-ia-no-mvp); envio externo e dados reais seguem fechados |
| [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) | Foco no autônomo e verificação local | vigente |
| [ADR-80](#adr-80--agenda-profissional-expediente-fatos-de-presença-e-bloqueios-pessoais) | Expediente, presença e bloqueios pessoais | vigente |
| [ADR-81](#adr-81--retirada-da-vercel-e-centralização-da-hospedagem-no-railway) | Retirada da Vercel e hospedagem Railway | vigente; corte de produção continua fechado |
| [ADR-82](#adr-82--financeiro-do-autônomo-em-abas) | Financeiro do autônomo em abas | vigente |
| [ADR-83](#adr-83--remarcação-direta-do-autônomo) | Remarcação direta do autônomo | vigente |
| [ADR-84](#adr-84--servidor-mcp-interno-sem-biblioteca-nova) | Servidor MCP interno sem biblioteca nova | vigente |
| [ADR-85](#adr-85--criar-atendimento-pela-ia-só-com-confirmação) | Criar atendimento pela IA só com confirmação | vigente; ferramenta MCP integrada |
| [ADR-86](#adr-86--conversa-com-roteador-trocável-e-sem-modelo-externo) | Conversa com roteador trocável e sem modelo externo | vigente; backend e tela integrados |
| [ADR-87](#adr-87--haiku-55-como-roteador-da-conversa-só-no-staging) | Haiku 5.5 como roteador da conversa, só no staging | vigente; aprovado por Gabriel em 10/11, chave ainda não configurada |
| [ADR-88](#adr-88--avisos-da-cota-e-teste-do-financeiro-no-plano-grátis) | Avisos da cota e teste do Financeiro no plano grátis | vigente; avisos e teste do Financeiro integrados |
| [ADR-89](#adr-89--entrada-pública-cadastro-e-conversa-com-a-ia-no-mvp) | Entrada pública, cadastro e conversa com a IA no MVP | vigente; landing page, cadastro sintético e conversa integrados; envio externo e dados reais pendentes |
| [ADR-90](#adr-90--nome-do-produto-atendaly) | Nome do produto: Atendaly | vigente |
| [ADR-91](#adr-91--período-personalizado-do-financeiro-sem-limite-de-31-dias) | Período personalizado do Financeiro sem limite de 31 dias | vigente |
| [ADR-92](#adr-92--remetente-subdomínio-e-transporte-provider-do-resend) | Remetente, subdomínio e transporte provider do Resend | vigente; destinatários reais por configuração |
| [ADR-93](#adr-93--retenção-de-90-dias-e-só-e-mails-de-conta-no-envio-externo) | Retenção de 90 dias e só e-mails de conta no envio externo | vigente; limpeza diária implementada |
| [ADR-94](#adr-94--textos-legais-por-rascunho-revisado-por-gabriel) | Textos legais por rascunho revisado por Gabriel | vigente; versão 1.0 aprovada, publicação pendente |
| [ADR-95](#adr-95--revisão-sem-codex-por-agente-revisor-independente) | Revisão sem Codex, por agente revisor independente | vigente |
| [ADR-96](#adr-96--ciclo-pago-pessoal-registrado-pelo-administrador) | Ciclo pago pessoal registrado pelo administrador | vigente |
| [ADR-97](#adr-97--assistente-com-haiku-na-produção) | Assistente com Haiku na produção | vigente |
| [ADR-100](#adr-100--módulo-de-empresa-desligado-no-servidor-por-padrão) | Módulo de empresa desligado no servidor por padrão | vigente |

---

## ADR-01 · Backend em C# / .NET 8 com arquitetura em camadas [versão do .NET corrigida, ver ADR-09]

**Data:** 2026-08-29
**Contexto:** Projeto de treinamento; o time vai apresentar o projeto e responder perguntas sobre services/repositories/interfaces. O PRD é agnóstico de stack.
**Decisão:** ASP.NET Core Web API, projeto único, camadas Controller → Service → Repository, com interfaces em cada camada e injeção de dependência nativa do .NET.
**Alternativas descartadas:**

- Clean Architecture completa (Domain/Application/Infrastructure/API separados) — mais boilerplate do que o valor de aprendizado justifica para este MVP.
  **Impacto:** Estrutura fácil de explicar em apresentação/entrevista; todo código novo segue o mesmo padrão de dependência unidirecional.

---

## ADR-02 · Entity Framework Core como ORM

**Data:** 2026-08-29
**Contexto:** Time queria "Postgres cru" mas também não queria gerenciar conexão/abertura de banco manualmente. Avaliadas 3 opções: Dapper, Npgsql puro (ADO.NET), EF Core.
**Decisão:** EF Core (provider Npgsql) para todo o CRUD via LINQ; SQL bruto só na migration manual da constraint de concorrência (ADR-04).
**Alternativas descartadas:**

- Dapper — exigiria escrever SQL manual em todo Repository; o time preferiu o ORM completo.
- Npgsql puro — exigiria mapeamento manual linha a linha; descartado pelo mesmo motivo.
  **Impacto:** Migrations automáticas para 90% do schema; a query de conflito de horário fica em LINQ (Etapa 4), só a constraint de exclusão (Etapa 5) usa SQL bruto.

---

## ADR-03 · Hospedagem: Railway (backend + Postgres) + Vercel (frontend)

**Data:** 2026-08-29
**Contexto:** Vercel não hospeda nativamente aplicações ASP.NET Core (sem runtime oficial para C#/.NET rodando como servidor).
**Decisão:** Backend + Postgres no Railway (suporta Docker/.NET nativamente, Postgres gerenciado no mesmo painel). Frontend (quando decidido) na Vercel, independente do framework escolhido.
**Alternativas descartadas:**

- Render — equivalente ao Railway, mas Railway foi a preferência do usuário.
- Azure App Service — ambiente "nativo" para .NET, mas free tier mais limitado/complexo para um projeto de treinamento.
  **Impacto:** Dois provedores de hospedagem em vez de um só (trade-off aceito pela limitação técnica do Vercel com C#).

---

## ADR-04 · Concorrência via constraint de exclusão no Postgres (`EXCLUDE USING gist`)

**Data:** 2026-08-29
**Contexto:** PRD exige que dois agendamentos conflitantes nunca sejam salvos, mesmo sob concorrência real (duas pessoas agendando o mesmo horário ao mesmo tempo). É o núcleo técnico do projeto.
**Decisão:** Duas constraints `EXCLUDE USING gist` (extensão `btree_gist`) — uma por prestador, uma global para serviços sem prestador — como garantia definitiva a nível de banco. Pré-checagem no Service só para mensagem de erro amigável.
**Alternativas descartadas:**

- Lock + verificação em transação (`SELECT ... FOR UPDATE`) — depende de todo caminho de código usar o lock certo; mais fácil de ter uma brecha.
- Verificação otimista com retry — menos previsível, mais complexo de explicar e testar.
  **Impacto:** A garantia não depende do código da aplicação, só do banco — ponto forte para a apresentação técnica do projeto. Detalhe completo em SDD §6.

---

## ADR-05 · Autenticação: JWT próprio via ASP.NET Core Identity

**Data:** 2026-08-29
**Contexto:** RF09 do PRD exige login simples para atendente/prestador. Ninguém do time trabalhou com JWT antes.
**Decisão:** ASP.NET Core Identity para gerenciar usuários/senha + emissão de JWT próprio no login, sem refresh token no MVP.
**Alternativas descartadas:**

- Cookie session — mais simples, mas complica se front (Vercel) e back (Railway) ficarem em domínios diferentes (CORS + cookie cross-site).
- Auth0/serviço externo — menos código, mas terceiriza exatamente a parte que o time quer entender para a apresentação.
  **Impacto:** RoadMap Etapa 2 inclui documentação didática (`docs/auth.md`) explicando JWT para o time antes de implementar.

---

## ADR-06 · Monorepo

**Data:** 2026-08-29
**Contexto:** Time de 3 pessoas, backend e frontend vivem juntos por enquanto.
**Decisão:** Um repositório só, pastas `/backend` e `/frontend`.
**Alternativas descartadas:**

- Dois repositórios separados — mais overhead de coordenação para um time desse tamanho.
  **Impacto:** Revisão cruzada mais fácil; PRs podem tocar as duas pastas quando necessário.

---

## ADR-07 · Vínculo opcional entre Usuário e Prestador

**Data:** 2026-08-29
**Contexto:** PRD tem `Usuario` (login) e `Prestador` (cadastro do profissional) como entidades separadas, mas um usuário pode ser também um prestador.
**Decisão:** `Usuario.PrestadorId` é uma FK opcional para `Prestador.Id`. Um usuário com papel Prestador precisa também existir como registro `Prestador` para aparecer na agenda.
**Alternativas descartadas:**

- Usuário e Prestador totalmente desligados — mais simples, mas impede filtrar "minha agenda" automaticamente para um prestador logado.
  **Impacto:** Ver SDD §4.2.

---

## ADR-08 · Estratégia de branches: main + staging (bancada de teste) + feat por tarefa

**Data:** 2026-09-01
**Contexto:** Time de 3 pessoas (2 backend, 1 frontend) precisava de uma organização de branches com um ambiente de teste antes de produção. O repositório é privado no plano gratuito do GitHub, que não libera branch protection rules nem repository rulesets para repositório privado (API retorna 403 "Upgrade to GitHub Pro or make this repository public") — a garantia de "nada quebrado chega em `main`" depende de disciplina de time + CI + code review, não de trava técnica do GitHub.
**Decisão:**

- `main` — produção, só recebe merge via PR revisado vindo de uma branch `feat/`.
- `staging` — bancada de testes descartável (não uma branch de integração linear): cada um publica o estado atual da própria branch ali pra validar antes do PR, e como é compartilhada pelos 3, o time se organiza por combinado verbal (avisar antes de subir algo) em vez de ferramenta.
- `feat/<nome>-<tarefa>` — uma branch por tarefa, criada a partir de `main`, nomeada com quem está fazendo (ex: `feat/emmanuel-uchoa-cadastro-prestador`). Curta duração, apagada após o merge.
  **Alternativas descartadas:**
- Branch fixa e duradoura por pessoa (`dev/emmanuel`, `dev/gabriel`, `dev/marcela`) — tende a divergir de `main` ao longo do tempo e gerar merges dolorosos; trocado por branch por tarefa.
- `staging` como branch de integração linear (merge de todo mundo acumulando ali antes de promover pra `main` com outro PR) — mais fiel ao conceito clássico de staging, mas gera conflito constante numa branch compartilhada por 3 pessoas sem coordenação de merge. O time preferiu o modelo de bancada descartável, mais simples de operar sem ferramenta extra.
- Hook de pré-push compartilhado (`.githooks/`) pra bloquear push direto em `main`/`staging` — descartado por ninguém do time ter experiência com githooks; preferiram disciplina de PR simples.
- GitHub Pro (~US$4/mês) pra branch protection real — não descartado definitivamente, só adiado; pode ser revisitado se a disciplina de time não se sustentar na prática.
  **Impacto:** Ver `padroes/git.md` para o fluxo completo por tarefa.

---

## ADR-09 · Correção: .NET 8 → .NET 10

**Data:** 2026-09-01
**Contexto:** ADR-01 fixou C# / .NET 8 sem que isso tivesse sido de fato uma decisão discutida — foi escrito como padrão, sem checar se era a versão certa pra começar um projeto novo na data atual. A Microsoft alterna LTS (suporte de 3 anos) e STS (suporte de 18 meses) a cada versão anual em novembro: .NET 8 (nov/2023) é LTS com suporte até novembro de 2026 — a poucos meses de expirar a partir de hoje; .NET 10 (nov/2025) é o LTS seguinte, com suporte até aproximadamente novembro de 2028.
**Decisão:** Trocar a versão do runtime para **.NET 10 (LTS)** em todos os documentos do projeto. A arquitetura em camadas e as demais decisões de ADR-01 permanecem inalteradas — só a versão do runtime muda.
**Alternativas descartadas:**

- Manter .NET 8 — descartado por o suporte LTS expirar poucos meses depois do início do projeto, o que obrigaria uma migração de versão logo no meio do desenvolvimento.
  **Impacto:** SDD.md, CLAUDE.md, README.md, RoadMap.md e a skill `agendamentos-conventions` atualizados para `.NET 10`. Nenhum código foi escrito ainda (projeto ainda na fase de documentação — Etapa 0 do RoadMap não iniciada), então a correção não tem custo de migração real.

---

## ADR-10 · Regras operacionais aprovadas na revisão do MVP

**Data:** 2026-09-05
**Status:** aprovado por Gabriel, resposta “aceito todas” às cinco decisões apresentadas via grill-me/grilling. Complementa ADR-07; não altera a stack nem a garantia de overlap de ADR-04.

**Contexto:** o planejamento original não fechava alterações de serviço com reservas, preservação de histórico, tempo, provisionamento e conclusão. A execução autorizada é documental; implementação depende de nova liberação.

**Decisões de produto:**

1. Bloquear alteração de duração/RequerPrestador enquanto houver reservas futuras; permitir editar nome/preço.
2. Excluir cliente/serviço/prestador somente sem reservas vinculadas; preservar histórico por inativação, bloqueada enquanto houver reservas futuras a resolver.
3. Aceitar apenas novos horários futuros, com início/fim no mesmo dia e um único fuso configurado para a unidade.
4. Provisionar primeiro atendente e demais contas por procedimento administrativo documentado usando Identity, sem senha fixa, sem cadastro público nem tela de gestão de usuários.
5. Atendente conclui manualmente após o horário final; concluídos não são cancelados/reagendados.

**Alternativas não adotadas:** recalcular reservas por edição de serviço; apagar cadastros com histórico; admitir reservas no passado/atravessando meia-noite; criar tela de contas nesta versão; conclusão automática.

**Impacto:** Ativo em Serviço e Cliente; restrições de exclusão; validações temporais; comando concluir; cenários adicionais. A cascata de disponibilidade já definida permanece. RF10 também formaliza a leitura restrita do prestador já prevista no fluxo de telas; não é um novo papel.

## ADR-11 · Detalhamento técnico dos contratos e consistência das escritas

**Data:** 2026-09-05
**Status:** especificado na revisão documental autorizada; ainda não implementado/verificado em runtime. Decisões técnicas do agente para viabilizar ADR-10, distintas das cinco escolhas expressamente respondidas por Gabriel.

**Decisão:** consulta de horários recebe prestador quando exigido; políticas e escopo de leitura são aplicados na API; contratos HTTP estão em docs/api.md. Status é persistido como texto para ser compatível com o SQL de exclusão. Usuário utiliza Identity e não um hash próprio paralelo.

Escritas de cadastros, disponibilidade e reservas executam suas leituras decisórias e mudanças em transação Serializable. Repetir toda a operação com novo contexto em 40001/40P01, até três tentativas; esgotamento retorna conflito compreensível. Exclusion constraints permanecem como garantia de overlap. Não ampliar a exceção de SQL manual para introduzir locks explícitos neste desenho.

**Alternativas consideradas:** apenas transação Read Committed deixa lacunas entre configuração e reserva; locks explícitos em todos os caminhos também poderiam coordenar as operações, mas ampliam o protocolo manual e exigiriam revisar a restrição de SQL em ADR-02. Serializable foi escolhido para o volume pequeno previsto; custo de repetição deve ser testado.

**Impacto:** contexto/transação compartilhados na tentativa, sem commits por Repository; repetição inclui commit e validações; testes concorrentes e rollback obrigatórios. Este ADR complementa ADR-04: exclusão de intervalos e consistência entre tabelas são garantias distintas. A estratégia é sustentada pela documentação de isolamento do PostgreSQL referenciada no SDD, não por testes já executados no projeto.

## ADR-12 · Roteiro por entregas e autorização entre fases

**Data:** 2026-09-05
**Status:** revisão documental conforme solicitação de Gabriel.

**Decisão:** RoadMap vigente em sete fases por resultado, sem atribuição individual; manter etapas 0–13 e divisão antiga como histórico. Testes acompanham o comportamento; hospedagem não é dependência para setup local. A rodada atual conclui contratos e apresenta alterações antes da autorização para implementar. Publicar recursos externos é uma fase posterior, não autorizada nesta rodada.

**Impacto:** roteiro anterior preservado em RoadMap-historico-2026-09-01.md; PROGRESS distingue documentação concluída de implementação pendente. ADR-08 e padroes/git.md continuam regendo branches e revisão.

---

## ADR-13 · Base executável da fase 2

**Data:** 2026-09-08
**Status:** implementado no escopo autorizado da fase 2; sem publicação externa.

**Decisões técnicas:** SDK 10.0.400 (latestPatch), EF Core/Identity/dotnet-ef 10.0.11, Npgsql EF 10.0.3, PostgreSQL 18.6, xUnit 2.9.3, Testcontainers 4.15.0. Versões diretas fixadas e transitivas travadas em lockfiles; ferramenta EF em manifesto local. Compatibilidade verificada por restore/build e banco real, não inferida apenas da numeração. Acesso a dados segue a configuração por DI do [provider Npgsql](https://www.npgsql.org/efcore/); banco de teste usa o [módulo PostgreSQL do Testcontainers](https://dotnet.testcontainers.org/modules/postgres/).

**Schema:** IdentityDbContext com Usuario; campos Ativo em catálogos; status/papel como texto, checks e FKs restritivas; preço numeric(12,2). A extensão btree_gist é declarada no modelo e instalada pelo provider/migration, além do init idempotente do Compose. As exclusões de overlap continuam adiadas à fase 4, sem endpoint de reservas nesta base.

**Operação:** somente health checks anônimos /health/live e /health/ready, sem payload de negócio; readiness verifica banco/schema sem migrar. Essa exceção explicita a observação de infraestrutura, sem liberar endpoints de negócio. API requer conexão e fuso IANA; JWT e provisionamento entram na fase 3. Não há usuário com senha padrão.

**CI:** build, format, restore travado, testes reais e checagem de drift; sem deploy por escopo da fase autorizada. Manter ADR-08 para branches (a recomendação genérica de GitHub Flow/deploy automático da skill de infraestrutura não substitui o acordo do projeto).

---

## ADR-14 · Autenticação, cadastros e fronteira transacional da fase 3

**Data:** 2026-09-08
**Status:** implementado no escopo autorizado da fase 3; sem publicação externa nesta rodada.

**Autenticação:** Identity com e-mail normalizado único (migration UniqueUserEmail), senha mínima de 12 caracteres conforme política documentada, JWT HS256 de quatro horas com validação integral. SecurityStamp é conferido por requisição para revogar tokens ao redefinir senha; esta escolha acrescenta uma consulta de conta por chamada, aceitável no volume do MVP. Login usa mensagem genérica, lockout de cinco falhas/15 minutos e limite local de 20 requisições/minuto/IP. O provisionamento/reset é comando administrativo com senha em entrada oculta/stdin, nunca em argumentos ou endpoint público.

**Arquitetura:** Controllers traduzem HTTP; CatalogService e AgendaService decidem regras; IRepository reúne acesso aos cadastros relacionados; IUnitOfWork isola cada tentativa em novo DbContext/transação Serializable. Repositories não fazem commits. Repetição cobre SaveChanges/commit e reconhece PostgresException em toda a cadeia de exceções do provider, inclusive InvalidOperationException → DbUpdateException → PostgresException. Nenhuma falha de rede com commit desconhecido recebe retry cego.

**Escopo:** leitura da agenda foi incluída para comprovar isolamento de prestador. Atualização de disponibilidade executa cascata atômica porque a rota não pode ignorar agendamentos existentes; a fase 4 integrará essa operação à criação de reservas concorrentes. Não implementar criação/cancelamento/reagendamento, horários livres, conclusão ou exclusões de overlap nesta rodada. Contratos principais permanecem os aprovados; preço é validado na precisão do numeric(12,2), sem arredondamento silencioso na API.

**Validação:** testes HTTP/PostgreSQL e procedimento administrativo descritos no relatório de fase 3. Antes de publicar, revisar proxies confiáveis/rate limit e HTTPS; frontend e hospedagem continuam fases posteriores.

---

## ADR-15 · Núcleo de agendamento e garantia de overlap

**Data:** 2026-09-08
**Status:** implementado e verificado localmente no escopo autorizado da fase 4.

**Decisão:** materializar as duas exclusões GiST de ADR-04 numa nova migration PreventBookingOverlap, sem alterar migrations aplicadas. FaixaHorario é coluna tsrange calculada e shadow property do EF; não é campo editável. SQL direto comprova o bloqueio por prestador/global antes de o fluxo C# de criação ser ligado ao banco.

AvailabilityCalculator centraliza geração/validação da grade, início futuro, fim no mesmo dia e recusa de início/fim local ambíguo/inexistente. BookingService utiliza esse mesmo cálculo na escrita dentro de IUnitOfWork. Disponibilidade consultada não é reserva de horário.

Reagendamento cancela e faz flush da reserva original ainda dentro da transação para satisfazer a exclusão imediata, depois insere a substituta. Falha desfaz ambos; duas disputas sobre o mesmo original não podem criar duas substitutas. Cancelamento/conclusão seguem as transições já aprovadas em ADR-10.

**Testes:** cenários globais precisam de dados limpos por teste para não compartilhar capacidade indevidamente. Fixtures truncam somente seu banco efêmero; o banco de desenvolvimento não é usado. Barreira de teste antes do SaveChanges garante duas pré-checagens concluídas; outras barreiras controlam ambos os ordenamentos de criação versus alteração de cadastros/disponibilidade. As barreiras estão apenas no projeto de testes, não no código da aplicação.

**Referência:** [ranges e exclusões no PostgreSQL](https://www.postgresql.org/docs/18/rangetypes.html#RANGETYPES-CONSTRAINT). A constraint garante overlap mesmo fora dos Services; as regras entre configuração e reserva dependem do protocolo Serializable compartilhado entre todos os escritores.

---

## ADR-16 · Interface React/Vite e sessão em memória

**Status:** implementação autorizada junto às fases 5–7.

**Decisão:** React, Vite e TypeScript para uma SPA que consome a API .NET existente. React+Vite evita uma segunda camada de servidor sem demanda de SSR; Next.js acrescentaria runtime desnecessário, e Blazor mudaria a trilha do frontend sem benefício obrigatório para o escopo atual. Fontes e tokens em DESIGN.md.

JWT permanece somente em memória, é descartado em logout/401/expiração e não é persistido no navegador. Hash routes permitem navegação e links internos sem exigir fallback de servidor para cada página. Permissões visuais acompanham as políticas da API, que permanece a autoridade.

A autorização de Gabriel para finalizar todas as fases substitui as antigas pausas entre fases. Decisões técnicas rotineiras são tomadas com base nos contratos. Publicação usa Railway/Vercel conforme o plano; criação da conta inicial usa o e-mail fornecido pelo usuário, sem colocar credenciais no Git.

---

## ADR-17 · Publicação e respostas seguras atrás do proxy

Docker multistage não root, PORT configurável, comando migrate separado e CORS com origens exatas. API/PostgreSQL no Railway (banco privado e volume); frontend na Vercel com CSP e cabeçalhos de segurança. Configuração atual da API usa SDK Railway em .railway/railway.ts; arquivo antigo CaC foi migrado após revisão do plano, sem remover recursos.

Na prova publicada, Location foi observado com HTTP por causa da terminação TLS no proxy. As quatro rotas de criação agora retornam caminhos relativos, preservando a origem/protocolo do cliente sem confiar em cabeçalhos encaminhados arbitrariamente. As quatro regressões afetadas passaram; validar novamente em produção após a publicação.

**Verificação de ADR-17 em 08/09/2026:** republicação concluída, quatro Location relativos confirmados no ambiente HTTPS. Smoke público, restauração de backup e CI aprovados; arquitetura física reconciliada em ARCHITECTURE.md. Evidências em docs/entrega-final.md.

## ADR-18 · Evolução autorizada e assistente de IA sem escrita

Gabriel autorizou E1–E5, preservando o MVP e sem merge automático em main. A evolução substitui explicitamente a exclusão de gestão de contas do MVP para E2, sem alterar a base histórica de RF14. Limite de consumo pago de IA: zero.

E1 interpreta português no backend, valida saída estruturada e resolve nomes nos cadastros locais autorizados. Não entrega ferramentas de escrita ao modelo, não envia o catálogo/banco ao provedor e não aceita IDs/horários inventados como autoridade. A interface transfere sugestões ao formulário existente; consulta e confirmação continuam nas regras atuais. Prestadores não acessam o endpoint de IA.

Adaptador Gemini generateContent com JSON Schema, sem SDK adicional; configuração desabilitada por padrão e ativação condicionada a confirmação operacional de projeto Free Tier sem faturamento. A flag local não prova a situação da conta Google: a configuração externa deve ser conferida antes de chamadas reais. Modelo proposto gemini-2.5-flash-lite, sujeito a prova real. Sem fallback pago. Referências consultadas em 08/09/2026: https://ai.google.dev/api/generate-content e https://ai.google.dev/gemini-api/docs/pricing.

**Ajuste autorizado por Gabriel:** começar com IA local para testes; integração gratuita/paga publicada fica para evolução posterior. Adaptador escolhido: Ollama via loopback HTTP, modelo qwen3:4b. Sem credenciais externas ou fallback remoto. Configuração de cloud/Gemini acima descreve alternativa considerada e não será implementada nesta rodada. E1 será comprovada com inferência local real; a publicação preserva fluxo manual e informa indisponibilidade quando não houver modelo local.

## ADR-19 · Gestão de contas e sessão revogável do navegador

E2 autorizada no plano de evolução. Manter papéis Atendente/Prestador e adicionar CanManageUsers separadamente. Somente o responsável recebe a permissão inicial por CLI; novos gestores exigem decisão explícita no convite/edição. Não conceder automaticamente a atendentes existentes. Conta habilitada não é o mesmo estado de profissional ativo.

Convites e recuperação usam segredo aleatório de 256 bits, somente hash no banco, prazo de24h/30min e consumo único em transação Serializable. Links são entregues ao gestor para compartilhar; não há e-mail automático. Emitir outro link expira anteriores; definir senha invalida a versão de credencial e acessos antigos. Não marcar e-mail como confirmado sem verificação. Proteger o último gestor habilitado com convite aceito, inclusive sob corrida.

JWT segue em memória. O navegador opta por sessão pelo cabeçalho X-Agenda-Request:1 no login; recebe cookie HttpOnly/Secure/SameSiteStrict, segredo opaco com hash no banco e validade absoluta de4h. Seu JWT recebe sid, verificado a cada requisição; logout revoga cookie e JWT dessa sessão. A recarga restaura acesso sem estender validade. Clientes API sem opt-in mantêm JWT anterior. Mutações com cookie exigem cabeçalho próprio e origem exata; CORS com credenciais somente para origens configuradas.

Na publicação, encaminhar /api na Vercel para Railway, com cache desabilitado. Isso mantém cookie na mesma origem da interface e evita dependência de cookie entre sites. VITE_API_BASE_URL deve ficar vazio na publicação; SecureCookie=true. HTTP de QA usa false explicitamente. Referência: https://vercel.com/docs/routing/rewrites. Validar os domínios reais antes de concluir a publicação.

## ADR-20 · Operação local e auditoria transacional

Gabriel escolheu rotinas no Mac, sem novos serviços: verificação a cada15minutos, backup diário e retenção7dias. Scripts Python semIA, LaunchAgent do usuário eSSH existente; depender de computador ligado/conectado é limite explícito. Backup usa snapshot PostgreSQL compartilhado entre inventário epg_dump, restauração temporária echecksums. Nunca restaura automaticamente na base ativa.

Auditoria de domínio é um SaveChangesInterceptor comIHttpContextAccessor, mantendo o construtor de DbContext compatível com pooling. Eventos participam da mesma transação e incluem FlushAsync intermediário. Contas mantêm auditoria explícita. Não registrar dados pessoais, senhas ou tokens no texto das ações. Operação é lida só por gestores; atualização de estado ocorre porCLI autenticada viaSSH, semendpoint público.

## ADR-21 · Nome Models para classes de domínio

Em 09/09/2026, Gabriel solicitou e confirmou a troca de `Entities` por `Models`, após avaliação da nomenclatura. Adotar a pasta e namespace `Agendamentos.Api.Models`, preservando DTOs separados, tabelas, contratos HTTP e regras existentes. Atualizar referências de tipos nos metadados das migrations e no snapshot; manter intactas suas operações SQL, identificadores e histórico aplicado. Nenhuma nova migration é necessária para essa mudança de organização.

---

## ADR-22 · Evolução para múltiplos contextos por etapas

**Data:** 2026-09-23. **Estado:** aprovado para o produto v2; recorte 1A em implementação.

**Contexto:** ADR-07/19 e o SDD do MVP usam papel global e, para prestador, um único cadastro. As regras v2 aprovadas exigem identidade única com atuação particular e vínculos em múltiplas empresas. Uma substituição integral imediata de contas, reservas e exclusões de concorrência arriscaria perda de dados e regressão da aplicação funcional.

**Decisão:** seguir a opção C da revisão final: adicionar empresa, espaços, vínculos e permissões por empresa, preservando os endpoints e dados legados até migração ensaiada. Toda autorização nova usa contexto e recurso no servidor. Funções financeiras estão desligadas para atendentes por padrão; transferência, encerramento definitivo e assinatura nunca são delegáveis. Empresa recém-criada fica em rascunho com assinatura inativa até existir fluxo de plano pago. Este recorte não atribui automaticamente dados antigos a uma empresa.

**Consequências:** permissões novas não substituem ainda as políticas globais de endpoints antigos; os dois caminhos devem permanecer separados até a migração de clientes e reservas. A coluna empresarial de auditoria é opcional nos eventos históricos. Novas restrições de profissional/espaço só entram quando a reserva tiver contexto e espaço, com teste concorrente no PostgreSQL antes de retirar a proteção anterior. O [SDD da fundação](docs/contratos/empresas/sdd-v2-fundacao.md) especifica o recorte; [plano](docs/historico/transicao-v1-v2/plano-implementacao-v2.md) e [aceite](docs/produto/criterios-aceite-v2-fundacao.md) governam as etapas seguintes.

## ADR-23 · Clientes v2 com propriedade explícita, sem atribuição automática dos legados

**Data:** 2026-09-23. **Estado:** implementado em branch de revisão empilhada sobre 1A.

O cadastro antigo não possui e-mail nem vínculo confiável com empresa ou usuário. Atribuí-lo ao primeiro proprietário seria uma inferência de propriedade e poderia expor dados. O primeiro recorte 1B cria `ClientesContextuais` com exatamente um dono, pessoal ou empresarial, mantendo `Clientes` e as reservas antigas no caminho do MVP. A API v2 sempre filtra por contexto e recurso; IDs alheios retornam 404. A aplicação não copia automaticamente registros antigos.

Essa separação evita vazamento durante a transição, mas exige uma reconciliação explícita antes de desativar o catálogo anterior. O acesso inicial do profissional a clientes empresariais usa os cadastros que ele criou; quando houver reservas v2, deve ser ampliado para os clientes de seus próprios atendimentos. O [SDD deste recorte](docs/contratos/agenda/sdd-v2-clientes-contextuais.md) define contratos e limites.

## ADR-24 · Catálogo v2 isolado e modelo empresarial explícito

**Data:** 2026-09-23. **Estado:** implementado em branch de revisão empilhada sobre clientes contextuais.

O serviço antigo não identifica proprietário pessoal ou empresa. Criar `ServicosContextuais` evita que um serviço do MVP apareça indevidamente em outro contexto. A empresa escolhe `Centralizado` ou `PorProfissional` antes de cadastrar serviços; a troca posterior fica bloqueada até existir um fluxo de migração guiada. No catálogo individual, cada serviço aponta o profissional dono. `CatalogoGerir` é função delegável pelo proprietário; os demais membros só editam os próprios serviços quando o modelo for por profissional. Todos os acessos são verificados no servidor, e as mudanças ficam auditadas.

Consequência: o catálogo v2 ainda não é utilizável pela agenda antiga. A nova migração apenas adiciona tabela e coluna, sem copiar dados legados. Preço e duração serão registrados como histórico imutável quando a reserva v2 existir. Ver [SDD dos serviços](docs/contratos/agenda/sdd-v2-servicos-contextuais.md).

## ADR-25 · Agenda particular v2 aditiva antes do vínculo empresarial

**Data:** 2026-09-23. **Estado:** implementado em branch de revisão empilhada sobre o catálogo contextual.

A agenda do MVP não identifica inequivocamente uma atuação particular nem cobre a futura reserva de espaço. Adicionar `AgendamentosContextuais` com dono explícito, referência ao profissional e ao espaço, snapshot de serviço e intervalo UTC calculado permite construir a agenda v2 sem reatribuir registros antigos. A primeira API escreve somente atendimentos particulares de contas não ligadas a um `PrestadorId` legado. O atendimento empresarial espera vínculo, horários contratados e convites; a interface de agendamento v2 espera comunicação ao cliente. Esta separação evita afirmar que o fluxo completo já está pronto.

Exclusões GiST na nova tabela impedem colisão de profissional e espaço entre reservas contextuais; transação serializável protege a cota de 30 por mês. As exclusões da tabela antiga permanecem. O risco remanescente é a coexistência entre agenda legada e contextual, além dos futuros bloqueios contratuais: antes da migração/publicação é obrigatório ensaiar a ponte de dados e comprovar conflito entre todos os contextos. Ver [SDD da agenda particular](docs/historico/v2/primeiros-recortes/sdd-v2-agenda-particular.md).

## ADR-26 · Convite como proposta e origem dos períodos contratados

**Data:** 2026-09-23. **Estado:** recorte inicial implementado em branch empilhada.

O convite guarda a proposta semanal e o aceite explícito. Enquanto pendente e vigente, seus períodos reservam somente o espaço; após o aceite, o vínculo ativo referencia o convite aceito e os períodos também bloqueiam a agenda particular do profissional. A referência no vínculo impede que períodos de um vínculo encerrado voltem a bloquear após eventual novo convite. Criação e aceite revalidam conflitos em transações serializáveis; os atendimentos já marcados não são alterados automaticamente.

Este recorte aceita apenas conta existente e mostra o convite na área autenticada. E-mail, ingresso de pessoa ainda sem conta, termos financeiros, mudanças de acordo, encerramento e agenda empresarial aguardam recortes específicos. Não interpretar a API inicial como conclusão do fluxo de comunicação aprovado. Ver [SDD de convites](docs/contratos/empresas/sdd-v2-convites-horarios.md).

## ADR-27 · Agendamento empresarial restrito ao acordo aceito

**Data:** 2026-09-23. **Estado:** recorte inicial implementado em branch empilhada para revisão.

O primeiro caminho de escrita empresarial exige vínculo profissional ativo, espaço ativo e intervalo integralmente coberto por período semanal de convite aceito. Atendimento avulso fora do acordo exigirá fluxo próprio de aprovação bilateral; não é aceito silenciosamente pela mesma rota. A tabela contextual é compartilhada com a agenda particular para aplicar as exclusões de profissional e espaço entre os dois contextos.

Na mesma empresa, o cliente não pode ocupar intervalos sobrepostos por padrão. A exceção aprovada em D1 requer configuração do proprietário e confirmação do operador, auditada por atendimento. Uma exclusão GiST protege a regra padrão mesmo sob concorrência, e transações serializáveis protegem a confirmação da exceção. O prazo empresarial de cancelamento é configurável sem impedir a ação; a reserva mantém preço e duração originais. A API de base não envia comunicação ao cliente nem substitui a agenda legada antes da reconciliação. Ver [SDD da agenda empresarial](docs/historico/v2/primeiros-recortes/sdd-v2-agenda-empresa.md).

## ADR-28 · Calendário pessoal agregado sem ampliar escopo empresarial

**Data:** 2026-09-23. **Estado:** recorte de leitura em branch empilhada para revisão.

A pessoa precisa enxergar compromissos particulares e empresariais em um só lugar, inclusive tempo de cadeira reservado sem cliente. A consulta agregada recebe apenas a identidade da sessão, não um ID arbitrário de profissional; lista os próprios atendimentos e somente acordos de vínculos ativos cujo convite aceito ainda é o vigente. Ao encerrar o vínculo, o calendário pessoal perde esses itens, enquanto o histórico autorizado permanece no contexto empresarial. A agenda da empresa continua com autorização própria e pode mostrar todos os atendimentos apenas para quem recebeu essa função. A interface v2 não depende da leitura da agenda legada para iniciar. Ver [SDD do calendário](docs/contratos/agenda/sdd-v2-calendario.md).

## ADR-29 · Escrita particular inicial sem antecipar comunicação ao cliente

**Data:** 2026-09-24. **Estado:** recorte de interface em branch empilhada para revisão.

O calendário v2 passa a permitir a criação de atendimento particular com cliente e serviço do mesmo contexto. A API mantém a validação final de bloqueios, cota e conflito, enquanto a interface mostra preço/duração e evita repetir uma escrita de resultado incerto sem conferência. Conclusão e falta exigem confirmação explícita; pagamento não é inferido do resultado do atendimento.

Remarcação e cancelamento por iniciativa da equipe ainda não aparecem nessa interface, pois a comunicação automática ao cliente e o fluxo de proposta seguem pendentes. A tela informa essa limitação para a criação. Nada é publicado nem conciliado com a agenda do MVP neste recorte. Ver [SDD da operação particular](docs/historico/v2/primeiros-recortes/sdd-v2-operacao-particular.md).

## ADR-30 · Opções empresariais derivadas do acordo vigente

**Data:** 2026-09-24. **Estado:** API em branch empilhada para revisão.

A tela empresarial precisa apresentar nomes, espaços e janelas contratadas sem usar a lista administrativa de vínculos, que é exclusiva do proprietário, nem expor agendas de colegas ao profissional comum. Uma consulta específica recebe a data e deriva opções do vínculo profissional ativo e do convite aceito atualmente; a função `AgendaGerir` amplia a escolha para os profissionais da empresa. A assinatura inativa impede novas marcações.

A consulta não promete disponibilidade: a operação de escrita mantém toda a validação transacional. A resposta não inclui clientes ou compromissos particulares. Ver [SDD das opções empresariais](docs/contratos/agenda/sdd-v2-opcoes-agenda-empresa.md).

## ADR-31 · Marcação empresarial guiada pelo acordo, com confirmação da exceção

**Data:** 2026-09-24. **Estado:** interface em branch empilhada para revisão.

O formulário empresarial usa o acordo vigente para orientar profissional, espaço e período, e o catálogo/cliente do mesmo contexto. A janela contratada não equivale a disponibilidade livre: a escrita no servidor decide e devolve o conflito específico. Se o cliente já tiver compromisso simultâneo e a empresa permitir a exceção, a pessoa que agenda precisa confirmá-la explicitamente antes de repetir a operação; conflitos de profissional ou espaço nunca recebem essa opção.

Sem comunicação automática ao cliente, a interface informa a obrigação de avisá-lo pelo canal habitual. Remarcação e cancelamento ficam fora deste recorte. Ver [SDD da marcação empresarial](docs/contratos/agenda/sdd-v2-marcacao-empresa.md).

## ADR-32 · Ação empresarial por atendimento visível

**Data:** 2026-09-24. **Estado:** implementação em branch empilhada para revisão.

Ler toda a agenda de uma empresa não implica poder concluir ou registrar falta nos atendimentos de colegas. A API passa a informar `canManage` por atendimento, calculado para a pessoa autenticada com base em `AgendaGerir` ou na autoria profissional. A interface usa esse indicador para mostrar a ação, mas a escrita continua verificando a permissão atual no servidor; revogação não depende da atualização da tela. O componente de confirmação é compartilhado entre particular e empresa, com mensagem adequada ao contexto e sem misturar pagamento ao resultado. Ver [SDD do resultado empresarial](docs/historico/v2/primeiros-recortes/sdd-v2-resultado-empresa.md).

## ADR-33 · Prévia revisável e gravação atômica de série particular

**Data:** 2026-09-24. **Estado:** implementação em branch empilhada para revisão.

A recorrência aprovada exige que a pessoa veja todas as datas antes de assumir os compromissos. O navegador gera as frequências escolhidas, mas envia ao servidor a lista explícita depois de ajustes, retiradas e reposições. A prévia verifica conflitos e cota sem reservar horários. A confirmação revalida a lista inteira em transação serializável e grava todas as ocorrências ou nenhuma; a interface não trata uma prévia favorável como garantia de disponibilidade. Isso preserva a decisão de não completar uma série parcialmente em silêncio.

`SeriesId` e `SeriesIndex` opcionais identificam uma sequência sem alterar reservas antigas. Cada ocorrência segue independente para estado, preço, cancelamento e pagamento futuro. Edição em lote da sequência e comunicação agregada ao cliente dependem dos recortes seguintes. Ver [SDD da série particular](docs/contratos/agenda/sdd-v2-recorrencia-particular.md).

## ADR-34 · Série empresarial usa o acordo vigente por ocorrência

**Data:** 2026-09-24. **Estado:** implementação em branch empilhada para revisão.

A criação empresarial reutiliza a identificação de série da tabela contextual, mas não presume que o período escolhido para a primeira data se repita em todos os dias. Cada ocorrência precisa estar integralmente coberta pelo vínculo e espaço aceitos. A prévia verifica profissional, espaço e cliente sem mostrar detalhes da agenda particular ou de outra empresa; a criação revalida em transação serializável e grava todas as datas ou nenhuma.

A exceção de simultaneidade do cliente continua limitada à política da empresa e à confirmação explícita **por data**. Colisões de profissional ou espaço não admitem essa exceção. A lista de datas é decidida pelo operador, com aviso de conflitos e confirmação da redução; prévia não é reserva. Não há nova migração, envio automático ou mudança do acordo neste recorte. Ver [SDD da série empresarial](docs/contratos/agenda/sdd-v2-recorrencia-empresa.md).

## ADR-35 · Link do cliente como segredo individual e revogável

**Data:** 2026-09-24. **Estado:** implementação em branch empilhada para revisão.

O cliente não possui conta. Um segredo aleatório por atendimento autoriza somente a consulta resumida e o cancelamento daquele atendimento; o banco guarda apenas o hash. Emitir novo link revoga o anterior, e o atendimento deixa de ser consultável após seu término. O segredo fica no fragmento da URL do navegador e é transmitido à API no corpo do POST, para não aparecer no caminho das requisições. A página não lista outros atendimentos, clientes ou dados financeiros.

O cancelamento admite mensagem opcional e continua possível após o prazo da política, enquanto o atendimento não começou. A política classifica tardio sem criar cobrança. A trilha de auditoria registra a ação sem atribuir ao cliente uma identidade de usuário inexistente. A agenda autorizada mostra a origem e a mensagem. E-mail automático, central de notificações, proposta de troca e tratamento de fechamento permanecem necessários na fase 4. Ver [SDD do link](docs/contratos/agenda/sdd-v2-link-cliente.md).

## ADR-36 · V2 assume o domínio e encerra o protótipo v1

**Data:** 2026-09-28. **Estado:** decisão de Gabriel aprovada; implementação em branch de revisão.

As decisões aditivas anteriores protegeram dados legados enquanto sua natureza era desconhecida. Gabriel esclareceu que todos os dados de domínio da v1 eram fictícios e não devem ser migrados. Também autorizou retirar o assistente de IA antigo e fazer o corte total da v1. A v2 é o modelo de produto a manter. Esta decisão substitui a necessidade anterior de atribuir clientes, serviços, prestadores e reservas antigos a contextos reais; o histórico dos ADRs anteriores permanece registrado.

Retirar do código ativo os controladores, serviços, telas, modelos e rotas de negócio da v1. Uma nova migration remove suas tabelas e os campos de conta que prendem a identidade ao prestador/papel global antigo. Preservar ASP.NET Identity, contas, sessões, links de acesso, auditoria, saúde e operação; a pessoa continua identificada por uma conta, enquanto a autorização empresarial vem do vínculo e função atuais. Conservar as migrations históricas no repositório para que bancos vazios possam ser criados pela cadeia completa.

A migration de remoção destrói as linhas fictícias antigas. Ela não é instrução para apagar contas nem substitui a exigência de backup e ensaio antes de aplicar no serviço hospedado. O _pre-deploy_ atual do Railway migra antes de trocar a instância; a publicação precisa parar a aplicação antiga antes de alterar o schema. Ver [blueprint do corte](docs/historico/transicao-v1-v2/blueprint-cutover-v2.md). Uma nova função de IA para a v2 e a política de ativação empresarial aguardam definição de produto; não manter o fluxo de IA antigo apenas para aparentar que a nova função existe.

## ADR-37 · Corte sem reversão por Down e backups por versão

**Data:** 2026-09-28. **Estado:** recomendação aceita por Gabriel após revisão da PR #18.

`RetireLegacyPrototype` descarta linhas fictícias por autorização explícita. Recriar tabelas vazias não representa recuperação; por isso seu `Down` passa a lançar `NotSupportedException` antes de produzir operações de schema. O `Up` permanece idêntico. A migration ainda não foi publicada nem integrada à main; essa correção afeta apenas sua reversão em revisão, sem editar migrations históricas lançadas. Recuperação exige correção para frente ou backup restaurado e validado em ambiente separado.

A rotina de backup identifica as migrations da cópia restaurada e valida as constraints correspondentes. Isso preserva a verificação da cópia pré-corte e das cópias posteriores sem enfraquecer a proteção contra ausência de constraints. O procedimento avulso usa a mesma exportação consistente e verificação do monitor do Mac.

## ADR-38 · Piloto interno não representa assinatura paga

**Data:** 2026-09-28. **Estado:** aprovado no plano de publicação e transição; implementação em branch própria.

Publicar primeiro a base v2 para teste interno. Depois, permitir operação empresarial mediante `PilotoAtivo`, separado de `AssinaturaAtiva`. A regra central combina assinatura ou piloto; não altera capacidade nem cria cobrança. A ativação exige comando administrativo com motivo, auditado com autor de sistema. Repetir o mesmo estado não duplica eventos. Não criar endpoint público de ativação nem conceder esse poder a gestores de contas.

Desativar o piloto bloqueia novas operações que exigem acesso ativo, sem apagar cadastros, vínculos, compromissos ou histórico. Consulta, cancelamento e registro de resultado continuam autorizados pelas funções existentes. Convites e permissões ganham interface; cadastro pelo convite, atuação do próprio dono e financeiro permanecem fora deste recorte.

## ADR-39 · Vault Obsidian vivo e portátil

**Data:** 2026-09-28. **Estado:** pedido de Gabriel aprovado durante a continuidade do roadmap.

Em vez de aguardar o fim de todas as funcionalidades, manter `vault-app-agendamentos/` dentro deste repositório e atualizá-lo quando produto, arquitetura, publicação, teste ou decisão mudar. O vault é portátil entre Mac e Windows via Git; contém sínteses, ligações internas e referências às fontes normativas. PRD, ADR, SDD, código e PROGRESS permanecem a autoridade; as notas não inventam estado de entrega nem carregam segredos, tokens ou dados reais. `AGENTS.md` inclui o procedimento de leitura e atualização para futuros chats.

## ADR-40 · Proprietário atende mediante acordo explícito e espaço preserva compromissos

**Data:** 2026-09-28. **Estado:** publicado para teste interno em `a705e08`.

Propriedade da empresa não cria automaticamente um vínculo profissional: o dono propõe períodos em rota que fixa sua identidade e o papel no servidor, depois aceita o próprio acordo pelo fluxo comum. O aceite revalida espaços e conflitos pessoais; o vínculo aceito torna o dono candidato a atendimentos, mantendo a empresa única na lista e sua atuação particular separada. A rota comum continua recusando convite para si mesmo.

Espaço pode ser renomeado, ativado ou desativado por quem possui `EspacosGerir`. Ativação respeita capacidade; desativação não apaga nem cancela e é bloqueada por atendimento futuro, convite vigente ou período aceito com vínculo ativo. A transação serializável torna a decisão compatível com criações concorrentes. A interface usa permissões recebidas para mostrar ações, e o serviço revalida cada escrita. Ver [contrato do recorte](docs/contratos/empresas/sdd-v2-gestao-empresa.md).

## ADR-41 · Convite empresarial não redefine senha de conta existente

**Data:** 2026-09-28. **Estado:** publicado para teste interno em `681e9e5`.

Permitir que pessoa sem conta entre por convite empresarial, com link compartilhado manualmente. Criar conta pendente, convite e link na mesma transação; `AccountLinks.CompanyInvitationId` liga o segredo somente à proposta correspondente. O link usa hash e finalidade `empresa`, e sua consulta pública apresenta o acordo antes da criação de senha. A senha ativa a conta, mas não aceita o vínculo: a pessoa entra e decide explicitamente, com revalidação de conflitos.

Conta existente ativa continua recebendo apenas convite comum, sem link de senha. Conta pendente de administrador/outra empresa não pode ser tomada por um proprietário. Revogação, expiração e reemissão invalidam ou revalidam o link conforme o estado do convite, sem apagar histórico. A coluna nova é opcional para preservar os links administrativos anteriores. Ver [SDD do cadastro pelo convite](docs/contratos/empresas/sdd-v2-cadastro-pelo-convite.md).

Depois que um link empresarial for emitido, voltar à API anterior seria inseguro: ela não conhece a finalidade e não verificaria revogação do convite ao definir a senha. Por isso, o `Down` da migration de vínculo é bloqueado, e a publicação deve retirar todas as instâncias antigas antes de liberar o formulário novo. Falhas posteriores exigem correção para frente ou recuperação controlada por backup validado.

Sem provedor de e-mail nesta etapa, o link compartilhado manualmente prova somente sua posse, não a titularidade do endereço. A conta mantém `EmailConfirmed=false`; o piloto exige conferência do destinatário. Abrir esse fluxo para público amplo depende de verificação real do e-mail no pacote de comunicação.

## ADR-42 · Comunicação começa em fila durável e caixa de testes local

**Data:** 2026-09-29. **Estado:** publicado para teste interno em `bb28b1f`; sem envio externo.

Gabriel optou por validar comunicação sem serviço novo. Confirmações, lembretes e avisos de alteração/cancelamento nascem na mesma unidade de trabalho da agenda contextual. Um processador em segundo plano revalida o atendimento e captura a mensagem em caixa persistida, sem transporte externo; a interface nunca afirma que houve entrega por e-mail. Falhas de captura usam tentativas limitadas e pendência auditável, sem desfazer a reserva. A mesma fila poderá receber eventos dos próximos fluxos de mudança quando existirem, sem simulá-los agora.

Cada job pertence a uma atuação e cliente; leitura e reenvio exigem direito de gerir agenda, e corrigir endereço exige também direito de gerir clientes na empresa. Conteúdo mínimo evita links individuais, celular, preços e segredos. Estado concorrente, bloqueio de linha e chave única impedem captura dupla. A migration é aditiva; seu `Down` é bloqueado porque apagaria fila e histórico. Publicação requer ensaio em backup restaurado, API antiga retirada antes da migração, smoke e backup posterior. Ver [SDD](docs/contratos/agenda/sdd-v2-comunicacao-local.md).

## ADR-43 · Proposta conserva o atendimento e reserva a alternativa separadamente

**Data:** 2026-09-29. **Estado:** publicado para teste interno em `07e4298` como primeira fatia de mudanças.

O atendimento confirmado mantém seu ID, status e horário enquanto o cliente decide. `BookingChangeProposal` é uma linha distinta com contexto, cliente, intervalo alternativo, expiração e decisão auditada. A proposta pendente reserva temporariamente a alternativa, mas não aparece como atendimento confirmado nem consome cota. Índice único parcial impede duas propostas pendentes para o mesmo atendimento; três exclusões GiST parciais protegem profissional, espaço e cliente empresarial entre propostas. As migrations são aditivas e bloqueiam `Down` para não apagar decisões ou o vínculo com avisos.

Reservas normais e propostas leem a outra tabela em transações serializáveis antes da escrita. Uma disputa detectada pelo PostgreSQL retorna 409; testes reais de duas conexões são obrigatórios porque as exclusões de uma tabela não cobrem a outra. O worker encerra prazos vencidos e cada escrita relevante invalida a proposta do atendimento original. Aceite revalida regras atuais antes de mover a mesma reserva; recusa/revogação/expiração não a alteram. [Contrato e limites](docs/contratos/agenda/sdd-v2-propostas-atendimento.md).

O contrato antigo `PUT .../reagendar` responde 409 `PROPOSTA_OBRIGATORIA`, sem escrita: uma mudança de horário confirmado exige aceite do cliente. O aviso da proposta entra apenas na caixa local e é ligado à proposta para interromper capturas obsoletas; não há envio externo nem token no texto. Clientes da API que usam a rota antiga precisam migrar para proposta e aceite.

## ADR-44 · Transferência registra origem e exige serviço compatível

**Data:** 2026-09-29. **Estado:** integrado em `7fad2e3` e publicado para teste interno em 29/09/2026.

Estender a proposta existente para reservar profissional/espaço de destino sem alterar o atendimento original antes do aceite. Guardar `OriginalProfessionalId/OriginalSpaceId` na proposta: depois que o mesmo atendimento muda de destino, os IDs de origem continuam auditáveis. A migration aditiva preenche propostas anteriores com seus campos de destino, que até aqui eram iguais à origem, cria as FKs/check e bloqueia `Down` para preservar o histórico. Aceite revalida vínculo e período do destino, espaço, operação, serviço e conflitos; recusa/expiração mantêm o original.

Trocar profissional exige autorização empresarial `AgendaGerir` e serviço ativo do catálogo centralizado, mantendo preço e duração já combinados. No catálogo por profissional, novo prestador pode exigir outro serviço/preço: não presumir equivalência. Mudar apenas espaço para o mesmo profissional continua possível se houver acordo aceito para ele. O cliente compara nomes/horários de origem e destino pelo link; aviso local identifica o destino sem incluir segredo. Ver [SDD](docs/contratos/agenda/sdd-v2-transferencia-atendimento.md).

## ADR-45 · Acordo semanal muda por proposta versionada, sem perder reservas

**Data:** 2026-09-29. **Estado:** integrado na `main c4f7328`; publicação pendente após pausa de deploys do Railway. O banco ativo ainda está no esquema anterior.

Reutilizar convites e períodos como versões imutáveis dos horários do vínculo. Uma proposta aponta para o convite aceito que pretende substituir; o acordo atual só é marcado como substituído quando o profissional aceita e o vínculo troca de versão na mesma transação. Atendimentos futuros fora da nova escala impedem o aceite até resolução explícita pelo fluxo de cliente, sem cancelamento ou transferência automática. A alteração preserva papel e permissões; termos financeiros serão modelados com o pacote financeiro, quando houver condições aprovadas. [Contrato](docs/contratos/empresas/sdd-v2-alteracao-acordo-horarios.md).

## ADR-46 · Saída aprovada bloqueia reservas e só conclui sem pendências

**Data:** 2026-09-29. **Estado:** implementação em `feature/company-membership-exit`, não integrada/publicada. O gatilho final automático é a recomendação assumida na ausência de outra preferência; Gabriel pode ajustá-la antes da integração.

Registrar pedido, data desejada e decisão em linha histórica própria. Um pedido sem resposta há sete dias não produz saída automática. A aprovação não remove o vínculo nem cancela atendimentos: somente bloqueia novas reservas na empresa a partir da data aprovada, invalida alternativas temporárias impossíveis e mantém consulta/cancelamento dos confirmados. O worker da API conclui automaticamente **após** a data e **somente** quando não há atendimento futuro ativo afetado, usando transação serializável e bloqueio de linha; encerra o vínculo e libera os períodos sem apagar histórico. A atuação particular continua independente. [Contrato](docs/contratos/empresas/sdd-v2-saida-vinculo.md).

## ADR-47 · Conclusão automática da saída exige resolução explícita

**Data:** 2026-09-29. **Estado:** aprovado por Gabriel nesta rodada; implementação em revisão, não publicada. Esta decisão confirma o gatilho antes assumido no ADR-46, preservado acima como histórico.

Gabriel aprovou a conclusão automática do vínculo na data aprovada ou depois, somente quando todos os atendimentos afetados estiverem explicitamente resolvidos, sem novo clique do proprietário. Um atendimento ainda `Agendado` a partir da data aprovada continua pendente mesmo depois de seu horário terminar. Cancelamento, conclusão/falta explícitas ou remarcação/transferência aceita para destino compatível resolvem o impacto; uma proposta pendente não o resolve.

O worker deve filtrar elegibilidade antes do limite do lote para não deixar pedidos bloqueados impedirem os seguintes, preservar a transação serializável e concluir pedido/vínculo/auditoria atomicamente. Dois workers e repetições não podem produzir conclusão duplicada. Gabriel autorizou correções, verificações e merge somente após PR revisada; publicação permanece fora desta rodada. [Contrato](docs/contratos/empresas/sdd-v2-saida-vinculo.md).

## ADR-48 — Primeira fase da IA ordena fatos de leitura autorizados

**Data:** 2026-10-01. **Estado:** decisão técnica da branch local, sem integração/publicação ou avaliação de modelo real. Implementa a utilidade aprovada em 28/09 de resumo da agenda e períodos livres; não fecha o escopo completo da IA nem o aceite acadêmico.

Começar pela própria agenda e lacunas particulares em janela diária explícita, calculadas deterministicamente com reservas, propostas vigentes e acordos aceitos. Projeções mínimas evitam enviar nomes, contatos, notas, preços e identificadores de domínio. O modelo local Ollama organiza referências dos fatos; cada referência e classificação é validada exatamente uma vez e o texto apresentado é produzido pela aplicação. O papel limitado do modelo evita publicar afirmações novas, mas sua utilidade precisa ser demonstrada e avaliada antes de marcar IA concluída.

O snapshot de leitura PostgreSQL é coerente e termina antes do HTTP. Antes de apresentar a resposta, reconsultar os fatos e a credencial original (conta/stamp/função, sessão revogada/expirada e validade JWT): acesso inválido retorna 401; agenda ou acesso contextual alterado retorna 409. Sem escritas ou migrations. Loopback sem proxy/redirecionamento, limites de tempo/tamanho/concurrência e feature desabilitada por padrão. `qwen3:4b` reutiliza o nome técnico histórico, sem afirmar licença, digest, instalação ou capacidade verificados neste Windows. Consulta empresarial, inferência real, benchmark e aceite humano seguem abertos. [SDD](docs/contratos/agenda/sdd-v2-assistente-agenda-local.md) e [limites/evidências](docs/evidencias/entrega-assistente-agenda-local.md).

## ADR-49 — Exportação pessoal básica usa snapshot e projeção explícita

**Data:** 01/10/2026. **Estado:** implementado/testado localmente, sem integração/publicação. Fonte de produto já aprovada: regras v2 §14; contrato em `docs/sdd-v2-exportacao-pessoal.md`.

A exportação gratuita contém exclusivamente perfil, preferências e domínio particular completo deste titular; não representa exportação empresarial/financeira, importação ou política de retenção. DTOs explícitos evitam serializar Identity/navegações/segredos. `IDbContextFactory` abre snapshot PostgreSQL `RepeatableRead`, valida ownership/referências e projeta todo o histórico, com limites por coleção e por bytes sem truncamento. Outra conexão revalida a credencial após serialização para detectar revogação durante a consulta. Sem schema novo, escrita ou auditoria persistida no download.

A UI baixa Blob somente por ação explícita, conserva a senha disponível durante espera/erro e aborta/descarta requisição antiga em troca de conta. Evidência: 12 testes API/PostgreSQL dentro da suíte 173/173 e duas jornadas Chromium desktop/celular com API real. Revisão humana, PR/CI e publicação permanecem posteriores. Demais direitos de privacidade continuam no roadmap; não escolher prazo jurídico ou estratégia destrutiva neste recorte.

## ADR-50 — Propostas futuras de série preservam decisão individual

**Data:** 02/10/2026. **Estado:** implementação da branch de continuidade, sem merge/publicação. [Contrato anterior ao código](docs/contratos/agenda/plano-retomada-cloud-2026-10-02.md).

Reutilizar a seleção autorizada de G1.1 e exigir escolha explícita de cada ocorrência. Prévia é somente leitura; confirmação reconsulta escolhas, conjunto e fatos relevantes em uma transação serializável. Fingerprint não depende do instante móvel de agora, mas prazo e disponibilidade são revalidados ao criar/confirmar. Cada proposta usa o aceite individual já existente; não há aceite automático da série, deslocamento implícito ou alteração do original ao criar.

Disputas com cancelamento individual exigem que suas leituras e invalidação das propostas participem da mesma transação serializável, reutilizando transação externa quando executado por G1.1. Falha após a primeira escrita reverte lote, auditoria e avisos. Sem nova dependência ou migration de G1.2.

## ADR-51 — Revisão de contato coincidente preserva cadastros e decisão explícita

**Data:** 02/10/2026. **Estado:** implementação da branch de continuidade, sem merge/publicação. [Contrato G2.1](docs/contratos/agenda/plano-g2-pendencias-clientes-2026-10-02.md), fundamentado nas regras v2 §6.1.

Detectar pares canônicos do mesmo contexto na transação serializável de criar/editar cliente. Coincidência usa a normalização de e-mail/celular existente, inclui inativos e não prova identidade. Registrar flags, referências, contexto, autor/instante e estado; nunca copiar contatos no registro, transferir associações ou bloquear cadastro urgente. Par único e decisão Different persistem quando contatos mudam; não há backfill nem reabertura automática.

Somente titular particular ou proprietário/ClientesGerir empresarial lista e decide; confirmar pessoas diferentes revalida ambas as referências, autorização e fingerprint dos fatos apresentados. Histórico/auditoria persistem sem unificação ou exclusão. Schema aditivo com FKs Restrict, checks e unicidade; Down recusa apagamento de decisões. Exportação particular passa ao formato 2 com DTO próprio para revisões, snapshot e revalidação final da credencial, preservando limites.

## ADR-52 — Prévia de unificação mantém a decisão e as associações intactas

**Data:** 05/10/2026. **Estado:** implementada e verificada localmente na branch `feat/cloud-agenda-2026-10-05`, sem integração/publicação.

Contato coincidente não comprova identidade. G2.2 começa por prévia somente leitura de um par Pending: sobrevivente e fonte por campo obrigatórios, autorização contextual de gestão e inventário consistente das referências reais sem exposição de agenda/financeiro. A transação PostgreSQL é RepeatableRead/READ ONLY; ausência de escrita mantém registros, links, propostas, snapshots, avisos e histórico intactos. Reconsulta de autorização após o snapshot impede devolver o inventário a quem perdeu a gestão durante a consulta.

O fingerprint v0.1 resume as escolhas/contagens/conflitos para a consulta; não autoriza confirmação nem detecta toda mudança de fatos com mesma contagem. Confirmação exige contrato durável, revalidação completa/versionada, concorrência/rollback e preservação das referências financeiras reais da frente 2. Different não reabre automaticamente; backfill/reabertura exigem contrato próprio. [Contrato, critérios e dependências](docs/contratos/agenda/contrato-paralelo-agenda-2026-10-05.md).

## ADR-53 — Inventário readonly não concede elegibilidade de exclusão ou encerramento

**Data:** 05/10/2026. **Estado:** implementado na PR #37 em rascunho, em validação/revisão, sem merge/publicação. [Contrato schema 1](docs/contratos/privacidade/contrato-paralelo-privacidade-2026-10-05.md), regras v2 §14 e primeira fatia autorizada por Gabriel.

Exclusão da conta e encerramento definitivo empresarial são fluxos distintos. Antes de execução, expor inventário agregado das entidades existentes, pendências por estado e referências mínimas próprias; nunca transformar ausência de integração financeira em dívida zero ou inventar prazo/obrigação de retenção. Prévias sempre indeterminadas e não executáveis até financeiro, resolução de compromissos e política/estratégia de backups estarem compostos. Backups externos ficam como dependência sem contagem operacional verificada.

Reutilizar exportação pessoal schema 2 e auditoria do proprietário sem ampliar acesso empresarial. Snapshot RepeatableRead em transação PostgreSQL READ ONLY; credencial e propriedade revalidadas em nova transação atual antes da entrega. Nenhuma escrita, evento de auditoria de leitura, aviso, migration ou execução destrutiva nesta fatia. Contagens podem se sobrepor por finalidade; referências limitadas sem truncamento. Autorizações e disputas de futuras mutações serão revalidadas na transação delas.

## ADR-54 — Auditoria particular associa ação e recurso ao titular

**Data:** 05/10/2026. **Estado:** implementado/testado localmente e revisão independente aprovada; CI/composição pendentes, sem integração/publicação. [Contrato V1.3](docs/contratos/auditoria/contrato-auditoria-particular-2026-10-05.md), regras aprovadas §14.1. ADR-53 pertence ao inventário readonly em PR separada; a composição documental será coordenada.

ActorId indica autoria, não a pessoa afetada. A leitura particular combina uma allowlist exata com ResourceId associado ao tipo de recurso particular próprio e EmpresaId nulo. Validar também reservas/propostas/séries/revisões/comunicações e suas referências antes de paginar; contexto contaminado ou autor externo associado a recurso próprio recebe 409 sem página. Não inferir associação de ações globais/desconhecidas nem projetar Identity, contatos, motivo livre ou corpo de avisos. Eventos de cliente sem usuário e processamento automático conservam autorId nulo com identificação específica; invalidação sem autor registrado não inventa atribuição.

Snapshot PostgreSQL RepeatableRead/READ ONLY, DTO explícito e cursor por titular/contexto/instante/ID mantêm leitura paginada sem escrita. Verificação de credencial previamente existente na exportação pessoal passa ao seu record compartilhado, sem mudar fatos, claims, esquema ou resposta da exportação 2; nova conexão revalida a credencial após leitura. Nenhuma migration ou nova permissão empresarial. Auditoria profissional com reservas transferidas exige associação temporal própria; preservação mínima não concede acesso empresarial após saída. [Evidências e limites](docs/evidencias/entrega-auditoria-particular-2026-10-05.md).

## ADR-55 — Direitos pagos e condições futuras com origem verificável

**Data:** 05/10/2026. **Estado:** primeira fundação financeira verificada localmente, sem integração/publicação. [Contrato da frente](docs/contratos/financeiro/contrato-paralelo-financeiro-planos-2026-10-05.md).

Ciclo pago pertence ao titular particular ou à empresa, usa intervalo UTC semiaberto, origem/evidência explícitas e capacidade empresarial de 5/10/20. Piloto e flag legada não comprovam pagamento; flag sem ciclo/piloto não habilita novas reservas. PostgreSQL rejeita períodos sobrepostos no mesmo contexto; fatos registrados são imutáveis na aplicação. Benefício financeiro do proprietário reconsulta propriedade atual e não remove a cota particular. Consulta/exportação e resolução de reservas existentes permanecem após expiração; excesso de espaços bloqueia operações novas sem desativação automática. Dívida desconhecida não é ausência de débito.

Condição de aprovação de ausência recebe proposta/aceite com vigência futura, valores imutáveis e raiz do convite/acordo. Alteração de horários preserva raiz; reingresso inicia outro acordo sem herdar condições antigas. Histórico próprio mínimo permanece após saída, sem acesso ao contexto empresarial completo. Decisão, auditoria e aviso local usam a mesma transação serializável; Down recusa apagar ciclos/condições. Migration nova somente em QA descartável; composição final pertence ao orquestrador.

**Decisões de Gabriel nesta sessão:** BRL/centavos, comissão com até quatro casas e arredondamento por lançamento ao centavo mais próximo com empate afastado de zero. Selecionar versão pela data do atendimento na marcação e conservá-la na conclusão/recebimento. Acertos seguem calendário, com dias de corte ainda pendentes. Essas decisões não representam código monetário implementado nem pagamento processado: valores, recebimentos, despesas, acertos e relatórios seguem nas fatias próprias. Preços/provedor/ambiente de cobrança permanecem não autorizados.

## ADR-56 — Exportação empresarial operacional básica separa o recorte financeiro

Data: 2026-10-05. Estado: implementação na PR #45; integração pendente.

O proprietário atual pode obter cópia da operação empresarial mesmo após inatividade, conforme regras v2 §12–14. Exportação pessoal e auditoria do dono já existem. A fundação financeira #42 mantém HOLD e não pode ser tratada como integrada ou dívida zero.

Decisão: formato empresarial próprio schema 1 com whitelist explícita de cadastros, agenda, acordos e metadados de comunicação. Contatos de clientes empresariais fazem parte do cadastro autorizado; contatos de login e dados particulares são excluídos. Snapshot PostgreSQL readonly e nova verificação da credencial/propriedade precedem a entrega; referências contaminadas ou limites integrais geram erro sem attachment. Cache é impedido antes da autenticação, conforme correção já integrada em #37/#39.

Consequências: preços armazenados são snapshots operacionais, sem cálculo financeiro. Exclusões são declaradas no envelope. Não há schema/migration, escrita, relatório financeiro ou permissão para membro após saída. Auditoria profissional depende de associações temporais próprias e retenção/exclusão executável continuam bloqueadas. [Contrato](docs/contratos/privacidade/contrato-exportacao-empresarial-operacional-2026-10-05.md), [evidências/SHAs](docs/evidencias/entrega-exportacao-empresarial-operacional-2026-10-05.md). Número novo sujeito à composição de outras PRs pelo orquestrador, sem reescrever ADRs históricos.

## ADR-57 — Termos completos e captura financeira preservam origem

**Data:** 05/10/2026. **Estado:** implementado/verificado localmente no código `96c0c2e` da fatia dependente #44; revisão/CI remotos e integração pendentes. [Contrato](docs/contratos/financeiro/contrato-termos-monetarios-snapshot-2026-10-05.md), dependência v0.2 no SHA `468651a` da #42 em MERGE HOLD.

Agregar valores opcionais explícitos às versões já aceitas, com pares completos aluguel/período e comissão/base, sem converter ausência em zero ou apagar valores conhecidos por omissão. BRL/centavos, precisão e seleção temporal já aprovados no ADR-55; cortes de calendário permanecem pendentes, sem geração de acertos.

Capturar preço/contexto/data/profissional/raiz/versão/valores na transação de cada nova marcação; manter a captura nas resoluções posteriores. Legado sem backfill é desconhecido. Consulta financeira estreita revalida acesso atual sem expor valores pela permissão da agenda; histórico próprio mínimo não abre acesso empresarial geral. Qualquer transferência profissional conserva atribuição pendente, incluindo A→B→A, até contrato consumidor específico; identidade atual igual não permite herdar termos de outra raiz. Sem recebimento, despesa, cobrança, comissão liquidada ou exportação financeira nesta fatia.

## ADR-58 — Consulta profissional usa prova da raiz atual e declara cobertura parcial

07/10/2026. Implementação em revisão na PR #51, sem integração/publicação. A regra v2 §14.1 autoriza ações que afetam a própria agenda; §5.1 retira acesso empresarial após saída. ActorId, profissional atual da reserva e vínculo reutilizado na reentrada não comprovam associação histórica.

A primeira consulta usa somente convite/alteração ligado à raiz atual e criação com snapshot original imutável. Exclui classes sem prova suficiente, especialmente transferências e A→B→A; nenhuma interpolação/backfill. Papel atual Ativo/Profissional, cadeia validada e revalidação final em nova conexão preservam a autorização. Metadados novos exigem contrato próprio revisado. Snapshot financeiro é utilizado como fonte de associação sem selecionar valores; seu GET mínimo após saída não autoriza lista empresarial. Sem schema novo. [Contrato](docs/contratos/auditoria/contrato-auditoria-profissional-2026-10-07.md). Numeração sujeita à composição pelo orquestrador.

## ADR-59 — Declaração manual de recebimento conserva captura e autoria

**Data:** 07/10/2026. **Estado:** implementada na branch F1/PR #50, gates locais aprovados em `5817b7c`; CI remota/integração como estados próprios, sem publicação de produção. Base efetiva `f56c94dafd2b0c6ad6466cf32d6d6f5c2df5e8b8`, com #42/#44 integradas. [Contrato v1.2](docs/contratos/financeiro/contrato-f1-recebimento-manual-2026-10-07.md), [inventário consumidor](docs/contratos/financeiro/inventario-f1-recebimentos-manuais-2026-10-07.md). Numeração reconciliada pelo orquestrador após integração da auditoria como ADR-58.

Primeira confirmação integral positiva somente após Concluido, com cliente/serviço/valor/recebedor apresentados e expectativas verificadas, sem alterar o atendimento nem recalcular catálogo/termos. Quem recebeu declara por modalidade explícita. Gabriel aprovou direito financeiro pessoal pago/benefício próprio para ProfessionalDirect empresarial; caixa exige proprietário atual ou grant exato FinanceiroPagamentosConfirmar e ciclo empresarial pago. Unknown com preço comprovado não impede confirmação; LegacyUnknown, origem inconsistente e qualquer transferência profissional aceita permanecem fora desta primeira escrita. Preço zero aguarda decisão específica.

Uma coleção imutável por atendimento, comando único por ator e auditoria atômica; PostgreSQL Serializable e FOR SHARE nas provas mutáveis coordenam confirmação/revogação. Um ponto temporal final avalia a mesma fonte de direito e credencial antes do commit, sem promessa de revogação retroativa. Replay próprio idêntico usa consulta/credencial atuais, sem exigir direito de nova criação; chave com dados diferentes é conflito. Consulta mínima conserva origem/profissional original e não abre acesso empresarial geral após saída.

Resposta incerta exige consulta pela chave antes de nova declaração. Pendência global por ator armazena somente IDs/modalidade/contexto e digest opaco; reconstrução após reload só permite reenvio explícito do mesmo payload/chave se o hash confere. Resultados malformados preservam bloqueio. Migration aditiva/Down protegido destinada ao QA local; retenção/exportação/auditoria temporal de outro consumidor são contratos próprios. Correção de declaração, devolução real e despesa única seguem propostas e PRs posteriores, sem comissão, saldo, acerto, cobrança ou produção manual.

## ADR-60 — Prévia M2 isola a consulta fora do acordo

**Data:** 07/10/2026. **Estado:** implementado e verificado localmente na PR #49; decisão técnica do recorte readonly autorizado. [Contrato v0.1](docs/contratos/agenda/contrato-m2-excecao-pontual-2026-10-07.md), [evidências/limites](docs/evidencias/entrega-m2-excecao-pontual-2026-10-07.md). Número sujeito à composição pelo orquestrador, sem reescrever decisões anteriores.

Validadores de criação/alteração comuns encerram a avaliação fora do acordo. A prévia M2 precisa mostrar todos os impedimentos sem alterar aqueles fluxos. Usar serviço/controlador/DTO/painel próprios, opções independentes do dia contratado, snapshot PostgreSQL readonly e contexto novo para revalidar identidade, autoridade e fatos. Reusar resolvedor financeiro integrado para raiz e presença de valores por data, sem dar `AgendaGerir` acesso aos valores/versão/condição de ausência. Períodos atuais mostram o acordo real; convites pendentes guardam somente espaço conforme regra existente.

Consulta não cria proposta, hold, reserva, aviso ou auditoria. Duplo aceite explícito em ambas as ordens e revalidação final já aprovados não equivalem à implementação de escrita. Prazo, desistência após um aceite e hold continuam decisões pendentes; não herdar 24h de proposta de alteração. Não há nova regra de negócio, schema ou permissão por este ADR. Integração financeira confirmada na main não comprova publicação/schema de produção.

## ADR-61 — Identidade corrente preserva referências históricas e resposta persistida

**Data:** 14/10/2026. **Estado:** candidata de integração do orquestrador sobre a PR #62, fonte `1395bb0312fc6fa2f4c96add8458e5cf0518045c`; main consultada `1de69afdc54674824ec46502759270a3a6813620`. Sem integração ou publicação de produção comprovada. [Contrato v0.4](docs/contratos/agenda/contrato-unificacao-identidade-cliente-2026-10-08.md).

Registrar uma decisão explícita e terminal por par de clientes, com sobrevivente e quatro origens de campos escolhidos. Cadastros e `CustomerId` históricos permanecem; somente as projeções `IdentityCustomerId` de reservas e propostas passam à identidade corrente. PostgreSQL protege contexto, participantes e imutabilidade, mantendo os predicados das GiSTs. A confirmação serializável revalida escolhas, digest, conflitos e autoridade; recebimentos F1, snapshots e auditoria financeira não são reescritos. Exportações pessoal/empresarial usam schemas 3/2; auditoria profissional não incorpora automaticamente o novo fato.

A jornada real revelou que `DateTime` antes do save tem precisão maior que o valor persistido pelo PostgreSQL. Gerar a resposta e seu fingerprint dos valores recarregados dentro da mesma transação, revalidando autoridade antes do commit. POST, detalhe, lista e replay devem concordar exatamente; não relaxar a comparação de datas para ocultar essa divergência. A revisão não promete cancelar retroativamente uma operação concorrente já linearizada.

Provas adicionais exercitam backfill a partir de banco preenchido, proteção SQL da decisão terminal e recusa de Down após merge persistido, além da igualdade determinística com relógio de precisão submicrossegundo e jornadas reais desktop/celular preservando F1. Contagens e gates finais estão em [PROGRESS](PROGRESS.md). A branch e os commits originais do Dev permanecem preservados; composição e merge pertencem ao orquestrador. Down não remove decisão persistida, e rollback de produção continua operação separada conforme backup/contrato.

## ADR-62 — Exceção M2 depende de dois aceites atuais e não retém o horário

**Data:** 14/10/2026. **Estado:** regras de produto aprovadas; contrato de escrita v0.2 em revisão, não implementado. [Prévia readonly v0.1](docs/contratos/agenda/contrato-m2-excecao-pontual-2026-10-07.md) permanece inalterada; [contrato de escrita proposto](docs/contratos/agenda/contrato-m2-excecao-pontual-2026-10-14-v0.2.md).

A exceção pontual fora do acordo atual exige aceite explícito do profissional do acordo e do proprietário atual da empresa. Só o proprietário atual decide pela empresa; `AgendaGerir`, delegação, papel financeiro ou propriedade passada não substituem esse aceite. A proposta vence no início do atendimento, não reserva o horário enquanto aguarda os dois aceites, e qualquer parte pode desistir livremente antes da efetivação.

O contrato v0.2 em revisão separa escolhas técnicas das regras aprovadas: endpoints explícitos para aceite profissional e empresarial com autoridade revalidada no servidor; nenhum `previewDigest` é presumido na prévia v0.1; GET calcula expiração sem persistir e worker/comando materializa o estado com causalidade correta; mudança de proprietário invalida proposta pendente e exige novos aceites; invalidação de domínio com evento consistente é distinta de rollback integral por falha de serialização/infraestrutura. Esses detalhes não ampliam a regra de produto nem afirmam implementação. Auditoria profissional depende de contrato consumidor temporal próprio.

## ADR-63 — F2 começa pela despesa única pessoal do titular

**Data:** 14/10/2026. **Estado:** regras de produto aprovadas; contrato F2 v0.1 em revisão, não implementado. [Contrato proposto](docs/contratos/financeiro/contrato-f2-despesa-unica-2026-10-14-v0.1.md). A proposta F2 de 07/10 permanece como registro histórico.

A primeira fatia cobre despesa única no financeiro pessoal. O próprio titular registra e marca paga; o valor é positivo em BRL/centavos; a data é a ocorrência, não a data de pagamento. Categoria e descrição são obrigatórias, comprovante opcional, e somente o lançamento pago reduz o realizado, conforme a regra existente. O mesmo titular mantém o lançamento em seu histórico pessoal depois de sair da empresa; essa continuidade não dá acesso à empresa ou a terceiros.

O contrato técnico mantém o recorte pessoal e usa direitos financeiros existentes. Campos, BRL/centavos, idempotência e auditoria seguem as decisões contratuais já aprovadas para esta fatia, sem convertê-las em concessão de acesso ou decisão de produto sobre nova finalidade. Inventário/exportação e retenção após exclusão de conta continuam contratos próprios; esta decisão não cria acesso empresarial nem define retenção destrutiva.

## ADR-64 — CI usa runner self-hosted enquanto a franquia Actions estiver bloqueada

**Data:** 14/10/2026. **Estado:** aprovado por Gabriel nesta data; aplicado na PR do orquestrador. Números 61–63 ficam com as PRs #64/#65; este ADR não reescreve decisões anteriores. [Procedimento](docs/operacao/ci-runner-self-hosted.md).

A franquia de GitHub Actions esgotou e jobs em `ubuntu-latest` falham antes dos steps com anotação de cobrança/limite de gasto. Opções consideradas: aguardar a renovação, aumentar o limite de gasto, tornar o repositório público ou usar runner próprio. Gabriel escolheu o runner self-hosted em container Linux na própria máquina, que não consome minutos hospedados nem altera custos ou visibilidade.

Os workflows `ci` e `docs` passam a exigir `self-hosted`, `linux`, `x64` e `agendamentos-ci`. Steps, gates, timeouts, artefatos e o gate remoto de PR/pós-merge exigido por AGENTS permanecem; muda apenas o executor. Check verde nesse runner vale para a fonte executada, não para produção. Limites: execução só com o PC ligado e o Docker aberto, um job por vez, container privilegiado que executa código das branches do repositório privado, sem segredos de produção. Voltar a `ubuntu-latest` é uma nova decisão registrada, por exemplo quando a franquia for restabelecida ou se o runner próprio também for bloqueado ou cobrado.

## ADR-68 — Separar integração da main e publicação Git do frontend

**Data:** 14/10/2026. **Estado:** ajuste específico preparado, revisão/CI/integração pendentes. [Procedimento e campos observados](docs/operacao/vercel-main-git-deploy-guard-2026-10-14.md). Números 65–67 reservados aos contratos corrigidos do orquestrador, ainda em branches próprias; ADR-64 permanece o runner.

As imagens atuais comprovam Vercel conectado à main com Production Deployment automático; Railway indica autodeploy indisponível por acesso GitHub e Wait for CI ligado. Acrescentar apenas git.deploymentEnabled.main=false no vercel.json efetivamente carregado, depois de confirmar Root Directory. Preservar domínios, build, rewrites, previews e demais campos. Isso permite integrar código sem liberar automaticamente frontend sobre API/schema não confirmados; não habilita CLI/hooks/manual, migration/startup de produção ou custos. Não alegar pausa aplicada pelo rascunho; CI da fonte e pós-merge continuam gates. Reativar Git da main exige janela de publicação própria.

## ADR-69 — Guarda Vercel acompanha o Root Directory efetivo

**Data:** 15/10/2026. **Estado:** correção da proposta ADR-68 na PR #76; integração/CI pendentes. [Campos e procedimento](docs/operacao/vercel-main-git-deploy-guard-2026-10-14.md).

A captura fornecida por Gabriel mostra Root Directory `/`, Project Settings Other e Production Overrides Vite. A regra apenas em frontend/vercel.json não protege esse root. Acrescentar vercel.json na raiz com somente git.deploymentEnabled.main=false; conservar a regra do frontend sem copiar build/headers/rewrites/overrides ao root nem modificar painel/domínios. Incluir o arquivo raiz nos filtros CI push/PR mantém os gates atuais para futuras alterações. CI verde da fonte anterior não aprova a nova árvore; não comprovar a guarda com deploy de teste.

## ADR-65 — Prova de consentimento M2 conserva fatos e identidade histórica

**Data:** 14/10/2026. **Estado:** proposta técnica corrigida e revisada pelo orquestrador; integração/implementação pendentes. [M2 v0.4](docs/contratos/agenda/contrato-m2-excecao-pontual-2026-10-14-v0.4.md), [PR #73](https://github.com/OGabrielcm/app-agendamentos/pull/73). Consome ADR-62; não reescreve v0.3 nem aprova produção.

FactsDigest canônico imutável é repetido em todas as decisões; PayloadHash não o substitui. Criar não aceita; papéis acumulados exigem dois atos; desistir dispensa aceite prévio. Só pendentes são invalidadas; terminal conserva fatos/estado/decisões, admitindo apenas projeção de identidade pela unificação. Replay verifica acesso atual. Efetivação serializável conserva intervalo/preço/duração consentidos e revalida condições atuais; simultaneidade usa confirmação explícita consentida e configuração vigente conforme §17.1, sem bypass profissional/espaço nem hold.

## ADR-66 — F2 protege dois fatos financeiros e sua visibilidade pessoal

**Data:** 14/10/2026. **Estado:** proposta técnica corrigida e revisada pelo orquestrador; integração/implementação pendentes. [F2 v0.3](docs/contratos/financeiro/contrato-f2-despesa-unica-2026-10-14-v0.3.md), [PR #74](https://github.com/OGabrielcm/app-agendamentos/pull/74). Consome ADR-63; ADR-64 pertence ao runner.

Despesa e pagamento são fatos separados imutáveis; estado deriva do pagamento único. NOT NULL, CHECKs/FKs e guardas SQL UPDATE/DELETE são garantias independentes de EF/Down. Comando divergente tem precedência; replay usa estado corrente sem duplicidade. Cursor codificado não autentica posição. Excluir nominalmente eventos F2 da auditoria global antes dos produtores: Reason/EmpresaId nulos não ocultam metadados pessoais. Resolução/histórico próprios após ciclo/saída seguem contrato vigente, sem criação nova ou acesso de terceiro.

## ADR-67 — Auditoria M2/F2 usa prova nominal do produtor e raiz corrente

**Data:** 14/10/2026. **Estado:** proposta técnica corrigida e revisada pelo orquestrador; integração/implementação pendentes. [Auditoria v0.2](docs/contratos/auditoria/contrato-fatos-m2-f2-2026-10-14-v0.2.md), [PR #75](https://github.com/OGabrielcm/app-agendamentos/pull/75). Mantém ADR-58; sem backfill ou cobertura nova de inventário/exportação por inferência.

Allowlist ExcecaoAgenda.* usa decisões/digest e RootInvitationId; fatos de criação/aceite não exigem estado corrente inicial. CausalAtUtc/RecordedAtUtc e TerminalCausalAtUtc/TerminalAtUtc concordam com produtor. Invalidação registra detecção pelo comando autorizado, não evento retroativo na saída/merge; expiração pode ser materializada depois com causalidade no início. Simultaneidade exige prova M2 específica, sem whitelist genérica ampliada. F2 usa PersonalExpenses/PersonalExpensePayments, não Status/colunas fictícias. Raiz/acesso atuais delimitam leitura; ActorId não prova associação. Paginação permite recarga/reinício para eventos tardios, sem checkpoint de ingestão fictício.

## ADR-70 — Registro de ciclo pago empresarial exige administrador global

**Data:** 15/10/2026. **Estado:** autoridade aprovada diretamente por Gabriel; contrato técnico proposto, implementação pendente. [Contrato A2](docs/contratos/financeiro/contrato-a2-ciclo-pago-empresa-2026-10-15.md), [coordenação](docs/planejamento/coordenacao-codex-claude-2026-10-15.md).

Somente administrador global com CanManageUsers atual pode registrar pagamento empresarial aprovado e liberar ciclo/plano. Proprietário e grants financeiros não substituem essa autoridade. Preservar SubscriptionPaidCycle/PlanEntitlementService, capacidades/períodos e benefício do proprietário existentes, sem inferir dívida zero, cobrar ou integrar gateway. Contrato precede implementação A2; produção e publicação conservam seus gates. Codex é o único integrador e compõe memória; Claude entrega A1/F2/A2 em drafts separados, CI verde e revisão do orquestrador, sem merge ou edição dessa memória. CD automático fica para depois da parada obrigatória.

## ADR-71 — Correção A2 conserva histórico e limita a vigência inicial

**Data:** 16/10/2026. **Estado:** decisões de produto aprovadas diretamente por Gabriel neste chat; desenho técnico e implementação pendentes. Complementa ADR-70, preservando a autoridade exclusiva de CanManageUsers. [Proposta A2 v0.2 e encaminhamento](https://github.com/OGabrielcm/app-agendamentos/pull/85#issuecomment-6222307017), [v0.1 preservada](docs/contratos/financeiro/contrato-a2-ciclo-pago-empresa-2026-10-15.md).

Ciclo empresarial registrado errado deve poder ser anulado por um novo fato e substituído por registro correto, preservando o histórico; não atualizar/apagar o ciclo original nem usar SQL manual de produção como fluxo de correção. O contrato técnico precisa definir prova, autoria, instante, idempotência, efeitos nos direitos e composição com a GiST de não sobreposição antes de liberar a escrita A2. Não reescrever snapshots/recebimentos F1/F2, inferir reembolso ou dívida nem desproteger sobreposições para contornar o ciclo anterior.

Limites iniciais aprovados: duração de 1 a 366 dias; início até 15 minutos no passado ou até 90 dias no futuro; início futuro somente como renovação adjacente ao ciclo vigente, com início igual ao fim dele. Não inventar período/preço comercial padrão. Registro e correção permanecem exclusivos do administrador global atual, com gates de autorização, transação, revisão e CI próprios. Esta decisão não aprova tecnicamente a fonte 8080cc1b da #85, não implementa upgrade/downgrade dentro do período nem autoriza publicação, produção ou CD antes da parada.

## ADR-72 — Ritmo de entrega proporcional ao risco

**Data:** 17/10/2026. **Estado:** aprovado diretamente por Gabriel neste chat. Prevalece sobre trechos conflitantes anteriores, inclusive a exclusividade geral do integrador descrita em ADR-70 e a atualização documental por tarefa. [Instruções vigentes](AGENTS.md#ritmo-de-entrega--decisão-de-17102026).

Contrato é exigido para concorrência, financeiro, permissões, schema destrutivo ou privacidade. Telas, textos e ajustes pequenos vão direto ao código, com PR e testes proporcionais. Uma versão por contrato: correções de revisão entram na mesma PR e arquivo, sem nova versão; fontes históricas publicadas permanecem preservadas.

A aprovação vale pela PR. Merge da main sem conflitos só exige novo CI verde, sem nova revisão. Alterações funcionais ou resolução de conflitos exigem revisão proporcional do delta. A integração continua protegida pela ponta efetiva (`--match-head-commit` ou equivalente da API), uma por vez e com CI pós-merge.

Codex revisa e integra risco nas categorias acima. Claude revisa e integra baixo risco (docs, UI sem permissão/dinheiro, testes e CI), com CI verde e proteção de ponta; contratos financeiros/de autorização não viram baixo risco por serem Markdown. Reserva de Claude em PRs de risco já aprovadas continua condicionada ao esgotamento da janela Codex. Comentários nas PRs são curtos; PROGRESS, vault, ADR e catálogo são consolidados nos marcos de encerramento de cada frente, não em toda PR.

Objetivo: chegar à parada obrigatória. Depois, reorganizar pastas em janela sem PRs abertas; só então UI/UX por feature. Permanecem os limites de produção, providers, dados, credenciais e custos e a parada antes de IA real, e-mail externo e QA global; CD não é iniciado por esta decisão.

## ADR-73 — Anulação A2 inclui ciclos encerrados

**Data:** 17/10/2026. **Estado:** decisão aprovada diretamente por Gabriel neste chat e incorporada ao contrato A2 v0.2; registro documental no marco da [PR #89](https://github.com/OGabrielcm/app-agendamentos/pull/89). Complementa ADR-70/71; preserva os registros históricos anteriores. [Aprovação técnica no SHA b0201ddc](https://github.com/OGabrielcm/app-agendamentos/pull/85#issuecomment-6235071864).

O administrador global com CanManageUsers atual pode anular um ciclo empresarial registrado errado mesmo depois de ele terminar. A correção usa novo fato compensatório append-only com motivo obrigatório e, quando cabível dentro dos limites aprovados, novo registro correto. Nada é apagado: ciclo original, histórico e recebimentos permanecem preservados. Direitos desconsideram o ciclo anulado, sem reescrever snapshots F1/F2 ou inferir reembolso, dívida ou cancelamento comercial.

A restrição proposta a ciclos ainda não encerrados foi rejeitada por essa decisão. Não se alteram duração de 1–366 dias, janela de início −15 minutos/+90 dias nem adjacência exata da renovação futura. Aprovação do contrato libera implementação em PR própria; publicação, produção e CD conservam os limites e a parada obrigatória.

## ADR-74 — Preparar frontend e API na mesma imagem Railway

**Data:** 15/10/2026. **Estado:** implementação solicitada por Gabriel, em preparação/revisão; sem publicação. [Procedimento, inventário, corte e rollback](docs/operacao/migracao-vercel-railway-2026-10-15.md). Proposta na PR #77 como ADR-70 e renumerada na composição com a main de 19/10/2026, porque ADR-65 a ADR-73 foram integradas antes; ADR-68/69 preservam a guarda Vercel.

Gabriel pediu migrar completamente a interface da Vercel para Railway. Usar o serviço API existente para servir React compilado e `/api` na mesma origem; manter PostgreSQL privado separado. Estágio Node com lockfile, build de origem relativa e cópia somente de dist para wwwroot; imagem final ASP.NET não root, sem dependências de produção novas. O host passa a fornecer headers e cache antes definidos na Vercel; fallback GET/HEAD público exclui `/api` e `/health` e não transforma arquivo ausente em HTML. A política global de autenticação continua no backend, com origens exatas no guard de escrita.

Adicionar gate de construção da imagem ao CI existente. Não aplicar o patch Railway staged, publicar manualmente, mudar credenciais, migrar banco, adquirir domínio ou retirar recursos por extensão. A retirada completa exige endereço canônico validado, plano para links antigos, compatibilidade da API/schema e janela de produção. Redirecionamento provisório em vercel.app mantém dependência do provedor; sua existência não equivale ao encerramento.

## ADR-75 — Planos mensais e contratação manual

**Data:** 19/10/2026. **Estado:** decisões de produto aprovadas diretamente por Gabriel; contrato técnico #97 em revisão, sem implementação por este registro. A ADR-74 de hospedagem está reservada na [PR #77](https://github.com/OGabrielcm/app-agendamentos/pull/77); as decisões integradas anteriores permanecem intactas. [Regras §2.2](docs/produto/regras-negocio-v2.md#22-empresa), [proposta de planos](https://github.com/OGabrielcm/app-agendamentos/pull/97).

Preços iniciais em BRL, com periodicidade exclusivamente mensal: plano pessoal pago **R$ 50,00**; empresa com **5 espaços R$ 150,00**, **10 espaços R$ 300,00** e **20 espaços R$ 500,00**. A contratação começa manual: pagamento fora do aplicativo e registro do ciclo pelo administrador global com CanManageUsers atual. A liberação ocorre em **até 1 dia útil após o pagamento**. Isso não implementa gateway, cobrança automática ou verificação automática de pagamento.

Gabriel confirmou nesta retomada: a vigência é de **um mês de calendário desde a liberação pelo administrador, ajustando ao último dia quando necessário**. Não substituir essa decisão por 30 dias fixos nem por qualquer duração de 1 a 366 dias para atender um pedido mensal. O contrato técnico deve explicitar os instantes e a renovação, preservando a adjacência e as garantias A2; os fatos e migrations já integrados não são reescritos.

O texto da forma de pagamento (PIX e beneficiário) permanece em aberto. Upgrade/downgrade **dentro do ciclo** também está em aberto: a descrição histórica de proporcionalidade não libera essa implementação. Preço e periodicidade aprovados não aprovam tecnicamente a fonte 646ab621 da #97. A3, idempotência, privacidade e concorrência exigem o contrato corrigido. Nenhuma autorização nova de produção, e-mail externo, custos ou dados reais decorre deste ADR.

## ADR-76 — Registro aberto exige contrato próprio

**Data:** 19/10/2026. **Estado:** intenção de produto aprovada diretamente por Gabriel; contrato próprio ainda não escrito. Registro aberto deve estar disponível para qualquer pessoa. Essa decisão não cria rota, tabela ou permissão no aplicativo e não substitui o fluxo por convite já existente.

O contrato próprio definirá elegibilidade, estados, prova de titularidade e integração com verificação de e-mail. Não atribuir a esta decisão uma regra ainda não aprovada de verificação antes do uso, nem presumir que o contrato #96 já encerra esse desenho. Domínio/remetente, provedor, retenção e categorias de envio preservam seus gates; e-mail externo continua fechado. [Revisão de e-mail](https://github.com/OGabrielcm/app-agendamentos/pull/96), [estado corrente](PROGRESS.md).

## ADR-77 — Staging sintético isolado no Railway

**Data:** 19/10/2026. **Estado:** criação, custo Railway Hobby e publicação de staging autorizados diretamente por Gabriel; implementação e publicação exigem evidência própria. Complementa a hospedagem ADR-74, sem autorizar corte de produção.

Amigos de Gabriel validarão pela internet a mesma revisão integrada na main, incluindo a correção #98, em projeto separado `app-agendamentos-staging` (aaa85d4b-ac94-409f-a4e9-d33d550f1fe9). O ambiente padrão desse projeto chama-se `production`, mas é exclusivamente sintético: PostgreSQL, segredos e domínio próprios, sem compartilhar recursos de produção. A interface e a API usam a mesma origem, com aviso visível **AMBIENTE DE TESTE — dados fictícios**. O seed provisiona gestor, profissional e dois testadores fictícios, empresa e exemplos; senhas são privadas, fora do Git. A recriação se restringe ao banco descartável desse projeto.

A autorização inclui migrations controladas do staging e autodeploy da main com **Wait for CI**, preservando os gates do runner. Habilitar **App Sleeping** para reduzir custo e conferir sua aplicação após o deploy; consultas periódicas e conexões ociosas podem impedir suspensão. Na configuração sintética validada, pausar o polling dos quatro workers após um minuto sem atividade HTTP, retomando juntos no próximo acesso, e liberar conexões ociosas do pool; nenhuma regra SQL ou rotina de produção muda. Trabalhos pendentes aguardam retomada enquanto o staging está ocioso/dormindo, sem garantia de execução no horário. Configuração habilitada não comprova suspensão ou economia observada. Registrar consumo observado e estimativa separadamente da fatura; Hobby inclui US$ 5 de uso na mensalidade mínima, compartilhada pelo workspace.

IA e e-mail externo ficam desligados. Validação humana por Emmanuel e Marcela precede qualquer publicação de produção. Produção mantém source Git ausente, guarda Vercel main=false e patch 62fc9e15-d4d7-4912-a94b-337ca74807ad apenas STAGED; não aplicar esse patch. Esta exceção permite CD somente do staging sintético: produção, IA real, e-mail externo, QA global e dados reais conservam seus limites. [Estado corrente](PROGRESS.md), [composição de staging](https://github.com/OGabrielcm/app-agendamentos/pull/100).


## ADR-78 — Cadastro confirmado e implementação sintética de autenticação

**Data:** 20/10/2026. **Estado:** decisões de Gabriel e contratos aprovados; implementação nas PRs #103–#106 em revisão, sem integração/publicação por este registro. Complementa ADR-76 e preserva ADR-72/77. Fontes: contratos [#96](https://github.com/OGabrielcm/app-agendamentos/pull/96) e [#102](https://github.com/OGabrielcm/app-agendamentos/pull/102), integrados respectivamente em 945cdd6 e 685a859.

D-C1: link enviado ao e-mail primeiro; definição de senha e confirmação do nome/aceite somente pelo titular no consumo. Nome e aceite da solicitação anônima são provisórios. D-C2: expirar cadastros não confirmados após sete dias desde a última solicitação; remover somente o que puder ser apagado com segurança. Convites, auditoria e FKs são preservados; contas ativadas ficam fora da limpeza. D-C3: no máximo 50 novas contas pendentes por hora no sistema, contadas por criação imutável mesmo após ativação; cota cheia mantém o mesmo 202 genérico e não cria conta/job novo, sem limitar login ou substituir os limites de reenvio.

Gabriel autorizou quatro fatias sequenciais: fila/worker local com reserva e fencing; backend de verificação/recuperação; cadastro pendente e limpeza; telas ocultas por flags. Uma migration por integração. Nome do app, remetente e domínio são configuráveis, com placeholders sintéticos. Transporte somente local, flags desligadas e sem dados reais. D-C4 (privacidade/termos), domínio e provedor permanecem pendentes; não inventar textos nem habilitar envio externo. A quinta fatia, links no login, aguarda Gabriel encerrar o teste manual de Emmanuel/Marcela; o visual e DOM do login publicado são preservados. Produção, IA real e QA global continuam fechados. Estado de testes/CI e bloqueios de integração ficam em [PROGRESS](PROGRESS.md).

## ADR-79 — Foco no autônomo e verificação local antes do merge

**Data:** 21/10/2026. **Estado:** decisão direta de Gabriel, vigente; prevalece sobre trechos conflitantes de ADR-72/77 e instruções anteriores. Número 78 preservado para o registro da frente de autenticação na PR #106 congelada; não incorporar seu código ou reabrir a frente por este ADR.

O produto passa a focar somente o profissional autônomo. Empresa, dono, atendente, vínculos, M2, A2, transferência, escala, comunicação e planos empresariais ficam congelados na interface. Código, contratos e regras permanecem preservados; não iniciar novas frentes empresariais. PRs #97 e #103, #104, #105, #106 ficam em rascunho com bilhete, sem revisão, integração ou retomada até pedido explícito de Gabriel.

Modo profissional é somente de interface e entra por etapas, com `VITE_PROFESSIONAL_MODE=false` por padrão, preservando a interface atual quando false. Claude integra UI de baixo risco; Codex revisa backend sensível (concorrência, dinheiro e permissões), com contrato somente quando esse risco existir. Etapas #107 (menu/contexto/textos) e #108 (Semana, empilhada sobre #107) continuam na frente Claude. Remarcar mantém proposta e link do cliente já existentes; remarcação direta ficará para outra mudança de backend revisada por Codex.

Gabriel não quer depender do runner self-hosted de seu computador. CI verde na ponta deixa de ser condição de merge. O integrador executa e registra na PR a checagem local proporcional: build, tsc, Prettier e testes Node no frontend; jornadas com mocks quando tocar interface; testes .NET da área para backend; validação de docs para documentação. Uma integração por vez, SHA esperado, revisão por risco e conferência dos efeitos nos providers permanecem. Remover gatilhos push/pull_request de ci.yml e docs.yml, mantendo somente workflow_dispatch e a bateria disponível. Jornadas reais e PostgreSQL completos rodam uma vez antes de qualquer publicação em produção, que continua sem autorização. A verificação local exigida não permite ocultar falhas ou afrouxar assertions.

Staging sintético separado segue main com checkSuites=false, sem esperar CI; preservar App Sleeping, scripts, banco, domínios e demais campos. Depois do merge de #107, ligar VITE_PROFESSIONAL_MODE=true como variável/argumento de build somente desse serviço. Acrescentar ao seed um profissional sintético sem vínculo empresarial; não remover o acordo 08h–18h do profissional Kit B nem editar dados dos testadores para liberar sua agenda. Senha fora do Git. Nada muda em produção, nenhum envio externo de e-mail ou custo novo é autorizado. IA real e QA global mantêm seus gates. [Estado corrente](PROGRESS.md), [nota de escopo](docs/produto/regras-negocio-v2.md#nota-de-escopo--21102026).


## ADR-80 — Agenda profissional: expediente, fatos de presença e bloqueios pessoais

**Data:** 21/10/2026. **Estado:** decisões de produto consumidas da proposta aprovada por Gabriel; implementação da [PR #116](https://github.com/OGabrielcm/app-agendamentos/pull/116) ainda em revisão. Complementa ADR-79, sem abrir empresas, envio externo ou produção. [Contrato v1.0 na fonte revisada](https://github.com/OGabrielcm/app-agendamentos/blob/a795df540f389c5767bf27de16acdde9870804e0/docs/propostas/contrato-agenda-expediente-bloqueios-status-2026-10-21.md).

Expediente particular tem até dois intervalos por dia, padrão segunda a sábado09h–19h e domingo fechado até salvar. Salvar muda somente o expediente; não cancela/move atendimento e fora do expediente apenas avisa. Confirmado e Em atendimento são fatos com datas(ConfirmedAtUtc/ArrivedAtUtc) no atendimento Agendado, sem ampliar o enum. Concluir antes do início exige chegada registrada; falta após chegada é recusada. Remarcar segue proposta e aceite do cliente, limpando confirmação/chegada no novo horário. Bloqueio é pessoal, sem conceder poder sobre contexto empresarial; código empresarial continua preservado/congelado conforme ADR-79.

Para atendimento×bloqueio, Serializable/SSI é tecnicamente aceitável em vez de pg_advisory_xact_lock se todos os caminhos leem/verificam e gravam nessa mesma garantia, com falhas40001/40P01 convertidas em409. A aceitação dessa estratégia não aprova a implementação sem teste de disputa determinístico, isolamento provado e ausência de fatos parciais. O contrato mantém endpoints, schema e critérios detalhados na mesma versão; o ADR conserva escolhas de produto/arquitetura entre as PRs de backend e interface. Ponta atual, achados e evidências ficam em [PROGRESS](PROGRESS.md).


## ADR-81 — Retirada da Vercel e centralização da hospedagem no Railway

**Data:** 23/10/2026. **Estado:** decisão direta de Gabriel, vigente. Complementa ADR-74/77/79 e substitui o uso da Vercel na ADR-03 e as guardas específicas da Vercel nas ADR-68/69, sem reescrever seus registros históricos.

Gabriel apagou o projeto Vercel e decidiu centralizar telas e API no Railway. A [PR #129](https://github.com/OGabrielcm/app-agendamentos/pull/129) removeu `vercel.json`, `frontend/vercel.json` e `frontend/.vercelignore` e tornou opcional a checagem `frontendUrl` do monitor local. Os cabeçalhos CSP, HSTS, X-Frame-Options, nosniff, Referrer-Policy e Permissions-Policy são responsabilidade da própria API, conforme a operação documentada.

O staging sintético separado usa a imagem única com telas e API em `https://app-agendamento-staging.up.railway.app`; `AllowedHosts` e `Cors__AllowedOrigins__0` acompanham essa origem no provedor. A produção Railway em `api-production-ef992.up.railway.app` permanece somente com a API e sem interface até o corte explicitamente autorizado para a imagem única. A retirada da Vercel não autoriza esse corte, deploy ou migration de produção, aplicação do patch 62fc9e15, envio externo de e-mail, IA real, QA global ou custo novo; os limites da ADR-79 permanecem.

Execução, evidências e bilhetes ficam nas PRs, com navegação em [PROGRESS](PROGRESS.md) e no [procedimento de migração](docs/operacao/migracao-vercel-railway-2026-10-15.md). A decisão não transforma integração em prova de publicação.


## ADR-82 — Financeiro do autônomo em abas

**Data:** 24/10/2026. **Estado:** decisão direta de Gabriel, vigente. Complementa ADR-79 e consome as regras de pagamento (11.1) e a despesa única pessoal (ADR-63/66), sem mudar backend, contrato ou produção.

Gabriel aprovou um protótipo comparado com duas referências públicas (estilo Fresha e estilo Trinks). A tela Financeiro do modo profissional passa a ter abas no padrão da Minha conta: Painel (abre primeiro, com os quatro números e os dois gráficos), A receber, Movimentações e Despesas. O período ganha Personalizado, limitado a 31 dias porque a API do resumo recusa intervalos maiores. A receber tem duas visões: todas em aberto (padrão, comportamento atual da API) e do período. Movimentações abre o detalhe do atendimento em painel lateral.

Pagamento parcial continua fora, conforme a regra 11.1. Não haverá botão flutuante: a ação principal fica na barra comum e muda conforme a aba (Registrar pagamento ou Nova despesa). Gabriel registrou que o app é mobile primeiro e desktop em segundo. A aba Despesas reaproveita o painel F2 existente. O Resultado do período, mostrado no card Recebido, é o recebido menos as despesas pagas, usando a data do pagamento da despesa, como o Recebido já usa a data de confirmação do pagamento. Empresas e dependentes seguem congelados (ADR-79).


## ADR-83 — Remarcação direta do autônomo

**Data:** 27/10/2026. **Estado:** vigente, integrada após a revisão do Codex (agenda e cota, ADR-72/79). Executa o item obrigatório "remarcação direta" do [plano das 2 sprints](docs/planejamento/avaliacao-plano-mvp-2026-10-27.md), previsto na ADR-79 como mudança de backend revisada pelo Codex. Complementa ADR-43 e ADR-80 sem reescrevê-las.

O profissional autônomo pode mudar o horário de um atendimento particular futuro e agendado sem o aceite do cliente, por `POST /api/v2/particular/agendamentos/{id}/remarcar` com `date` e `startTime`. O atendimento mantém ID, cliente, serviço, duração e preço. As validações são as da criação e do aceite da proposta, na mesma transação serializável: horário futuro válido, bloqueio pessoal, período empresarial, choque com atendimento e com proposta pendente de outro atendimento. Mesmo mês não consome cota; mudar para um mês que já tem 30 no plano gratuito devolve 409 `LIMITE_AGENDAMENTOS`. A mudança limpa confirmação e chegada, anula o link individual do cliente, invalida a proposta pendente do próprio atendimento, refaz os avisos da caixa local e grava `AgendamentoContextual.Remarcado` com o ator. Disputas do PostgreSQL voltam como 409.

`PUT .../reagendar` continua respondendo 409 `PROPOSTA_OBRIGATORIA` para não mudar o contrato antigo; a proposta com aceite continua disponível. Empresas seguem congeladas (ADR-79) e não ganham remarcação direta. O aviso ao cliente fica com o profissional, pela mensagem pronta do WhatsApp na tela; não há envio externo.

## ADR-84 — Servidor MCP interno sem biblioteca nova

**Data:** 27/10/2026. **Estado:** vigente, integrada após a revisão do Codex (permissões e financeiro, ADR-72/79). Executa o item "servidor MCP e ferramentas 1 e 2" do [plano das 2 sprints](docs/planejamento/avaliacao-plano-mvp-2026-10-27.md). IA real, provedor, custo e biblioteca MCP continuam fechados sem decisão de Gabriel.

O servidor MCP fica dentro da API, em `POST /api/v2/mcp`, como JSON-RPC 2.0 simples (`initialize`, `ping`, `tools/list`, `tools/call`), sem pacote novo. A rota exige a mesma autenticação das telas (JWT ou sessão do navegador, com a guarda de origem) e cada chamada revalida a credencial no banco (conta ativa, carimbo de segurança e sessão); toda ferramenta lê somente dados do usuário logado no contexto particular. Erro de regra volta como resultado da ferramenta com `isError` e `codigo`; credencial inválida volta 401.

`resumo_financeiro(de, ate)` exige ciclo pago ativo no servidor (`RECURSO_PAGO` sem ele), aceita até 12 meses e devolve, por mês, recebido, despesas pagas pela data do pagamento, resultado, agendado e faltas, além do total em aberto; reaproveita o resumo do Financeiro mês a mês. `clientes_assiduos(de, ate, limite)` ordena por atendimentos concluídos e devolve só nome, quantidade e data do último, sem telefone ou e-mail. Os QAs validam as ferramentas por chamadas fixas e dados sintéticos, não pelo texto de um modelo.

## ADR-85 — Criar atendimento pela IA só com confirmação

**Data:** 27/10/2026. **Estado:** proposta em PR, pendente da revisão do Codex (agenda, ADR-72/79); depende da ADR-84. Ferramenta 3 do [plano das 2 sprints](docs/planejamento/avaliacao-plano-mvp-2026-10-27.md), com linha de corte em 13/11.

`criar_atendimento` nunca grava na primeira chamada. Com cliente, serviço, data e horário, devolve uma prévia validada pela mesma regra da série (cota, bloqueio, choque, período empresarial) e um código de confirmação protegido pelo Data Protection do ASP.NET, válido por 10 minutos e ligado à conta. Só a chamada com esse código cria o atendimento, pelo caminho normal de criação, que revalida tudo; cada prévia tem um identificador próprio e o código vale uma vez: a criação registra `Mcp.ConfirmacaoUsada` na auditoria dentro da mesma transação serializável, e repetir o código, mesmo depois de cancelar ou remarcar, devolve `CONFIRMACAO_USADA`, sem afetar outras prévias do mesmo cliente e serviço. A criação exige a duração mostrada na prévia (`PREVIA_DESATUALIZADA` se o serviço mudou), e clientes unificados são resolvidos para o sobrevivente, por nome ou por identificador. Sem data ou horário, a ferramenta pergunta; o horário não é proposto automaticamente (pendência de produto para Gabriel). Nome de cliente ou serviço repetido, inclusive com diferença só de acento, maiúscula ou espaço, devolve as opções para escolha por identificador, nunca um palpite. Cliente ou serviço de outra conta é tratado como inexistente.

## ADR-86 — Conversa com roteador trocável e sem modelo externo

**Data:** 27/10/2026. **Estado:** proposta em PR, pendente da revisão do Codex; depende das ADR-84/85. Item "ligação com o modelo" do [plano das 2 sprints](docs/planejamento/avaliacao-plano-mvp-2026-10-27.md), feito sem IA real, custo ou dado enviado para fora.

`POST /api/v2/assistente/conversa` recebe a mensagem e pede a um `IAssistantToolRouter` só a escolha da ferramenta MCP e dos argumentos. O texto da resposta vem sempre da ferramenta, montado pelo servidor; o roteador não escreve números nem nomes, e ferramenta desconhecida vira a mensagem de ajuda. A confirmação de atendimento volta só pelo campo `confirmacao` da entrada; qualquer `confirmacao` devolvida pelo roteador é descartada. Quando a ferramenta pergunta (cliente, serviço, data, horário ou escolha entre nomes repetidos), a resposta traz `continuacao`, um código protegido de 10 minutos ligado à conta com a ferramenta e os argumentos já informados; a próxima mensagem, ou a `escolha` de uma das opções, completa esses argumentos. Períodos acima do limite da ferramenta não são encurtados: a ferramenta recusa com `PERIODO_INVALIDO`. O roteador padrão é local e determinístico, por palavras-chave em português (balanço, clientes assíduos, marcar), suficiente para o MVP e para o QA por chamadas fixas. Trocar por um modelo (Ollama local em loopback, que já existe desligado, ou um provedor externo) é trocar a implementação da interface e depende das decisões pendentes de Gabriel sobre provedor, custo e dados enviados.

## ADR-87 — Haiku 5.5 como roteador da conversa, só no staging

**Data:** 27/10/2026. **Estado:** proposta em PR, pendente da revisão do Codex; depende da ADR-86. Gabriel aprovou em 27/10/2026 testar o Claude Haiku 5.5 com o pacote oficial `Anthropic` para C#; a chave e a variável ficam com ele.

`AnthropicToolRouter` implementa o `IAssistantToolRouter` da ADR-86 com `claude-haiku-5-5`, esforço baixo e as ferramentas MCP como ferramentas do modelo. O modelo recebe só a mensagem digitada, a data de hoje e o esquema das ferramentas; nunca recebe o resultado delas, então valores, clientes e agenda não saem do servidor, e o texto da resposta continua montado pelo servidor. O campo `confirmacao` é retirado do esquema e de qualquer argumento devolvido, para que só o botão da interface confirme uma gravação. Ferramenta desconhecida ou resposta sem ferramenta vira a ajuda.

Liga apenas com `AssistenteAnthropic__Enabled=true`, `ANTHROPIC_API_KEY` presente e o ambiente validado como staging sintético; em qualquer outro caso o roteador local continua. Falha da API, tempo esgotado ou o limite de 500 chamadas por dia também caem no roteador local, sem erro para o usuário. O prazo de 15 s vale para a chamada inteira e não há nova tentativa. A cota diária fica no banco: cada consulta ao modelo grava `Assistente.ModeloConsultado` na auditoria, sem ator nem mensagem, sob trava transacional, e sobrevive à reinicialização do processo. Durante uma pergunta da conversa, o modelo recebe só a ferramenta esperada. Custo estimado: US$ 0,10 por milhão de tokens de entrada e US$ 0,50 de saída, cerca de US$ 0,0003 por mensagem. Produção, provedor definitivo e envio de dados reais continuam fechados.

## ADR-88 — Avisos da cota e teste do Financeiro no plano grátis

**Data:** 27/10/2026. **Estado:** decisão direta de Gabriel, aprovada; avisos integrados na #158, teste do Financeiro em PR pendente da revisão do Codex (dinheiro, permissão e migration). Muda o PRD v2 congelado para o MVP, por isso fica registrada aqui. Os números ADR-85 a ADR-87 estão reservados para as PRs #141, #144 e #151.

**Avisos da cota de 30.** O plano grátis continua com 30 agendamentos particulares por mês. A agenda avisa em dois momentos:
- ao chegar a 25 no mês: "Faltam 5 atendimentos do plano grátis neste mês.";
- ao tentar marcar o 31º: "Você chegou aos 30 atendimentos do plano grátis deste mês. Os já marcados continuam valendo. Para marcar mais, assine o plano pago ou aguarde o dia 1º."

**Financeiro no plano grátis.** O Financeiro completo fica liberado nos primeiros 30 dias depois da criação da conta, como teste. Passado esse prazo, sem ciclo pago ativo, a consulta e os novos lançamentos ficam bloqueados no servidor, não só na tela. A exportação dos dados pessoais, financeiros inclusive, continua liberada em qualquer plano. A regra substitui a consulta permanente do histórico financeiro no plano grátis (§2.1 das regras de negócio); o prazo conta da criação da conta, não do uso, porque o limite de 30 atendimentos zera todo mês e não serve como marco único.

**Implementação do teste.** A conta passa a guardar `CreatedAtUtc`; a migration preenche as contas existentes com o momento da publicação, então elas ganham 30 dias a partir dela (escolha de Gabriel em 27/10). O teste vale só para conta que nunca teve ciclo pago pessoal; quem teve e venceu não ganha teste. Durante o teste, `direitos` devolve leitura e lançamentos liberados e `financeTrialEndsAtUtc`. As gravações (recebimento pessoal e despesa) aceitam o teste como prova no lugar do ciclo, revalidada no instante final como o ciclo. Fora do teste e sem ciclo pago (próprio ou benefício de empresa própria), resumo, despesas, recebimentos pessoais e a ferramenta MCP `resumo_financeiro` devolvem 403 `FINANCEIRO_BLOQUEADO`. Criar despesa e declarar recebimento pessoal são lançamentos novos e ficam bloqueados fora do teste e sem ciclo pago, com o mesmo `FINANCEIRO_BLOQUEADO`. Marcar como paga uma despesa já registrada continua permitido depois do teste: o [contrato F2](docs/contratos/financeiro/contrato-f2-despesa-unica-2026-10-14-v0.3.md) já a trata como resolução de registro existente, que não exige ciclo vigente, e a ADR-88 não muda essa decisão. A reconciliação também continua: repetir um comando já aplicado devolve o resultado gravado, e a consulta de comando segue liberada, para que quem perdeu a resposta no limite do teste saiba o que foi gravado. A exportação pessoal (versão 4) passa a incluir despesas, pagamentos de despesa e recebimentos pessoais, em qualquer plano. Ficam fora do bloqueio também a chave Pix e o snapshot financeiro do atendimento.

## ADR-89 — Entrada pública, cadastro e conversa com a IA no MVP

**Data:** 04/11/2026. **Estado:** decisão direta de Gabriel no chat, aprovada; implementação pendente em PRs próprias. Amplia o PRD v2 congelado para o MVP, por isso fica registrada aqui, como a [ADR-88](#adr-88--avisos-da-cota-e-teste-do-financeiro-no-plano-grátis). Os números ADR-85 a ADR-87 continuam reservados para as PRs #141, #144 e #151.

**Landing page.** Página pública que apresenta o serviço e os planos e leva para "Criar conta". Mostra os planos do autônomo da [ADR-75](#adr-75--planos-mensais-e-contratação-manual) e da [ADR-88](#adr-88--avisos-da-cota-e-teste-do-financeiro-no-plano-grátis): grátis com 30 agendamentos por mês e Financeiro liberado nos primeiros 30 dias; pago por R$ 50,00 por mês. As faixas de empresa aparecem como "em breve", sem preço, contratação ou cadastro, porque empresas seguem congeladas pela [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge). Fica no próprio app, sem hospedagem nova.

**Cadastro, verificação e recuperação de senha.** Entram no MVP. As PRs [#103](https://github.com/OGabrielcm/app-agendamentos/pull/103), [#104](https://github.com/OGabrielcm/app-agendamentos/pull/104), [#105](https://github.com/OGabrielcm/app-agendamentos/pull/105) e [#106](https://github.com/OGabrielcm/app-agendamentos/pull/106) saem do congelamento da ADR-79 e são recompostas sobre a main antes da revisão. Seguem as propostas de [e-mail e recuperação](docs/propostas/contrato-email-verificacao-recuperacao-2026-10-19.md) e de [cadastro aberto](docs/propostas/contrato-cadastro-aberto-2026-10-19.md), com os gates de autenticação da [AGENTS](AGENTS.md). A [#97](https://github.com/OGabrielcm/app-agendamentos/pull/97), tela de planos e contratação, continua congelada.

**E-mail.** Decisões da proposta de e-mail:
- D-1: provedor **Resend**, no plano gratuito, por API HTTP. Nenhum custo novo enquanto o volume couber no plano gratuito; passar para plano pago é nova decisão.
- D-2: domínio **atendaly.com**, com disponibilidade conferida e compra pendente por Gabriel. O envio externo só começa com o domínio comprado e com SPF, DKIM e DMARC válidos. Remetente e subdomínio de envio ficam para a configuração do domínio.

D-3 (retenção), D-4 (categorias externas) e os textos legais D-C4 (aviso de privacidade e termos de uso, com versão) continuam pendentes e bloqueiam o cadastro com dados reais. Até lá, as mensagens de conta ficam na caixa de testes local e no staging sintético.

**Conversa com a IA.** Uma tela de conversa e um botão flutuante nas telas principais do modo profissional. O botão abre a mesma conversa num painel que sobe de baixo para cima. Tela e painel compartilham a conversa. A interface entra depois do backend do assistente ([#141](https://github.com/OGabrielcm/app-agendamentos/pull/141) → [#144](https://github.com/OGabrielcm/app-agendamentos/pull/144) → [#151](https://github.com/OGabrielcm/app-agendamentos/pull/151)). IA real, provedor e custo seguem os limites dessas PRs: só no staging sintético até nova decisão.

## ADR-90 — Nome do produto: Atendaly

**Data:** 04/11/2026. **Estado:** decisão direta de Gabriel no chat, aprovada e aplicada na interface.

O produto passa a se chamar **Atendaly**, alinhado ao domínio atendaly.com da [ADR-89](#adr-89--entrada-pública-cadastro-e-conversa-com-a-ia-no-mvp). A marca na interface (`Brand`), o título da página e os rodapés trocam "agenda" por Atendaly. O símbolo "a·" e o favicon "A" continuam. Os nomes de tela e de menu, como Agenda, não mudam, porque descrevem a função e não a marca. O nome do repositório, os pacotes e os documentos históricos não mudam por esta decisão.

## ADR-91 — Período personalizado do Financeiro sem limite de 31 dias

**Data:** 05/11/2026. **Estado:** decisão direta de Gabriel no chat, aprovada; implementação pendente em PR própria.

O período personalizado do Financeiro do modo profissional deixa de ter o limite de 31 dias entre as datas. A pessoa escolhe qualquer intervalo, desde que a data final não seja anterior à inicial. A decisão substitui o "intervalo de até 31 dias" do [contrato F1 v1.3](docs/propostas/contrato-f1-forma-desconto-pix-resumo-2026-10-21.md) para `GET /api/v2/financeiro/resumo` e o limite correspondente na tela (`maxDays`).

A regra de plano não muda: no plano grátis, a consulta segue a [ADR-88](#adr-88--avisos-da-cota-e-teste-do-financeiro-no-plano-grátis). A implementação deve manter o resumo rápido em períodos longos, por exemplo agrupando o gráfico por mês quando o intervalo for grande, e cobrir isso com testes. Os outros limites de 31 dias, como agenda, bloqueios e calendário, não mudam por esta decisão.

## ADR-92 — Remetente, subdomínio e transporte provider do Resend

**Data:** 05/11/2026. **Estado:** configuração do domínio feita por Gabriel no chat, vigente; adaptador integrado na Fase 3 do [plano de lançamento](docs/planejamento/plano-lancamento-2026-11-10.md), com o envio externo desligado. Completa a D-2 da [ADR-89](#adr-89--entrada-pública-cadastro-e-conversa-com-a-ia-no-mvp).

**Domínio e DNS.** O atendaly.com foi comprado na Cloudflare, por 1 ano e sem renovação automática, e o DNS fica na própria Cloudflare. O domínio está verificado no Resend, na região `sa-east-1` (São Paulo), com DKIM em `resend._domainkey`, MX e SPF de retorno no subdomínio `send` e o CNAME `rsend`. O DMARC começa em `p=none`, só monitoramento, com os relatórios no DMARC Management da Cloudflare. Rastreamento de abertura e de clique fica desligado no Resend, para não reescrever os links de verificação e recuperação.

**Remetente.** `nao-responda@atendaly.com`, com o nome exibido vindo de `Email__AppName` (Atendaly).

**Transporte `provider`.** `ResendEmailTransport` chama `POST https://api.resend.com/emails` com `HttpClient`, sem pacote novo, envia o corpo em texto e manda o `Id` da tentativa no cabeçalho `Idempotency-Key`. Respostas 400, 401, 403, 404, 405 e 422 contam como `Falhou`; 409, 429, 5xx, timeout e erro de conexão contam como `Ambigua`, como pede a proposta de e-mail. Com `Email__Transport=provider`, a API não inicia sem `Email__ProviderApiKey`, nome exibido válido, remetente fora do domínio sintético e `Email__FrontendOrigin` HTTPS exato, mesmo com `Email__AccountMessages=false`. A chave fica só em variável de ambiente, fora do Git e dos logs.

**Destinatários reais (19/11/2026, Fase 4).** O padrão segue `Email__Transport=local`, que só entrega ao domínio sintético. Com `provider`, `Email__ExternalRecipients` escolhe o modo: `none` (padrão, ninguém), `allowlist` (só `Email__ExternalRecipientAllowlist`, e-mails separados por vírgula, para o ensaio) ou `open` (qualquer e-mail válido). O modo é explícito para que uma lista mal configurada nunca vire envio aberto, e os dois modos exigem `Email__AccountMessages=true`. O provider nunca envia a endereços `.invalid` nem terminados em ponto. Valem ainda tetos para todos os tipos juntos: 8 e-mails por pessoa em 24 horas e `Email__GlobalHourlyLimit` por hora (padrão 100). Com `TrustedProxies__RailwayEdge=true`, os limites de tentativas usam o IP do cliente que a borda do Railway informa em `X-Real-IP`, e não o IP do proxy, que é o mesmo para todos. Ligar a produção com cadastro aberto foi decidido por Gabriel em 19/11/2026; o ensaio com os endereços dele vem antes.

## ADR-93 — Retenção de 90 dias e só e-mails de conta no envio externo

**Data:** 05/11/2026. **Estado:** decisão direta de Gabriel no chat, vigente; limpeza automática implementada em 11/11/2026 (`AccountMessageRetention`, uma vez por dia). Decide a D-3 e a D-4 da [proposta de e-mail](docs/propostas/contrato-email-verificacao-recuperacao-2026-10-19.md).

**D-3, retenção.** `AccountMessageJobs`, `AccountMessageAttempts`, as capturas de conta e os IDs do provedor ficam guardados por 90 dias depois de encerrados e então são apagados. Essas linhas não têm corpo, link nem endereço de e-mail. Do lado do Resend vale o prazo da política do fornecedor para o plano contratado. A limpeza roda uma vez por dia, só em tarefas encerradas (`Sent`, `Captured`, `Failed`, `Cancelled`), contando os 90 dias a partir do último evento da tarefa (criação, envio ou fim da última tentativa), com o relógio do banco e em lotes que pulam linhas bloqueadas.

**D-4, categorias externas.** Só as mensagens de conta saem pelo provedor: confirmação de cadastro, verificação de e-mail, recuperação de senha, aviso de senha alterada e aviso de cadastro existente. Confirmações e lembretes para clientes continuam na caixa local; levá-los ao provedor exige contrato próprio, porque os clientes não têm conta nem e-mail verificado.

## ADR-94 — Textos legais por rascunho revisado por Gabriel

**Data:** 05/11/2026; atualizada em 11/11/2026. **Estado:** decisão direta de Gabriel no chat, vigente. Decide o caminho da D-C4 da [proposta de cadastro aberto](docs/propostas/contrato-cadastro-aberto-2026-10-19.md).

**Decisão.** O Claude prepara o aviso de privacidade e os termos de uso, e Gabriel revisa, completa e aprova. A versão 1.0 foi aprovada em 11/11/2026 na [#189](https://github.com/OGabrielcm/app-agendamentos/pull/189): [aviso de privacidade](docs/propostas/aviso-privacidade-v1.0-2026-11-10.md) e [termos de uso](docs/propostas/termos-uso-v1.0-2026-11-10.md). Os rascunhos 0.1 da #179 não foram integrados. Recomenda-se revisão de advogado antes de abrir o cadastro ao público.

**Para valer.** Os textos são publicados como páginas estáticas com versão em `https://atendaly.com/legal/`, e `Signup__PrivacyNoticeVersion=1.0`, `Signup__PrivacyNoticeUrl` e `Signup__TermsUrl` passam a apontar para elas. A exclusão de conta segue o [contrato de 11/11/2026](docs/propostas/contrato-exclusao-conta-pessoal-2026-11-11.md). Antes de abrir o cadastro com dados reais falta conferir o encaminhamento de contato@atendaly.com.

## ADR-97 — Assistente com Haiku na produção

**Data:** 19/11/2026. **Estado:** decisão direta de Gabriel no chat, vigente. Revê a restrição da [#151](https://github.com/OGabrielcm/app-agendamentos/pull/151), que limitava o modelo ao staging sintético.

O assistente do MVP usa o Claude Haiku 5.5 também na produção, para a apresentação do trabalho. O modelo só roda fora do staging sintético com `AssistenteAnthropic__Enabled=true`, `AssistenteAnthropic__RealData=true` e `ANTHROPIC_API_KEY` própria da produção, que fica só nas variáveis do Railway. O limite diário fica em 100 pedidos (`AssistenteAnthropic__DailyRequestLimit=100`), e Gabriel define um teto mensal de gasto no console da Anthropic. Sem essas variáveis, o assistente usa o roteador local, sem IA externa. O [aviso de privacidade 1.0](docs/propostas/aviso-privacidade-v1.0-2026-11-10.md) já prevê a Anthropic quando o assistente está ligado. O Gemini gratuito foi descartado porque o Google pode usar as conversas, que contêm nomes de clientes.

## ADR-95 — Revisão sem Codex, por agente revisor independente

**Data:** 10/11/2026. **Estado:** decisão direta de Gabriel no chat, vigente.

O acesso ao Codex expirou e ele sai do fluxo de revisão. Onde AGENTS, protocolos e bilhetes pedem "revisão do Codex", vale agora uma revisão por um agente revisor independente, aberto pelo integrador na própria sessão, que lê o diff completo e o contrato sem receber a conclusão do autor e devolve achados com arquivo, linha, cenário de falha e grau de certeza. Achado confirmado é corrigido na mesma PR antes do merge; achado sem correção fica registrado no bilhete. Os gates de concorrência, criação contextual, autenticação e permissões continuam obrigatórios e passam por essa revisão.

Com essa revisão registrada, a checagem local proporcional da [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge), o SHA esperado e a conferência dos provedores, Claude integra sem esperar janela de outro revisor. Decisão de produto, dependência nova de produção, IA real, custo novo e produção continuam com Gabriel.

## ADR-96 — Ciclo pago pessoal registrado pelo administrador

**Data:** 10/11/2026. **Estado:** vigente; Fase 2 do [plano de lançamento](docs/planejamento/plano-lancamento-2026-11-10.md), que Gabriel mandou seguir em 10/11.

O plano pessoal pago da [ADR-75](#adr-75--planos-mensais-e-contratação-manual) passa a ser ativado pelo administrador global atual, como já acontece com empresas (ADR-70/73): o profissional paga fora do app, o administrador registra o ciclo com a referência do pagamento e pode anulá-lo com motivo. Mesmas garantias do registro de empresa: idempotência por comando, transação serializável, auditoria na mesma transação, fatos somente de inserção e prova de anulação no banco. Contrato: [ciclo pago pessoal](docs/contratos/financeiro/contrato-ciclo-pago-pessoal-2026-11-10.md). Um gateway de pagamento pode substituir o registro manual depois, por decisão própria.

## ADR-98 — Senha escolhida no cadastro e link só confirma o e-mail

**Data:** 24/11/2026. **Estado:** pedido direto de Gabriel no chat, vigente. Altera o fluxo de senha da [proposta de cadastro aberto](docs/propostas/contrato-cadastro-aberto-2026-10-19.md).

**Decisão.** A tela de cadastro pede a senha junto com nome e e-mail, com as regras visíveis e mensagens em português. O servidor guarda só o hash na conta pendente, que continua sem acesso até a confirmação. O link do e-mail confirma o endereço: a pessoa digita a senha que criou, e o servidor confere com o hash sem trocá-lo.

**Por quê.** Facilita a vida de quem se cadastra, e exigir a mesma senha no link impede que alguém cadastre o e-mail de outra pessoa e assuma a conta só por ter visto o link. Novo pedido para a mesma conta pendente troca o hash e invalida os links anteriores, mas só quando um e-mail novo vai sair; pedido barrado pelos limites de envio não derruba o link que a pessoa já tem. A senha é validada e o hash calculado antes de olhar o e-mail, em todos os casos, para que nem a resposta nem o tempo dela revelem se ele já existe. A tela de confirmação mostra de novo o aviso de privacidade e os termos, com aceite explícito.

**Risco aceito.** Quem souber o e-mail de um cadastro pendente pode pedir de novo com outra senha e obrigar o dono a recomeçar, dentro dos limites de envio (3 por hora e 8 por dia por pessoa). Não há tomada de conta. Ligar a senha a cada link, em vez da conta, elimina isso e fica para depois do MVP. Senha errada no link não consome o link nem conta tentativas; o link é secreto e o limite de requisições por IP vale. A restrição `CK_Account_SignupState` deixa de exigir senha vazia na conta pendente; o `Down` da migration limpa esses hashes antes de restaurá-la.

## ADR-99 — Massa de dados da apresentação em conta demo de produção

**Data:** 24/11/2026. **Estado:** pedido direto de Gabriel no chat, vigente até a apresentação de 10/12/2026.

**Decisão.** A apresentação usa atendaly.com com uma conta demo separada, de profissão barbeiro, preenchida pelo comando `seed-presentation-demo`. O comando só escreve na conta indicada por e-mail, que precisa ser comum (sem gestão de contas), ativa, com e-mail confirmado e plano pago vigente liberado com a referência contendo "conta demo" — a marca positiva que impede preencher por engano a conta de um cliente pagante —, e recusa se ela já tiver clientes, serviços ou despesas de outra origem. Clientes e serviços passam pelos serviços normais do app, com auditoria; o histórico passado é inserido como no seed da staging, com retrato financeiro e recebimentos pelos serviços de recebimento. Clientes usam o domínio reservado `.invalid` e telefones `(11) 00000-00NN`, que não existem, então nem e-mail nem o botão de WhatsApp alcançam pessoas reais. Bloqueios entram na conta de ocupação do histórico, e despesas futuras nascem com a data de execução, para poderem ser pagas pelo app. Os identificadores derivam da conta, então rodar de novo só completa o que falta.

**Por quê.** Apresentar no endereço real, com números que contam uma história, sem misturar dados fictícios na conta de administração de Gabriel e sem abrir caminho para escrever em contas de terceiros. A massa some com a exclusão da conta demo.

## ADR-100 — Módulo de empresa desligado no servidor por padrão

**Data:** 30/11/2026. **Estado:** pedido direto de Gabriel no chat, vigente. Complementa a [ADR-79](#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) e é a etapa 1 do [inventário do código congelado](docs/planejamento/inventario-codigo-congelado-2026-11-30.md).

**Decisão.** A ADR-79 congelou empresa só na interface: a API continuava aberta, de modo que qualquer conta habilitada criava empresa com `POST api/v2/empresas`, e dois workers de empresa rodavam sempre. O módulo de empresa passa a ter um interruptor no servidor, `Companies:Enabled` (variável `Companies__Enabled`), **desligado por padrão**. Desligado:
- as rotas HTTP próprias do módulo respondem 404 com `no-store`, no molde do `AccountFeatureGuard`. Valem os prefixos `api/v2/empresas`, `api/v2/convites-empresa`, `api/v2/administracao/empresas`, `api/v2/financeiro/avisos` e `api/v2/financeiro/meus-acordos`;
- `CompanyBookingExceptionExpiryWorker` (expiração das propostas M2) não é registrado.

O `MembershipExitWorker` continua sempre ligado. Ele conclui saídas de vínculo já aprovadas, e é isso que libera de novo a agenda pessoal do profissional: enquanto o vínculo está ativo, o `ContextBookingService` recusa atendimento particular no período contratado com a empresa. Desligá-lo deixaria o autônomo bloqueado no MVP.

**Por quê.** Desligado por padrão, a proteção vale em qualquer ambiente que receba o código, sem depender de configurar o provedor. Os serviços continuam registrados, porque o MVP do autônomo, o seed do staging e os comandos administrativos usam `CompanyService` e `CompanyBookingService` por dentro, e não pelas rotas. Código, schema, regras de disponibilidade e contratos ficam como estão (ADR-79).

**Quem liga.** Os testes de integração, o QA local de interface e a demonstração com empresas ligam o módulo explicitamente. Ligar no staging ou na produção é configuração de provedor e segue os gates de [AGENTS](AGENTS.md).

**Consequências.**
- Propostas M2 pendentes deixam de expirar enquanto o módulo estiver desligado, e voltam a expirar quando ele for ligado. Saídas de vínculo já aprovadas continuam sendo concluídas.
- Rotas compartilhadas fora desses prefixos seguem abertas e ainda alcançam atendimentos de empresa já existentes:
  - recebimentos com `context=Company` em `api/v2/financeiro/recebimentos` e `api/v2/financeiro/atendimentos/{id}/recebimento`;
  - o retrato financeiro em `api/v2/financeiro/atendimentos/{id}/snapshot`;
  - os links do cliente em `api/v2/cliente/...`.

  Elas conferem a autorização de sempre e só servem a dados de empresa que já existam. O tratamento por contexto fica para a etapa 2 do inventário.
- A tela `#/convite-empresa`, alcançável antes do login, passa a receber 404 ao consultar o convite.
- O texto "Abra Empresas → Convites recebidos" do acesso à conta segue como está.
- O destino desses dois pontos aguarda Gabriel, porque mudá-los exige texto novo.
