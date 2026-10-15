# F2 — primeira despesa única do financeiro pessoal

**Versão proposta:** v0.1, 14/10/2026. **Maturidade:** regras de produto aprovadas; contrato técnico em revisão; não implementado. `docs/propostas/preparacao-f1-correcao-devolucao-f2-2026-10-07.md` permanece como proposta histórica; esta versão fecha somente o primeiro recorte descrito abaixo.

## Regra de produto aprovada

A primeira entrega F2 cobre despesa única do financeiro pessoal. O titular do próprio financeiro pessoal registra a despesa e é quem a marca paga. O valor é positivo em BRL/centavos. A data obrigatória é a data da ocorrência, não a do pagamento. Categoria e descrição são obrigatórias; comprovante é opcional. Somente despesas pagas reduzem o realizado, conforme §11.3 das regras.

O lançamento permanece no histórico pessoal do mesmo titular depois de seu vínculo empresarial terminar. Essa continuidade não dá à empresa, ao proprietário, aos colegas ou a outros terceiros acesso ao lançamento. Ela trata da saída do vínculo, não decide prazo de retenção após exclusão de conta ou remoção de dados.

## Contrato técnico mínimo proposto — sujeito a revisão

### Ownership e acesso

Ancorar cada despesa ao titular autenticado, sem aceitar titular/autor escolhido pelo cliente e sem rota empresarial nesta primeira fatia. Consultas e comandos são próprios do titular. Reutilizar o direito atual de criação `canCreateFinancialEntries` e seus benefícios já existentes; não criar preço, provedor, grant ou entitlement novo. A resolução de lançamento próprio após vigência segue as capacidades existentes para resolução/histórico, sem transformar `canReadFinancialHistory` em permissão de criação.

Não adicionar `CompanyId` como direito ou autorização. Uma referência de contexto empresarial não é necessária ao recorte pessoal mínimo; caso filtros/contexto empresarial sejam incluídos numa etapa posterior, sua finalidade e apresentação passam por revisão de privacidade e não concedem acesso à empresa.

### Dados e estados

Modelo técnico sugerido: `PersonalExpense` com `Id`, `PersonalOwnerId`, `AmountCents`, `Currency=BRL`, `OccurrenceDate`, `Category`, `Description`, `Status`, instante/autoria de criação e instante/autoria de pagamento. `AmountCents > 0` é validado na API e no banco. A data de ocorrência é uma data de negócio sem fuso; instante pago é gerado pelo servidor e não a substitui. Categoria e descrição são obrigatórias sem criar taxonomia nova; comprovante pode ficar ausente e não bloqueia.

| Estado técnico sugerido | Efeito |
| --- | --- |
| `Planned` | Registrada, mas não reduz o realizado. |
| `Paid` | Marcada paga explicitamente pelo próprio titular; reduz o realizado uma vez. |

Fluxo API proposto: criar em `Planned` e depois usar comando próprio `Planned → Paid` do mesmo titular. Nomes de rotas, payload e rótulos são decisões contratuais técnicas; não mudar a regra de que só o titular marca paga. Não incluir recorrência, edição corretiva, reversão, exclusão, devolução ou acerto nesta fatia. Esse limite de implementação não fixa uma proibição permanente do produto.

### HTTP, idempotência e auditoria

Rotas particulares sugeridas: `POST /api/v2/particular/despesas`, `GET /api/v2/particular/despesas` e `POST /api/v2/particular/despesas/{id}/marcar-paga`. Criação recebe `commandId`, ocorrência, valor, categoria e descrição; pagamento recebe apenas `commandId`. Não aceitar `PaidAtUtc`, `PaidById`, saldo, outra identidade, moeda livre ou decisão financeira vinda do cliente. Paginação/filtragem seguem contrato financeiro existente; resposta não expõe dados de terceiros.

Aplicar as regras de idempotência já aprovadas: a repetição do mesmo comando/payload retorna o fato persistido; mesma chave com payload divergente é conflito; comandos distintos concorrentes não produzem duas transições/eventos. Gravar fato, comando e auditoria na mesma transação; falha pré-commit desfaz tudo, resultado incerto exige consulta do mesmo comando antes de retry. Campos de origem e valor/data/categoria/descrição são imutáveis nesta primeira fatia; `Paid` exige autor igual ao titular e instante pago do servidor, `Planned` não possui metadados pagos. A migration Down recusa apagar fatos persistidos. Ações sugeridas para revisão da allowlist pessoal: `DespesaPessoal.Criada` e `DespesaPessoal.MarcadaPaga`, com `EmpresaId` nulo e associação comprovável ao titular. Não inserir automaticamente estes eventos na auditoria empresarial ou profissional.

Autorização e auditoria técnica precisam preservar o histórico pessoal depois da saída do vínculo. A criação depende do benefício atual já definido; marcação de uma despesa própria existente é resolução do registro conforme o contrato vigente de planos, não uma nova permissão de criação.

### Privacidade e limites

A coleção nova não passa a fazer parte do inventário F1, que cobre somente `ManualBookingReceipts`, nem da exportação pessoal básica gratuita, que exclui financeiro. O consumidor apropriado de inventário/exportação precisa ser versionado antes de alegar cobertura; nenhuma exportação nova entra nesta fatia.

Este contrato não define exclusão de conta/empresa, prazo jurídico de retenção, remoção ou anonimização de dados reais, custos, preço/provedor, cobrança, saldo/dívida, dashboard/relatórios, arquivo armazenado, IA real, e-mail externo ou QA global. Essas matérias continuam nos contratos próprios.

## Verificação futura da fatia

PostgreSQL sintético deve cobrir valor zero/negativo, data de ocorrência distinta do instante de pagamento, titularidade, criação/pagamento repetidos e concorrentes, idempotência, auditoria atômica, resolução após saída/vigência e ausência de acesso por empresa/colega. UI desktop/celular exercita estados vazio, previsto, pago, erro e permissão; CI se refere ao SHA integrado verificado. Nenhum teste foi executado como parte desta preparação documental.
