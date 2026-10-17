# A2 — registro administrativo de ciclo pago empresarial

**Versão:** v0.1, 15/10/2026. **Estado:** autoridade de produto aprovada por Gabriel; desenho técnico proposto para revisão antes da implementação. Nenhuma escrita, migration ou publicação implementada por este documento.

Fontes: [contrato financeiro](contrato-paralelo-financeiro-planos-2026-10-05.md), [regras aprovadas](../../produto/regras-negocio-v2.md), [SubscriptionPaidCycle](../../../backend/Agendamentos.Api/Features/Financeiro/SubscriptionPaidCycle.cs), [PlanEntitlementService](../../../backend/Agendamentos.Api/Features/Financeiro/PlanEntitlementService.cs) e [coordenação de 15/10](../../planejamento/coordenacao-codex-claude-2026-10-15.md). Decisão nova: **somente administrador global com `CanManageUsers` pode registrar pagamento aprovado e liberar ciclo/plano empresarial**. Propriedade da empresa e funções financeiras delegadas não concedem esse poder.

## 1. Escopo e limites

Registrar um pagamento já aprovado administrativamente como novo `SubscriptionPaidCycle` empresarial. O fato usa `Origin=ApprovedPayment`, `PersonalOwnerId=null`, `CompanyId` explícito, capacidade existente 5/10/20 e período UTC semiaberto `[StartsAtUtc, EndsAtUtc)`. A escrita não recebe origem, titular pessoal ou flags de autorização do cliente.

Não cobrar, aprovar transação bancária, integrar gateway, emitir fatura, alterar dívida, transferir propriedade, encerrar piloto, alterar ciclo existente, conceder capacidade diferente ou presumir duração/preço comercial. O administrador informa período/capacidade do pagamento aprovado; nenhum padrão fictício de mensalidade. `DebtState=Unknown` permanece. O benefício pessoal do proprietário e os direitos empresariais continuam calculados pelo serviço vigente.

## 2. Proposta de API e autoridade

Novo controlador administrativo, `[Authorize(Policy="AccountManager")]`, sob `api/v2/administracao/empresas/{companyId:guid}/ciclos-pagos`; todas as respostas `Cache-Control: no-store`.

- `POST`: entrada estrita com `CommandId`, `StartsAtUtc`, `EndsAtUtc`, `SpaceLimit`, `EvidenceReference`; DTO de saída estreito com ID, contexto, datas, capacidade e origem, sem referência de evidência.
- `GET /comandos/{commandId}`: reconciliação somente do comando do administrador autenticado, devolvendo `Applied` com ID do ciclo ou `NotFound`.
- Negar proprietário, profissional, grants financeiros e administrador revogado no servidor; credencial e `CanManageUsers` atuais são reconsultados dentro da transação e antes da resposta/replay. O claim isolado não basta. Autoridade atual é verificada antes de buscar empresa ou comando, impedindo enumeração por não administrador; credencial inválida/revogada recebe 401, credencial válida sem autoridade recebe 403, inclusive em replay/consulta de comando.
- Entrada ausente, desconhecida, `Guid.Empty`, período vazio/invertido, data sem UTC ou capacidade fora de 5/10/20: 400. Empresa inexistente: 404 para administrador autorizado. Sobreposição/evidência/comando divergente: 409 com códigos nominais definidos no contrato técnico final. Sem autorização: 403; sem credencial válida: 401.

`EvidenceReference` é identificador administrativo opaco, limitado a 150 caracteres, sem espaço periférico e não vazio. Não incluir comprovante, URL individual, contato, token, dado bancário ou texto livre de pagamento. Não projetá-lo em auditoria/listagens genéricas nem registrar payload em logs.

## 3. Transação, fatos e idempotência

Uma transação PostgreSQL serializável deve revalidar credencial/autoridade, empresa e período; registrar ciclo, comando e evento administrativo atomicamente. Reusar a GiST existente de não sobreposição, a unicidade `(Origin, EvidenceReference)` e as FKs contextuais, sem substituir o banco por prévia/UI.

Comando append-only próprio com chave `(ActorId, CommandId)`, hash canônico dos campos explícitos e referência ao ciclo. Mesmo ator/chave/hash reexibe o resultado após autorização atual; hash diferente recusa sem gravação. Não usar só EvidenceReference como chave de replay nem reutilizar fatos financeiros F1/F2. Valor persistido de microssegundo é recarregado antes da resposta; datas/hash têm canonicalização especificada antes da implementação.

Erro concorrente percorre a cadeia completa de exceções do provider; rollback/reconciliação em contexto novo antes da resposta. Conexão perdida/commit incerto mantém comando e payload no cliente até reconciliação explícita, sem retry automático. Nenhuma operação altera ou apaga ciclo anterior. Uma migration aditiva deve proteger UPDATE/DELETE tanto de SubscriptionPaidCycles quanto da nova tabela de comandos por SQL; a proteção EF atual dos ciclos não basta. Down recusa remover proteção/objetos quando houver fatos; não editar migrations já integradas. Somente banco sintético durante desenvolvimento.

Evento proposto `AssinaturaEmpresa.CicloPagoRegistrado`, `EmpresaId=CompanyId`, `ResourceId=cycle.Id`, `ActorId` administrador, `Reason=null`, instante igual ao registro persistido. Inclusão em auditoria profissional/pessoal ou exportações exige contrato consumidor próprio; não ampliar allowlists. CompanyAuditService atualmente não tem allowlist e exporia o nome do administrador: excluir nominalmente esta ação antes de ordenar/paginar/projetar até contrato consumidor específico aprovar sua inclusão. Preservar o ator real no comando/evento administrativo; não substituir por sistema para ocultar autoria. A tela administrativa existente é a superfície a estender, sem reimplementar `CanManageUsers`.

## 4. Gate antes da implementação

**Esta v0.1 não libera implementação.** Claude apresenta no corpo da PR o desenho final de DTOs/códigos, command hash, schema/constraints, evento e superfície administrativa; Codex revisa e aprova este contrato. Autoridade está decidida. Antes de liberar escrita A2, fechar como serão tratados registros errados, upgrade/downgrade durante ciclo vigente, retroatividade e limites de intervalo. As regras aprovadas de upgrade não são revogadas: este mecanismo inicial não as implementa e a GiST atual impede ciclos sobrepostos. Não inventar compensação, encurtamento de ciclo ou SQL manual de produção como solução; decisão indispensável é apresentada no recorte final. Não implementar A2 por inferência desta proposta.

Testar PostgreSQL real: duas escritas concorrentes/sobreposição, evidência duplicada, replay/divergência, perda de autorização, imutabilidade SQL, rollback atômico/commit incerto e isolamento entre empresas. Verificar limites de intervalo, fim do ciclo, redução de capacidade sem seleção suficiente, benefício do proprietário e ausência de mudança em dívida/piloto. Jornada real administrativa desktop/celular com contas e dados sintéticos; baseline, revisão de código/segurança e CI da fonte composta são obrigatórios.

## 5. Produção e parada

Contrato/aprovação/CI não autorizam registro em produção, migration/startup manual, credenciais, custos, dados reais ou publicação. CD automático aguarda a parada obrigatória. Parar antes de IA real, e-mail externo e QA global.
