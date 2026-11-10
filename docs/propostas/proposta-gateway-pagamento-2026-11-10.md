# Proposta: gateway de pagamento para o plano pessoal (D3)

**Data:** 10/11/2026. **Estado:** proposta para decisão de Gabriel. Não é regra aprovada, não cria dependência, conta, custo ou chave. Item D3 do [plano de lançamento](../planejamento/plano-lancamento-2026-11-10.md); preço e vigência seguem a [ADR-75](../../ADR.md#adr-75--planos-mensais-e-contratação-manual).

## Resumo

- **Não existe gateway "grátis" de verdade.** Quase nenhum cobra mensalidade, mas todos cobram por pagamento recebido. Numa assinatura de R$ 50,00, o custo vai de **R$ 0,00 a R$ 0,60 no Pix** e de **R$ 2,00 a R$ 2,50 no cartão**.
- **O sandbox (ambiente de testes) de todos é gratuito.** Para um projeto de faculdade, dá para demonstrar o fluxo completo (cobrança → pagamento simulado → webhook → plano liberado) sem dinheiro real, sem CNPJ e sem custo.
- **Pix Automático exige CNPJ.** Pelo regulamento do Banco Central, só recebedor pessoa jurídica com CNPJ ativo pode oferecê-lo. Com CPF, a recorrência por Pix tem que ser **uma cobrança Pix nova a cada mês**, o que se encaixa bem na vigência de um mês de calendário da ADR-75.
- **Recomendação para o MVP:** **Asaas** (integração mais simples e sandbox com simulação de pagamento) ou **Mercado Pago** (Pix mais barato e webhook assinado com HMAC). Detalhes em [Recomendação](#recomendação).

## Decisão pendente: CPF ou CNPJ

Gabriel respondeu em 10/11/2026 que o Atendaly é um projeto de faculdade e que ainda não sabe se vai seguir com ele. Por isso a proposta separa duas etapas:

1. **Agora:** integração só em sandbox, sem receber dinheiro. Não exige decidir CPF ou CNPJ.
2. **Se for cobrar de verdade:** decidir entre CPF e MEI. Com CPF, os candidatos são Asaas, Mercado Pago e InfinitePay. Com MEI, entram também Pix Automático (Efí, Iugu, Asaas), Pagar.me e a recorrência via API do PagBank. Receber de clientes no CPF também tem implicação fiscal (carnê-leão), fora do escopo desta proposta.

## Como a pesquisa foi feita e qual a confiança

A rede desta sessão bloqueia os sites dos gateways (o proxy devolve 403), então nenhuma página foi aberta diretamente. Os números vêm de buscas restritas aos **domínios oficiais** de cada empresa (páginas de preço, documentação e blog do próprio gateway). Quando duas páginas oficiais divergem, a tabela mostra a faixa ou a mais recente e marca com ⚠. **Antes de qualquer contratação, confirme a taxa no painel da conta**: todos os gateways dizem que a taxa contratada pode diferir da página pública.

## Tabela comparativa

Taxas por pagamento recebido, sem antecipação e sem promoção de entrada. "—" = não oferecido; "?" = não confirmado em fonte oficial.

| Gateway | Pix | Boleto | Cartão à vista | Mensalidade | CPF? | Recebimento | Recorrência | Webhook (autenticação) | API / sandbox / SDK .NET |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| **Mercado Pago** | 0,99% (checkout online) | R$ 3,49 | 4,99% na hora · 4,49% em 14 dias · 3,99% em 30 dias | não | sim ⚠ | Pix na hora; boleto 1–3 dias úteis; cartão conforme o plano | assinatura (`preapproval`) com cartão, saldo MP e boleto (boleto só via plano) | sim, **HMAC-SHA256** no cabeçalho `x-signature` | REST, credenciais de teste, **SDK .NET oficial** |
| **Asaas** | R$ 1,99 (R$ 0,99 nos 3 primeiros meses) | R$ 1,99 | 2,99% + R$ 0,49 | não | sim ⚠ | Pix na hora; cartão em 32 dias | assinatura nativa (Pix, boleto, cartão) | sim, **token fixo** no cabeçalho `asaas-access-token` | REST, **sandbox com simulação de pagamento**, sem SDK .NET oficial |
| **Stripe (conta BR)** | 1,19% ⚠ (página antiga) | R$ 3,45 ⚠ | 3,99% + R$ 0,39 ⚠ | não | ? | ? | Billing com cartão; **Pix recorrente indisponível para conta domiciliada no Brasil** | sim, HMAC no `Stripe-Signature` | REST, modo teste, **SDK .NET oficial** |
| **Pagar.me** | 0,99% | R$ 3,49 ⚠ (página antiga) | 4,19% | não | ? | Pix D+1 (oferta atual) | assinatura com cartão e boleto (sem Pix) | sim | REST, sandbox; SDK .NET ? |
| **Efí (Gerencianet)** | 1,19% via API; Pix Automático R$ 3,50 | R$ 3,45 por boleto pago | 3,49% ⚠ | não | sim (modalidade Efí Pro, sem CNPJ) | Pix na hora | assinatura com boleto/cartão; Pix Automático (CNPJ) | sim, **mTLS** (certificado do Efí) | REST, homologação, **SDK .NET** |
| **InfinitePay** | **0%** | ? | 2,69% a 4,2% (checkout integrado, conforme plano) | não | sim | na hora ou D+1, conforme plano | **não tem assinatura nativa** | sim (`webhook_url`), autenticação não documentada | API de links pouco documentada; sandbox ?; sem SDK |
| **PagBank** | 0,99% a 1,89% ⚠ | 3,99% + R$ 0,40 (30 dias) | 4,20% (após promoção) | não | sim (conta), API de recorrência só para PJ | Pix no dia | recorrência com cartão; boleto só via API | sim | REST, sandbox; SDK .NET ? |
| **Iugu** | 0,99% | R$ 2,19 | 3,34% + R$ 0,40 | **sim** (plano mensal) | não (foco em empresas) | ? | assinatura nativa; Pix Automático | sim | REST, modo teste; SDK .NET ? |
| **Pix Automático (BCB)** | tarifa definida pelo banco do recebedor (ex.: Efí R$ 3,50); pagador nunca paga | — | — | depende do banco | **não: exige CNPJ ativo** | na hora | débito mensal autorizado uma vez pelo cliente | via API do banco/gateway | só pela API do banco ou gateway |

## Custo por assinatura de R$ 50,00

| Gateway | Pix | Boleto | Cartão à vista | Sobra ao Atendaly no Pix |
| --- | --- | --- | --- | --- |
| InfinitePay | R$ 0,00 | ? | R$ 1,35 a R$ 2,10 | R$ 50,00 |
| Mercado Pago | R$ 0,50 | R$ 3,49 | R$ 2,00 (30 dias) a R$ 2,50 (na hora) | R$ 49,50 |
| Pagar.me | R$ 0,50 | R$ 3,49 | R$ 2,10 | R$ 49,50 |
| Iugu | R$ 0,50 + mensalidade | R$ 2,19 | R$ 2,07 | depende da mensalidade |
| PagBank | R$ 0,50 a R$ 0,95 | R$ 2,40 | R$ 2,10 | R$ 49,05 a R$ 49,50 |
| Stripe | R$ 0,60 ⚠ | R$ 3,45 ⚠ | R$ 2,39 ⚠ | R$ 49,40 |
| Efí | R$ 0,60 (API) · R$ 3,50 (Pix Automático) | R$ 3,45 | R$ 1,75 ⚠ | R$ 49,40 |
| Asaas | R$ 1,99 (R$ 0,99 nos 3 primeiros meses) | R$ 1,99 | R$ 1,99 | R$ 48,01 |

Em escala: com 100 assinantes pagando por Pix, a diferença entre o mais barato com API madura (Mercado Pago, R$ 50/mês em taxas) e o Asaas (R$ 199/mês) é de cerca de R$ 150 por mês. Com poucos assinantes, a diferença é de centavos e pesa menos que a facilidade de integrar.

## Recomendação

**Para a faculdade (agora): Asaas em sandbox.**

- O sandbox tem um botão e um endpoint para **simular o pagamento** de uma cobrança, e isso dispara o webhook de verdade. É o melhor cenário para demonstrar em apresentação.
- A API REST é simples (cabeçalho `access_token`, base `api-sandbox.asaas.com/v3`), e o webhook traz um token fixo fácil de validar. Não precisa de SDK, então não entra dependência nova.
- Aceita cobrança Pix avulsa, boleto e cartão no mesmo endpoint, e o cliente paga numa fatura hospedada pelo Asaas (`invoiceUrl`), sem o Atendaly tocar em dados de cartão.

**Se for cobrar de verdade com CPF: Mercado Pago.**

- Pix a 0,99% (R$ 0,50 por assinatura), o menor custo entre os gateways com API e webhook bem documentados.
- O webhook é **assinado com HMAC-SHA256**, mais forte que o token fixo do Asaas: um vazamento do token permitiria forjar notificações no Asaas, enquanto no Mercado Pago o segredo nunca trafega.
- Desvantagem: a assinatura nativa (`preapproval`) é pensada para cartão. Para Pix, o Atendaly cria uma cobrança por mês, como no desenho abaixo.

**Fora do MVP:** InfinitePay (Pix grátis, mas API de webhook sem autenticação documentada); Stripe (sem Pix recorrente para conta brasileira e taxas confirmadas só em página antiga); Iugu (mensalidade); Pix Automático (exige CNPJ). Se Gabriel abrir MEI, vale reavaliar **Pix Automático pelo Efí ou pelo Asaas**: o cliente autoriza uma vez e o débito é mensal, sem precisar pagar manualmente.

## Desenho da integração sem dependência nova

O desenho é o mesmo para Asaas e Mercado Pago. Só muda o adaptador de cada provedor.

### Princípio: o Atendaly continua dono do ciclo

O gateway só **confirma que o pagamento aconteceu**. Quem decide o período é o Atendaly, com a regra da ADR-75 (um mês de calendário a partir da liberação, ajustado ao último dia). Por isso o desenho usa **cobrança avulsa por ciclo**, e não a assinatura nativa do gateway: as regras de vigência, sobreposição e anulação ficam num lugar só, iguais às do registro manual da Fase 2.

### Fluxo

1. **Checkout.** O autônomo clica em "Assinar" em "Ver planos". `POST /api/assinatura/checkout` cria uma `PaymentCheckout` (estado `Pending`) e chama o gateway com `HttpClient`:
   - Asaas: `POST /v3/payments` com `billingType=UNDEFINED` (o cliente escolhe Pix, boleto ou cartão), `value=50.00` e `externalReference=<PaymentCheckout.Id>`. Antes, `POST /v3/customers` uma vez por usuário, guardando o id do cliente.
   - Mercado Pago: `POST /checkout/preferences` com `external_reference=<PaymentCheckout.Id>` e `notification_url`.
   - Resposta: a URL de pagamento (`invoiceUrl` ou `init_point`). O frontend redireciona para ela. O valor vem do servidor, nunca do cliente.
2. **Webhook.** `POST /api/webhooks/pagamentos/{provedor}`, anônimo, mas autenticado pelo provedor:
   - Asaas: comparar o cabeçalho `asaas-access-token` com o segredo configurado, em tempo constante (`CryptographicOperations.FixedTimeEquals`).
   - Mercado Pago: separar `ts` e `v1` de `x-signature`, montar `id:<data.id>;request-id:<x-request-id>;ts:<ts>;`, calcular HMAC-SHA256 com `System.Security.Cryptography.HMACSHA256` e comparar em tempo constante. Rejeitar `ts` muito antigo para limitar replay.
   - Falha de autenticação: `401`, sem processar.
3. **Confirmar na fonte.** O corpo do webhook não é tratado como verdade. O handler busca o pagamento na API do gateway (`GET /v3/payments/{id}` ou `GET /v1/payments/{id}`) e só segue se o status for pago (`RECEIVED`/`CONFIRMED` no Asaas, `approved` no MP), se o valor for exatamente R$ 50,00 e se `externalReference` apontar para uma `PaymentCheckout` existente.
4. **Registrar o ciclo**, numa transação `Serializable` igual à do registro manual:
   - grava a `PaymentWebhookEvent` (o índice único sobre o par provedor + id do evento descarta duplicatas);
   - cria o `SubscriptionPaidCycle` com `Origin = GatewayPayment` e `EvidenceReference = "<provedor>:<id do pagamento>"`. O índice único já existente em `(Origin, EvidenceReference)` impede um segundo ciclo para o mesmo pagamento, mesmo com dois webhooks simultâneos;
   - o período começa no fim do ciclo vigente (renovação adjacente) ou em "agora" se não houver ciclo. O fim é calculado com a regra de um mês de calendário;
   - marca a `PaymentCheckout` como `Paid` e grava auditoria.
5. **Responder rápido.** Retornar `200` também para duplicatas e eventos ignorados. Erro de banco devolve `500` para o gateway reenviar. Os dois gateways reenviam até receber `2xx`.

### Idempotência em três camadas

| Camada | Protege contra |
| --- | --- |
| `PaymentWebhookEvents` com índice único (provedor, id do evento) | o mesmo webhook entregue duas vezes |
| índice único `(Origin, EvidenceReference)` em `SubscriptionPaidCycles` | dois eventos diferentes do mesmo pagamento (ex.: `PAYMENT_CONFIRMED` e `PAYMENT_RECEIVED`) |
| transação `Serializable` e conferência de sobreposição | dois pagamentos simultâneos do mesmo usuário gerando ciclos sobrepostos |

### O que muda no schema

1. `PaidCycleOrigin`: novo valor `GatewayPayment`. A check constraint `CK_PaidCycle_Origin` passa a aceitar esse valor.
2. Nova tabela `PaymentCheckouts`: `Id`, `UserId` (FK `Usuario`), `Provider`, `ProviderChargeId` (único por provedor quando preenchido), `AmountCents` (check `= 5000` enquanto houver um único plano), `State` (`Pending`, `Paid`, `Expired`, `Canceled`), `CreatedAtUtc`, `PaidAtUtc`, `PaidCycleId` (FK opcional).
3. Nova tabela `PaymentWebhookEvents`: `Id`, `Provider`, `ProviderEventId`, `ReceivedAtUtc`, `Outcome` (`Applied`, `Duplicate`, `Ignored`, `Rejected`) e índice único `(Provider, ProviderEventId)`. **Não** guardar o corpo bruto do webhook: ele contém nome, e-mail e CPF do pagador. Guardar só ids e o resultado.
4. Opcional: `PaymentCustomers` (`UserId`, `Provider`, `ProviderCustomerId`), se for usar o cadastro de cliente do Asaas.

A migration segue a skill `ef-core-migrations` e o gate de revisão de segurança, porque toca em dinheiro e em permissão.

### Configuração e segredos

- `Payments__Provider`, `Payments__BaseUrl`, `Payments__ApiKey` e `Payments__WebhookSecret` apenas como variáveis do Railway, **nunca no Git nem no chat**. O staging usa as chaves de sandbox.
- `HttpClient` tipado, registrado com `AddHttpClient<IPaymentGateway, AsaasGateway>()`, que já vem no ASP.NET Core. Nenhum pacote novo.
- No Asaas, enviar o cabeçalho `User-Agent` com o nome da aplicação, obrigatório para contas novas.

### O que fica igual

- O registro manual da Fase 2 continua existindo e serve de contingência para pagamento fora do app, estorno e conferência.
- A leitura dos direitos (`PlanEntitlementService`) não muda: ela já lê ciclos ativos, sem importar a origem.
- Estorno e chargeback: na primeira versão, o webhook de estorno **não** anula o ciclo sozinho. Ele gera um alerta e o administrador anula pelo fluxo manual, que já tem auditoria.

## Decisões de Gabriel

Respondidas por Gabriel em 10/11/2026:

1. **Abordagem aprovada:** cobrança avulsa por ciclo, e o gateway só confirma o pagamento.
2. **Provedor escolhido: Mercado Pago**, já no sandbox. O adaptador implementado primeiro é o do Mercado Pago (preferência de checkout, webhook com `x-signature` em HMAC-SHA256, consulta em `GET /v1/payments/{id}`). O Asaas fica como alternativa documentada.
3. **Conta de sandbox:** Gabriel cria a conta e a aplicação de teste no Mercado Pago em 11/11/2026. As credenciais de teste (Access Token e segredo do webhook) ficam só em variáveis do Railway do staging, nunca no Git nem no chat. A implementação que precisa de credencial espera essa etapa.

Ainda em aberto: se for cobrar de verdade, CPF ou MEI e a conta de produção. Isso é custo novo e precisa de autorização própria (AGENTS.md).

## Fontes

Consultadas em 10/11/2026 por busca restrita ao domínio oficial de cada empresa.

- Mercado Pago: [checkout e taxas](https://www.mercadopago.com.br/ferramentas-para-vender/check-out), [aceitar Pix](https://www.mercadopago.com.br/ferramentas-para-vender/aceitar-pix), [quanto custa vender online](https://www.mercadopago.com.br/blog/quanto-custa-vender-on-line-com-mercado-pago), [pagamentos recorrentes](https://www.mercadopago.com.br/blog/como-receber-pagamentos-recorrentes), [prazo do link de pagamento](https://www.mercadopago.com.br/blog/prazo-recebimento-link-de-pagamento), [webhooks e x-signature](https://www.mercadopago.com.br/developers/en/docs/your-integrations/notifications/webhooks), [assinaturas (preapproval)](https://www.mercadopago.com.br/developers/pt/reference/online-payments/subscriptions/create-preapproval/post), [boleto em assinaturas](https://omega.mercadopago.com.br/developers/pt/docs/subscriptions/integration-customization/payment-methods/boleto-bancario), [credenciais de teste](https://www.mercadopago.com.br/developers/pt/docs/your-integrations/test/accounts).
- Asaas: [preços e taxas](https://www.asaas.com/precos-e-taxas), [taxas no blog](https://blog.asaas.com/taxas-asaas/), [Pix](https://blog.asaas.com/pix/), [webhooks](https://docs.asaas.com/docs/sobre-os-webhooks), [criar webhook e token](https://docs.asaas.com/docs/criar-novo-webhook-pela-aplicacao-web), [sandbox](https://docs.asaas.com/docs/sandbox), [testar no sandbox](https://docs.asaas.com/docs/como-testar-funcionalidades), [autenticação](https://docs.asaas.com/docs/autentica%C3%A7%C3%A3o-1).
- Stripe: [preços no Brasil](https://stripe.com/en-br/pricing), [métodos locais](https://stripe.com/pricing/local-payment-methods), [Pix](https://docs.stripe.com/payments/pix), [Pix em assinaturas](https://docs.stripe.com/billing/subscriptions/pix), [métodos aceitos no Brasil](https://support.stripe.com/questions/accepted-payment-methods-in-brazil), [ativar Pix no Brasil](https://support.stripe.com/questions/how-to-enable-pix-as-a-payment-method-in-brazil).
- Pagar.me: [ofertas](https://www.pagar.me/ofertas), [regulamento Pix zero](https://www.pagar.me/regulamento-pix-zero/), [assinaturas](https://docs.pagar.me/docs/assinatura), [tarifa do Pix](https://www.pagar.me/blog/tarifa-do-pix).
- Efí: [tarifas](https://sejaefi.com.br/tarifas), [API Pix](https://sejaefi.com.br/efi-pay/api-pix), [Pix Automático](https://sejaefi.com.br/efi-pay/pix-automatico), [custo do Pix em 2026](https://sejaefi.com.br/blog/qual-custo-do-pix), [webhooks com mTLS](https://dev.efipay.com.br/en/docs/api-pix/webhooks/), [cadastro simplificado](https://dev.efipay.com.br/en/docs/api-abertura-de-contas/cadastro-simplificado/).
- InfinitePay: [checkout integrado](https://www.infinitepay.io/checkout), [link de pagamento](https://www.infinitepay.io/link-de-pagamento), [taxas](https://www.infinitepay.io/blog/infinitepay-taxas), [pessoa física pode vender](https://ajuda.infinitepay.io/pt-BR/articles/3406705-pessoa-fisica-pode-vender-com-a-infinitepay), [cadastro](https://ajuda.infinitepay.io/pt-BR/articles/4844473-como-faco-o-meu-cadastro-na-infinitepay).
- PagBank: [pagamento recorrente](https://pagbank.com.br/para-seu-negocio/online-integracao/pagamento-recorrente), [checkout](https://pagbank.com.br/para-seu-negocio/online/checkout), [link de pagamento](https://pagbank.com.br/para-seu-negocio/online/link-de-pagamento), [plano recorrente](https://faq.pagbank.com.br/duvida/como-criar-um-plano-de-pagamento-recorrente/119).
- Iugu: [planos](https://www.iugu.com/planos), [saiba mais (tabela)](https://www.iugu.com/saiba-mais), [Pix Automático](https://www.iugu.com/pix-automatico), [recorrência](https://www.iugu.com/iugu-recorrencia).
- Banco Central: [FAQ Pix Automático para participantes](https://www.bcb.gov.br/content/estabilidadefinanceira/pix/pix-automatico-FAQ-participantes.pdf), [guia de implementação](https://liftchallenge.bcb.gov.br/content/estabilidadefinanceira/pix/automatico/guia_pix_automatico.pdf), [Voto 113/2024 (Resolução BCB 402)](https://normativos.bcb.gov.br/Votos/BCB/2024113/Voto_do_BC_113_2024.pdf), [Voto 68/2025](https://normativos.bcb.gov.br/Votos/BCB/202568/Voto_do_BC_68_2025.pdf).
