# Contrato paralelo — administração e privacidade

Versão 1, 05/10/2026. Maturidade: contrato publicado antes da implementação; prévias readonly implementadas e verificadas em PostgreSQL/UI, revisão independente local aprovada, PR em rascunho. Base comum: `c21acd7ce9ee2aa2532d5130eca4051c0d56641e`, PR #36 integrada com CI pós-merge aprovado. Publicação e schema de produção não verificados. Branch: `feat/cloud-privacidade-2026-10-05`.

Executor principal: GPT-6.1 Sol, reasoning Ultra, selecionado explicitamente no runtime de colaboração; orquestração raiz sem identificador de modelo verificável. Setup onboarding não localizado no filesystem nem nos catálogos; preparação segue README e runtime cloud disponível. Credenciais e runtime bindings não pertencem a este documento.

## Fatia 1 e critérios

Inventário agregado da conta e da empresa antes de qualquer decisão de exclusão ou encerramento definitivo. Reutiliza as entidades persistidas, exportação pessoal schema 2 e auditoria empresarial do proprietário. Nenhuma migration, escrita, auditoria de leitura, aviso persistido ou execução destrutiva faz parte desta prévia. Não substitui fechamento de uma data, transferência de propriedade, auditoria particular/profissional ou exportação empresarial.

- `GET /api/v2/minha-conta/previa-exclusao`: somente a conta autenticada, sem parâmetro de usuário alvo. Conta tem acesso a contagens de seus registros particulares, referências profissionais/autoria próprias e IDs de empresas próprias/vínculos próprios. Não recebe dados ou nomes de clientes de empresas.
- `GET /api/v2/empresas/{companyId}/previa-encerramento-definitivo`: somente o proprietário atual, consultado no banco. Assinatura/piloto inativos não retiram esta consulta. Outro usuário recebe 404; anônimo ou credencial revogada recebe 401.
- Cache HTTP desabilitado. Snapshot PostgreSQL RepeatableRead em transação readonly; credencial e propriedade novamente verificadas antes da entrega com leitura atual. A prévia informa o instante do snapshot e pode ficar desatualizada após entrega; não constitui autorização executável.

## Resposta schema 1

Ambas as rotas retornam `schemaVersion: 1`, `scope: "conta" | "empresa"`, `subjectId`, `generatedAtUtc`, `readonly: true`, `canExecute: false`, `eligibility: "indeterminada"`, `counts`, `blockers`, `dependencies` e `references`.

Cada `counts` contém `category`, `count` (inteiro), `scheduledCount` (inteiro ou null), `purpose` (texto) e `action`. Ações são indicação da decisão ainda necessária: `pendente_politica`, `preservacao_minima_a_definir`, `resolver_antes`, `revogar_na_execucao`; nenhum prazo ou destino destrutivo é presumido. Contagens se sobrepõem onde uma entidade é também referência ou pendência; não devem ser somadas como total de dados.

Categorias da conta: `perfil`, `sessoes`, `links_acesso`, `clientes_particulares`, `servicos_particulares`, `preferencias_particulares`, `reservas_particulares`, `series_particulares`, `propostas_particulares`, `revisoes_particulares`, `comunicacoes_particulares`, `capturas_particulares`, `empresas_proprias`, `vinculos`, `convites_recebidos`, `acordos_vinculo`, `pedidos_saida`, `servicos_profissionais`, `reservas_profissionais`, `propostas_profissionais`, `autoria_clientes_empresa`, `autoria_revisoes_empresa`, `autoria_permissoes_empresa`, `autoria_saidas_empresa`, `referencias_identidade`, `autoria_auditoria_empresa`, `auditoria_conta`. Categorias da empresa: `empresa`, `espacos`, `vinculos`, `permissoes`, `convites`, `acordos_vinculo`, `pedidos_saida`, `clientes`, `servicos`, `reservas`, `series`, `propostas`, `revisoes`, `comunicacoes`, `capturas`, `auditoria`, `autores_referenciados`.

`scheduledCount` representa pendências existentes conforme o estado: reservas ainda `Agendado` mesmo passadas, propostas `Pending` mesmo expiradas ainda não processadas, revisões `Pending`, vínculos não encerrados, sessões/links válidos, fila de comunicação pendente/falha. Nas demais categorias é null. Séries contam `SeriesId` distintos dentro do contexto; não são novas entidades. Acordos contam todos os `ContractedPeriods` do convite/contexto, inclusive pendentes e históricos, sem afirmar vigência. Referências Identity contam linhas de claims, roles, logins e tokens próprios, sem retornar seus valores. Autores empresariais distintos unem proprietário, usuários dos vínculos, concedentes de permissões, profissionais de reservas/propostas (origem e destino), cadastrantes de clientes, autores de revisões/auditoria e decisores de saídas.

Cada `blockers` tem `code`, `message`, `count` (inteiro ou null). Dependências sempre impeditivas: `FINANCEIRO_NAO_INTEGRADO`, `POLITICA_RETENCAO_INDEFINIDA`, `RESOLUCAO_AGENDA_NAO_INTEGRADA`. Pendências conhecidas adicionam `EMPRESAS_PROPRIAS`, `VINCULOS_NAO_ENCERRADOS`, `ATENDIMENTOS_NAO_RESOLVIDOS`, `PROPOSTAS_PENDENTES`, `CONVITES_PENDENTES`, `SAIDAS_PENDENTES` conforme o escopo. Mesmo contagens zero nunca implicam elegibilidade.

Cada `dependencies` tem `code`, `status: "nao_integrada" | "nao_definida"` e `message`. Inclui financeiro/assinatura/ciclo/dívida, resolução de compromissos, retenção e estratégia de backups. Backups externos não são contados pelo banco: não há inventário operacional verificado nem prazo definido.

Cada `references` tem `kind`, `id`, `status` (string ou null). Apenas `empresa_propria` e `vinculo` na conta; na empresa apenas `empresa`. IDs dos vínculos pertencem ao ator autenticado. Limite de 1.000 referências: excesso retorna 413 `PREVIA_LIMITE`, sem documento parcial. Nenhum token, contato, corpo de comunicação ou dados de login é retornado. A API pública não oferece endpoints de apagar, fechar, transferir ou declarar segurança.

## Contratos consumidos e próximos recortes

Após a publicação inicial, fetch/leitura em 05/10/2026 consumiu os contratos abaixo sem modificar suas branches. Consumo documental não significa integração funcional nem dados financeiros verificados.

- Agenda: `feat/cloud-agenda-2026-10-05`, SHA `22b7706180da5d29aedd44ac37c94d22e8e594b5`, [contrato versão 0.1](https://github.com/OGabrielcm/app-agendamentos/blob/22b7706180da5d29aedd44ac37c94d22e8e594b5/docs/contrato-paralelo-agenda-2026-10-05.md), implementável G2.2 readonly; confirmação persistente e resolução/encerramento ainda pendentes. Preserve clientes/snapshots/reservas/propostas/comunicações e não considere `Agendado` passado resolvido.
- Financeiro: `feat/cloud-financeiro-2026-10-05`, SHA `387753372407e3751c33d659c81c7c55bcbbd6cc`, [contrato versão 0.1](https://github.com/OGabrielcm/app-agendamentos/blob/387753372407e3751c33d659c81c7c55bcbbd6cc/docs/contrato-paralelo-financeiro-planos-2026-10-05.md), proposta de integração/interfaces em implementação, sem QA/cobrança/inventário completo. `debtState: Unknown` mantém impedimento; piloto e booleanos legados não comprovam pagamento. Exportação gratuita schema 2 permanece independente de benefício pago.

Ausência de integração financeira não é evidência de ausência de dívida. Novas fontes persistidas na frente financeira precisam de composição do inventário antes de execução ou exportação empresarial completa.

Financeiro deverá fornecer inventário por contexto, assinatura/ciclo/dívida/renovação, incluindo pendências de assinaturas encerradas. Agenda deverá fornecer resolução explícita de todos os compromissos, invalidação de propostas e encerramento de vínculos. Não acrescentar acesso ao contexto empresarial completo para preservar histórico financeiro próprio.

Sequência preservada: V1 residual auditoria particular/profissional e exportação empresarial; V2 proposta/aceite de propriedade por sete dias com propriedade exclusiva e revalidação transacional, bloqueada por dívida vencida e com renovação dependente de P3; V4 política por finalidade, acesso, prazo, ação e backups; V3 execução distinta de encerramento empresarial e exclusão/anonimização da conta somente em QA sintético após política/estratégia. Dados particulares e meio de pagamento nunca acompanham transferência.

## Validação e composição

Aceite desta fatia exige PostgreSQL real com massa sintética, inventário antes/depois idêntico sem writes, isolamento de contas/empresas, proprietário atual, credenciais revogadas durante leitura, alteração concorrente com snapshot coerente, e jornada UI real com erros/permissões. Testes não comprovam pagamento nem resolução/destruição. Revisão independente antes de finalizar PR. Gates e SHA testado serão registrados em documento de entrega.

Conexões compartilhadas mínimas implementadas: registro DI e cache HTTP restrito às duas rotas em `Program.cs`, render em `MyAccountPage.tsx` e `CompanyWorkspaceSettings.tsx`, documentação central/vault. Entram em commit separado para composição. Sem alteração de DbContext, snapshot ou migrations; não tocar branches alheias.
