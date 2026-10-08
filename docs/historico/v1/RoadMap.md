Fonte histórica: [a92f7ff / RoadMap.md](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/RoadMap.md). Texto/evidências pertencem ao contexto de origem; produto e procedimentos atuais estão no [índice](../../README.md). Os endereços locais foram reconciliados sem renovar o aceite da origem.

# RoadMap — entregas para concluir o MVP

> Este roteiro de sete fases está concluído e fica como histórico do MVP. A evolução aprovada segue o [plano de implementação v2](../transicao-v1-v2/plano-implementacao-v2.md).

Planejado em 2026-09-05; encerrado em 2026-09-08. Planejamento por resultado, independente de responsáveis. Objetivo: atendente administra cadastros/agenda; prestador lê sua própria agenda; reservas permanecem consistentes sob concorrência real. Fonte técnica: [SDD](SDD.md); aceite: [matriz](criterios-aceite.md).

O [roteiro anterior](RoadMap-historico-2026-09-01.md) foi preservado. Seus números de Etapa 0–13 continuam úteis para localizar referências antigas, mas a sequência vigente é esta. A fase 2 foi autorizada por Gabriel em 2026-09-08; sua base executável foi concluída e verificada localmente. A fase 3 também foi autorizada, concluída e verificada localmente; a fase 4 foi autorizada e concluída, e Gabriel autorizou concluir todas as fases 5–7 e enviar a entrega ao remoto, substituindo as pausas entre etapas. Estado e evidências em PROGRESS.md.

**Entrega final:** as sete fases abaixo foram concluídas. Resultados e limites em [entrega-final.md](entrega-final.md). As descrições de saída preservam o plano aprovado, não indicam pendências atuais.

## Fase 1 — Contratos fechados

**Entregar:** requisitos reconciliados, decisões aprovadas em ADR, modelo/validações, consulta por prestador, matriz de permissões, transações, status, contratos HTTP e critérios de aceite. Corrigir referências que confundem planejamento e implementação.

**Saída:** cinco decisões de produto registradas; nenhuma regra essencial depende de atribuir uma tarefa a uma pessoa. Escolha de frontend e configurações de instalação continuam nas fases apropriadas. Apresentar revisão documental a Gabriel antes da implementação.

## Fase 2 — Base executável (antigas Etapas 0–1)

**Depende:** fase 1 e autorização para implementação.

**Entregar:**
- Monorepo com `/backend`; frontend será criado na fase 5. Solution .NET 10 com API e projetos de testes unitários/integração.
- Fixar versões compatíveis do SDK/EF/Npgsql/PostgreSQL. Docker Compose local; ambiente de teste com PostgreSQL real e suporte a btree_gist.
- `.env.example` sem segredos: conexão, JWT (chave/emissor/audiência), fuso da unidade. Documentar quais são obrigatórios e como fornecê-los.
- Entidades e DbContext conforme SDD §4, inclusive Ativo em clientes/serviços, usuário Identity, enums, CHECKs, FKs restritivas e chave serviço/dia.
- Primeira migration de schema básico; exclusões de overlap entram na fase 4 antes de aceitar reservas.
- CI com build/testes e README reproduzível. Não considerar comando sem testes descobertos como cobertura da aplicação.

**Saída:** ambiente novo inicia seguindo README; schema é aplicado e os testes de infraestrutura efetivamente executam. Provisionamento de hospedagem foi movido para a fase 7; não é pré-requisito para desenvolver localmente.

## Fase 3 — Acesso e cadastros (antigas Etapas 2–3)

**Depende:** fase 2.

**Entregar:**
- Identity, login/JWT e autorização por papel/vínculo conforme docs/api.md.
- Procedimento administrativo de contas, sem cadastro público/senha padrão; preencher docs/auth.md com comandos e resultados reais.
- CRUD de prestador, cliente, serviço e disponibilidade. Definir um padrão de Controller/Service/Repository e reutilizá-lo.
- Validações de campos, histórico, inativação e alteração de serviços; estrutura transacional conforme SDD §6.4. Cancelamento em cascata integrado com o núcleo na fase 4.
- Testes AC01–AC08 proporcionais às funcionalidades disponíveis; testes com reservas são concluídos junto ao núcleo, sem declarar a regra comprovada antes disso.

**Saída:** API autenticada permite operações válidas, rejeita permissões indevidas e não apaga históricos. Regras que dependem de reservas são verificadas na fase 4.

## Fase 4 — Núcleo de agendamento (antigas Etapas 4–6)

**Depende:** fase 3.

**Entregar, nesta ordem:**
1. Cálculo `CalcularHorariosDisponiveis(servicoId, data, prestadorId?, reagendamentoDe?)`, relógio/fuso da unidade e validações temporais.
2. Migration das duas exclusões de intervalo e teste SQL direto contra PostgreSQL real (antes do caminho de criação).
3. Criação e consulta de agenda; tratamento de conflito 409 e protocolo Serializable com repetição completa.
4. Cancelamento, reagendamento atômico e conclusão manual após o término.
5. Cascata da disponibilidade e validação de disputas com cadastros/configurações.

**Saída:** login → cadastros mínimos → horários → criar → rejeitar conflito → cancelar → liberar horário funciona pela API. AC09–AC25 passam, juntamente com as regras de cadastros agora exercitadas com reservas. Nenhuma UI/deploy substitui essa prova.

## Fase 5 — Interface funcional (antigas Etapas 8–11)

**Depende:** contratos da fase 1 para design; fases 3–4 para integração real.

**Entregar:** escolher framework e armazenamento de JWT antes de codificar UI; registrar justificativa técnica no SDD/ADR. Protótipo e identidade visual em DESIGN.md. A escolha visual pode avançar enquanto o backend é construído.

Login, cadastros ativos/inativos, agenda diária, minha agenda somente leitura, criação, cancelamento, reagendamento, conclusão e lista de cancelamentos por disponibilidade. Ordem de criação: cliente → serviço → prestador quando exigido → data → horário → confirmação. Tratar carregamento, vazio, validação, expiração e recarregamento após conflito.

**Saída:** AC26 funciona pela interface conectada à API real; controles respeitam permissões e estado, sem depender deles para proteger o servidor.

## Fase 6 — Validação integrada (antiga Etapa 7 + revisão antes do deploy)

**Depende:** fase 5. Testes de cada comportamento já acompanham as fases anteriores.

**Entregar:** executar a matriz AC01–AC26 no conjunto final, com evidências; revisar segurança, concorrência, rollback, erros e funcionamento em diferentes tamanhos de tela. Resolver bloqueadores. Conferir CORS, segredos e logs antes de publicar.

**Saída:** matriz com resultados reais, nenhum bloqueador conhecido e CI passando. Marcar lacunas, nunca transformar teste não executado em aprovado.

## Fase 7 — Publicação e entrega (antigas Etapas 12–13)

**Depende:** fase 6 e autorização para publicar/criar recursos externos.

**Entregar:** Railway para API/PostgreSQL e Vercel para frontend conforme decisões existentes; confirmar compatibilidade da implantação escolhida. Configurar fuso, HTTPS, domínios, CORS e segredos. Aplicar migrations, confirmar btree_gist/exclusões, provisionar contas e executar smoke test. Documentar logs, backup/recuperação e procedimento de atualização/retorno de versão compatível com o banco.

**Saída:** AC27 comprovado e smoke test publicado aprovado; README e docs/smoke-test.md explicam setup, testes, operação e recuperação. O projeto está pronto para a demonstração do objetivo técnico.

## Critério global de conclusão

Fluxo completo pela UI; prestador restrito à própria agenda; duas reservas conflitantes nunca persistem simultaneamente; cancelamento, reagendamento e mudanças de configuração mantêm integridade; testes passam; ambiente publicado é reproduzível e tem instruções de operação. Não incluir pagamentos, autoatendimento, notificações automáticas ou outras expansões do MVP nesta entrega.


## Rodada de evolução E1–E5

Autorizada após a entrega do MVP. Plano em [plano-evolucao.md](plano-evolucao.md). IA local real primeiro, sem consumo pago, conforme ajuste de Gabriel. A inferência remota fica para evolução posterior. Estado executado em PROGRESS.md.
