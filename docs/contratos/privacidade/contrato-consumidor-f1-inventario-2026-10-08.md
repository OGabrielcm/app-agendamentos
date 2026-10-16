# Contrato consumidor F1 — composição nos inventários de privacidade

Versão 1, 08/10/2026. Maturidade: contrato consumidor publicado antes da implementação; revisão independente do contrato aprovada; implementação parcial em revisão na PR #59. O contrato foi revisto contra `origin/main` `1de69afdc54674824ec46502759270a3a6813620`; a aprovação contratual precede os commits de aplicação. Base documental inicial: `b61e147241795fabebc3a62e5cfb6d7632cb4a73`. A coleção F1 foi integrada pela PR #50 (`3007222d32818d74f6fde9dac500005ead930465`); a revisão e CI final registradas para a PR são `37634103231`, aprovadas. Isso comprova código e CI na fonte identificada, não migration ou schema em produção.

Fontes lidas nesta base: [contrato F1 v1.2](../financeiro/contrato-f1-recebimento-manual-2026-10-07.md), [inventário da coleção F1](../financeiro/inventario-f1-recebimentos-manuais-2026-10-07.md), [contrato de prévias de privacidade v1](contrato-paralelo-privacidade-2026-10-05.md), [exportação empresarial operacional](contrato-exportacao-empresarial-operacional-2026-10-05.md), [auditoria profissional v1](../auditoria/contrato-auditoria-profissional-2026-10-07.md) e [protocolo de revisão cloud](../../planejamento/protocolo-revisao-cloud-2026-10-05.md).

## Objetivo e limite

Acrescentar às duas prévias existentes uma contagem agregada dos fatos reais de `ManualBookingReceipts`. A única categoria nova no schema 1 é `recebimentos_manuais_f1`, com `count` e `scheduledCount: null`, finalidade e ação `preservacao_minima_a_definir`. Cada linha persistida da coleção conta uma vez. Não agrupar por modalidade, pessoa, valor, moeda, estado financeiro, atendimento, período ou resultado.

A contagem não altera `readonly: true`, `canExecute: false` ou `eligibility: "indeterminada"`. Não decide transferência, exportação, exclusão, encerramento, retenção ou direito de consulta após saída. A presença ou ausência de recebimento não calcula saldo nem demonstra dívida zero. `Unknown` permanece desconhecido.

## Predicados de associação

`GET /api/v2/minha-conta/previa-exclusao` não recebe identificador de conta alvo. Para a conta já autenticada, conta linhas distintas da coleção cuja associação persistida aponta para o ator por qualquer um dos campos abaixo:

```sql
SELECT count(*)
FROM "ManualBookingReceipts" AS r
WHERE r."ActorId" = :actor_id
   OR r."ReceiverUserId" = :actor_id
   OR r."FinancialOwnerUserId" = :actor_id
   OR r."OriginalProfessionalId" = :actor_id
   OR r."PersonalOwnerId" = :actor_id;
```

Os campos representam FKs para autoria/recebedor, titular financeiro, profissional original e titular particular conforme os fatos imutáveis F1. `ReceiverUserId = ActorId` é imposto por `CHECK`; a consulta usa `ActorId` uma vez e não duplica uma linha no `count(*)`. Essa contagem inventaria referências à conta, não declara que cada linha é propriedade financeira pessoal, acesso empresarial atual ou pessoa afetada por ação profissional. Em particular, o `ActorId` de `CompanyCash` só identifica quem declarou o recebimento; não prova titularidade individual do caixa. A finalidade não é auditoria profissional.

`GET /api/v2/empresas/{companyId}/previa-encerramento-definitivo` conta apenas linhas cuja origem F1 registrada é exatamente a empresa consultada:

```sql
SELECT count(*)
FROM "ManualBookingReceipts" AS r
WHERE r."CompanyId" = :company_id;
```

Esse predicado inclui fatos F1 com origem empresarial, inclusive recebimento direto por profissional. Não amplia a consulta por `ActorId`, vínculo histórico, recebedor, atendimento atual ou empresa relacionada. A autorização da rota continua exigindo que a credencial válida seja do proprietário **atual**, confirmado no banco; vínculo/grant, propriedade passada, papel atual de membro ou assinatura não substituem essa autorização. A regra de prévia permanece disponível ao proprietário atual mesmo com piloto/assinatura inativos.

As duas contagens usam `COUNT` da própria coleção e nenhum `JOIN` a nomes de pessoas, clientes, serviço, atendimento, snapshot financeiro ou termos. Restrição de FK e consistência da origem são propriedades do produtor/schema F1 já integrado; o consumidor não cria reparo, interpolação nem backfill.

## Resposta, autorização e leitura

O campo novo preserva o envelope schema 1 e não devolve IDs ou linhas. `scheduledCount` é `null`: o contrato F1 não define estado pendente de confirmação persistida. A finalidade informa referência a fatos de recebimento manual F1; a ação indica preservação mínima ainda sem política. Contagens podem se sobrepor às categorias de auditoria e de referências já existentes e nunca formam um total de registros.

O bloqueador financeiro continua ativo. Seu significado é que inventário financeiro completo, dívida, assinatura, ciclo, renovação e consequências não estão integrados; a presença da contagem F1 não reduz esse impedimento. A dependência geral de `financeiro` continua não integrada por completo. O texto exibido deve dizer expressamente que F1 é uma coleção parcial, contabilizada sem avaliar saldo. Nenhum valor monetário ou atributo de dívida entra no novo DTO.

As rotas continuam autenticadas e vinculadas à credencial própria. Conta usa apenas a identidade autenticada, com revalidação de conta, stamp, sessão/token e credenciais válidos. Empresa revalida proprietário atual antes de devolver o resultado. Falha de autorização mantém os resultados atuais (401 para credencial inválida/revogada; 404 para não proprietário), sempre sem cache. Excesso de referências permanece 413 sem resposta parcial.

Consulta PostgreSQL em `RepeatableRead`, `SET TRANSACTION READ ONLY` e projeção de contagem; revalidação final usa contexto/transação readonly atual. `Cache-Control: no-store` e `Pragma: no-cache` são mantidos inclusive em erros anteriores ao MVC. Nenhum `SaveChanges`, INSERT/UPDATE/DELETE, migration, evento de leitura, aviso, envio externo ou chamada de serviço é permitido.

## Auditoria, exportação e decisões separadas

A linha F1 continua excluída da exportação empresarial operacional e da exportação pessoal existentes até contrato consumidor próprio. O evento `RecebimentoManual.Confirmado` permanece sujeito aos escopos que já o consomem. Esta contagem não cria evento, classe, rota nem acesso para auditoria profissional; `ActorId` ou `ResourceId` isolados não comprovam associação temporal a pessoa afetada e raiz do acordo.

M2 somente oferece opções/prévia sem evento persistido; não inferir unificação ou acordo a partir dessa consulta. Propostas, transferências, rejeições, nova raiz após saída/reentrada e eventos financeiros futuros exigem matriz causal própria com ação, recurso/contexto, pessoa afetada, raiz no instante, produtor/consumidor e unidade atômica. Nenhuma classe adicional da auditoria profissional passa a ser elegível nesta versão.

Inventário e contagem não decidem retenção por finalidade, acesso pós-saída, resolução da agenda, backup/restauração, transferência ou destruição. A política, os limites de preservação e as transições M4 continuam pendentes; não executar mudanças destrutivas.

## Aceite e testes da implementação consumidora

- PostgreSQL real e dados sintéticos próprios comprovam que a conta inclui linhas associadas por cada predicado permitido, conta cada linha uma só vez e exclui linhas totalmente alheias.
- Duas empresas comprovam isolamento exato por `CompanyId`; profissional, recebedor e autor compartilhados não atravessam o predicado empresarial.
- Proprietário atual consulta; não proprietário e credencial revogada durante a leitura recebem a recusa existente, com `no-store` em sucesso e erros.
- Uma gravação concorrente sintética durante snapshot não produz contagem misturada; a resposta representa um snapshot consistente.
- Inventário/tabelas antes e depois da chamada e SQL de execução comprovam ausência de escrita.
- Chromium real valida os dois contadores agregados, estado de erro/permissão e que a interface não apresenta detalhes F1.
- Testes existentes de notificações, exportações, auditorias e inventário continuam aprovados sem relaxar asserts ou ocultar flakiness.

Esta proposta autoriza somente a composição readonly especificada após revisão do contrato. Não autoriza alteração de schema, produtores F1, permissões, dependências de produção, custos, ambiente de produção ou manipulação de dados reais. IA real, e-mail externo e QA global ficam para o fechamento coordenado.
