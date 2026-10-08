# Contrato G3 — catálogo histórico e snapshots — 05/10/2026

Versão **0.2**. Maturidade: **implementado e verificado localmente; integração/CI remoto separados**. Contrato v0.1 anterior ao código publicado em `4695183cff6de8bba0c1cd6c9aa9c6f9933886d7`. Branch `feat/cloud-agenda-g3-catalog-2026-10-05`, base `3278a454ea9ff4697d19d16b86faa011a02bb3a9`. Contratos consumidos da main: [serviços contextuais](sdd-v2-servicos-contextuais.md), [propostas](sdd-v2-propostas-atendimento.md), [transferência](sdd-v2-transferencia-atendimento.md), [regras §7](../../produto/regras-negocio-v2.md) e [checkpoint/protocolo](../../planejamento/checkpoint-orquestracao-2026-10-05.md). Configuração selecionada GPT-6.1 Sol/Ultra; identidade efetiva do runtime não exposta independentemente.

As PRs #39 e #40 estão integradas nesta base. A #41 não faz parte da base local: seu parser P2 corrigido/revisado em `27b8c7c4735e9793ea4af4b7bcd950400b7e135b` não é consumido nem reaplicado. Nova consulta confirmou sua integração pelo orquestrador em `367c9fafa3d1ed6c5e8d3ab92e798e2451544783`, após verify/frontend aprovados; esta branch permanece preservada sem merge/rebase. A #42 financeira mantém MERGE HOLD no checkpoint e não é dependência desta fatia. Nenhum merge/CI comprova publicação ou schema de produção.

## Lacuna e correção fechada

No catálogo `PorProfissional`, um serviço guarda o profissional proprietário mesmo após saída do vínculo. Um novo convite aceito pode reativar o mesmo vínculo como `Atendente`, com delegações antigas removidas. O código atual de atualização, lista e detalhe ainda considera `ProfessionalOwnerId == actor` suficiente para editar esse serviço. Isso concede ao atendente sem `CatalogoGerir` edição que o contrato limita ao profissional ativo.

A permissão calculada e a autorização de atualização devem exigir uma destas condições atuais: proprietário da empresa; concessão vigente de `CatalogoGerir`; ou catálogo `PorProfissional`, serviço pertencente ao ator e vínculo atual como profissional ativo. Proprietário particular continua administrando seu catálogo. Não mudar grants, papéis, vínculos ou regras do convite no código de produção; não inferir permissão atual pela associação histórica. Atendente autorizado continua consultando serviços históricos e reservas conforme as regras existentes.

Reproduzir no baseline com HTTP/PostgreSQL reais antes da correção: serviço próprio de profissional, saída/vínculo encerrado e novo convite aceito como atendente; lista/detalhe e tentativa de atualizar o serviço histórico. Registrar o comportamento anterior. Depois, `canEdit:false` e atualização 404 sem alteração de catálogo, reserva, proposta, link, aviso ou auditoria de atualização. Concessão explícita de `CatalogoGerir` permite editar; revogação impede novamente. Profissional ativo continua editando o próprio serviço, sem editar o de colega.

Implementação de produção restrita a `Contexts/ContextServiceService.cs`, reutilizando a elegibilidade atual de criação de serviços para os dados calculados de edição. Não adicionar endpoint, tabela, migration, dependência, comentário de código ou refatoração geral.

## Lifecycle já aprovado, preservado e comprovado

Cada reserva conserva nome, preço e duração combinados na marcação. Mudanças de catálogo afetam reservas novas. Inativação impede marcações novas e não muda snapshots, estados terminais ou histórico. Uma proposta de horário para o mesmo profissional usa duração/snapshots da reserva, inclusive quando o catálogo muda ou fica inativo; criar proposta mantém o original e somente aceite individual revalidado altera o horário. A rota direta de remarcação permanece 409 `PROPOSTA_OBRIGATORIA`.

Matriz HTTP/PostgreSQL: particular, empresa centralizada e `PorProfissional`; mudança/inativação antes da proposta e entre proposta/aceite; reserva nova com valores atualizados quando serviço ativo; recusa de nova reserva quando inativo; mesmo ID/série/snapshots preservados após aceite; terminal/histórico, link e avisos locais com nome combinado. Sem e-mail externo ou pagamento processado.

Transferência a outro profissional continua exigindo serviço ativo centralizado compatível. Inativação entre proposta e aceite rejeita sem consumir proposta, alterar original ou criar confirmação. Catálogo `PorProfissional` continua recusando transferência entre profissionais; escolher novo serviço/preço ou migração de modo ficam para contrato próprio. Nenhuma transição nova é deduzida desta matriz.

## Verificação e composição

- Baseline executado pelo Dev #01 nesta fatia: restore congelado, build Release zero avisos/erros, frontend build/Prettier e 29 PostgreSQL de serviços/reservas/propostas aprovados. QA próprio em `work/ui-qa-g3-catalog-20261005/`, com API e PostgreSQL reais, IA desligada. A revisão e a verificação de composição pelo orquestrador externo são evidências separadas.
- Regressões proporcionais de autorização/lifecycle em arquivo próprio de integração, com helpers pequenos e fixtures sintéticos duráveis; invariantes conferidos por nova leitura e ausência de efeitos na recusa.
- Duas jornadas reais Chromium, desktop/celular, combinando catálogo particular e empresarial nos fluxos existentes; sem interceptação de respostas, sem retries e sem transformar mock em comprovação. Combos por papel/nome acessível.
- Gates e revisão independente proporcionais pelo coordenador antes da PR. Documentação/vault distinguem baseline, candidato local, integrado e publicado; SHA final/CI não são presumidos.

Arquivos compartilhados: somente documentação central afetada, a cargo do coordenador. Sem AppDbContext, Program/DI, snapshot, migration, navegação ou CSS. Correção de elegibilidade e prova de snapshots podem ser commits lógicos separados; código/testes/contrato pertencem a este checkout, sem tocar branches anteriores. Autorizado commit em inglês, push/PR própria; merge fica com o orquestrador, sem publicação, migrations de produção, custo ou alterações de credenciais/dados reais.

## Resultado verificado

Fonte `7ba4f1c1c031bd058b5273d35674191f0ebca441`: reprodução baseline 200 indevido, correção atual e 6 autorizações/9 lifecycle PostgreSQL aprovados. Gates finais: 371 PostgreSQL (10 novos incluídos), 30 unitários, oito Node, duas jornadas Chromium reais desktop/celular, backup/restauração, Release/format/EF sem drift/publish local e revisão independente aprovados. Zero ignorados/retries nos conjuntos declarados. Nenhum defeito de snapshots foi encontrado; a matriz comprova comportamento existente. [Comandos, artefatos, reparos de testes, SHAs e limites](../../evidencias/entrega-agenda-g3-catalogo-2026-10-05.md).
