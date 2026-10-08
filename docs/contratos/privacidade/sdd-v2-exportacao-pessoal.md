# Exportação pessoal gratuita — V1

Estado: contrato definido antes da implementação local; backend/UI implementados e verificados em 2026-10-01, incluindo download desktop/celular com API/PostgreSQL reais. Fonte: regras v2 §3/§14 e PRD v2. O recorte entrega perfil e operação particular em JSON, sem custo, plano pago ou dependência de IA. Exportação empresarial/financeira e demais direitos de privacidade permanecem próprios recortes. Sem integração/publicação; [evidência da retomada](../../evidencias/retomada-rodada-noturna-2026-10-01.md).

## Critérios de aceite

- V01: `GET /api/v2/minha-conta/exportacao`, exclusivamente para o próprio `sub` autenticado. Não aceita seleção de outra pessoa/empresa nem intervalo temporal. Cookie/Bearer e credencial inválida recebem 401; conta, SecurityStamp, flag de gestão, validade JWT e sessão são revalidados antes da entrega.
- V02: resposta é attachment `dados-pessoais-agenda.json`, `application/json`, sem cache; download explícito na Minha conta. Nenhum segredo é fornecido por URL, JSON, logs ou storage.
- V03: envelope contém versão do formato, instante UTC e escopo explícito, perfil `{id,nome,email,emailConfirmed,phoneNumber?}` e configuração `{timeZoneId,cancellationNoticeHours,usesDefaultNoticeHours}`. Não afirmar e-mail verificado; telefone é omitido se não armazenado. Antecedência padrão de 12 horas é identificada quando não existe preferência persistida.
- V04: exporta todos os clientes e serviços particulares, inclusive inativos; contatos de clientes são privados e entregues somente ao dono. Serviços conservam preço cadastrado/duração, sem gerar relatório financeiro.
- V05: todos os atendimentos particulares entram, inclusive antigos, cancelados, concluídos e faltas, sem corte de data. Preserva referências, snapshot de preço/duração/serviço, horários locais/UTC, estado, datas de criação/cancelamento, classificação/nota de cancelamento, exceção de cliente simultâneo e série/índice.
- V06: todas as propostas particulares entram em todos os estados, com referências ao atendimento/cliente, origem/destino temporal e datas de criação/expiração/decisão. Não exportar nomes profissionais, espaços ou empresas.
- V07: somente projeções explícitas `AsNoTracking` em snapshot PostgreSQL `RepeatableRead`; nunca serializar entidades Identity ou navegações. Cada recurso é filtrado pelo dono particular e suas FKs/ator/contexto são verificados. Referência cruzada/contaminação recebe 409 sem arquivo, evitando exportação parcial ou vazamento.
- V08: nenhuma empresa, vínculo, permissões empresariais, relatório financeiro, auditoria, comunicação, sessão, link, hash, senha, stamps, JWT ou token entra no documento. O perfil exporta apenas campos explicitamente permitidos.
- V09: máximo de 10.000 registros por coleção e 16 MiB de JSON UTF-8. Exceder qualquer limite recebe 413 sem truncamento e sem começar attachment. Contas maiores precisam de fluxo futuro; não considerar arquivo parcial uma exportação completa.
- V10: o download não executa migration, alteração de autorização, gravação, auditoria persistida ou chamada externa; teste de SQL e contagens/estados comprova leitura. Credencial é consultada novamente em contexto/transação novos após snapshot/serialização; revogação durante consulta impede entrega.

## Extensão de 02/10/2026

G2.1 possui migration aditiva para persistir revisões, aplicada somente em bancos sintéticos nesta rodada. O download continua somente leitura em snapshot com revalidação final da credencial, limites de 10.000 por coleção/16 MiB e 409 sem arquivo diante de referência contaminada. [Entrega e verificações atuais](../../evidencias/entrega-retomada-cloud-2026-10-02.md).

## Documento e contrato técnico

Envelope atual: `{schemaVersion:2,exportedAtUtc,scope:"personal-basic",profile,settings,customers,services,bookings,proposals,customerReviews}`. O formato 2 conserva os campos do formato 1 e acrescenta revisões particulares próprias, conforme [G2.1](../agenda/plano-g2-pendencias-clientes-2026-10-02.md). Cada revisão contém `{id,firstCustomerId,secondCustomerId,emailMatches,mobileMatches,status,createdAtUtc,decidedAtUtc}`; ambas as referências devem pertencer ao titular e ao contexto particular. Pendências e decisões, inclusive clientes inativos, entram sem IDs de autores, contatos duplicados ou fingerprint. Coleções são ordenadas por ID ou cronologia/ID para estabilidade, sem omitir dados. IDs permitem reconciliar referências dentro do arquivo; não são segredos de acesso. Não exportar `PersonalOwnerId`, `CompanyId`, IDs de outras pessoas ou hashes de links.

Perfil contém exclusivamente os campos V03; cliente `{id,name,email,mobile,active}`; serviço `{id,name,durationMinutes,price,active}`. Reservas/propostas usam DTOs dedicados com os campos V05/V06. Preços são dados operacionais particulares já consultáveis no catálogo/atendimento; nenhum indicador de receita, comissão, lucro, despesa ou direito pago é calculado.

Atendimento: `{id,customerId,serviceId,serviceName,durationMinutes,price,date,startTime,endTime,startsAtUtc,endsAtUtc,status,createdAtUtc,cancelledAtUtc,lateCancellation,cancelledByCustomer,cancellationNote,allowCustomerOverlap,seriesId,seriesIndex}`. Proposta: `{id,bookingId,customerId,originalDate,originalStartTime,originalEndTime,originalStartsAtUtc,originalEndsAtUtc,date,startTime,endTime,startsAtUtc,endsAtUtc,status,createdAtUtc,expiresAtUtc,decidedAtUtc}`. Campos opcionais de atendimento/proposta conservam `null`; estados mantêm os nomes dos enums atuais.

Datas `YYYY-MM-DD`, horas `HH:mm` conforme conversor existente, instantes UTC no formato JSON padrão. Nome do arquivo é constante e independente de nome/e-mail do usuário. Projeções e cabeçalhos são construídos no servidor; a UI realiza fetch autenticado e download de Blob sem credencial no URL.

Não há importação/restauração prometida pelo formato V1. É uma cópia legível e versionada dos dados deste recorte; empresas e comunicação não são representadas como exportadas. O snapshot representa o estado observado no instante da consulta, sem manter transação aberta durante download.

## Verificação necessária

Testes reais de API/PostgreSQL: 401 em cookie/Bearer inválidos; exportação vazia/default; conta gratuita sem empresa/assinatura; dois atores e empresas; clientes/serviços inativos; atendimento antigo/cancelado com série e nota; propostas em estados variados; FKs contaminadas; limites sem truncamento; whitelist sem segredos; nenhuma escrita; coerência de snapshot com alteração concorrente e revogação durante consulta. Frontend deve comprovar download JSON, contexto próprio e falha recuperável em navegador desktop/mobile.

Fontes de implementação: `Usuario`, `ContextCustomer`, `ContextService`, `ContextBooking`, `BookingChangeProposal`, `ContextBookingSettings`, `AgendaClock`, `AuthenticationSetup` e `BrowserSessions`. Não reutilizar as listagens temporais da agenda para exportar todo o histórico.

## Evidência histórica do formato 1

- Build Release com SDK portátil .NET 10.0.400: zero avisos e zero erros.
- `dotnet test backend/Agendamentos.IntegrationTests/Agendamentos.IntegrationTests.csproj --configuration Release --no-restore --filter FullyQualifiedName~PersonalDataExportTests`: **12 aprovados, 0 falhas, 0 ignorados**, usando HTTP real e PostgreSQL descartável com massa sintética. Cobriu V01–V10 no backend, inclusive revogação durante snapshot em cookie e Bearer, atualização concorrente entre consultas, ausência de SQL de escrita e ambos os limites sem attachment parcial.
- Retomada: suíte completa com **173/173 integrações** (12 de exportação), **30/30 unitários**, build e formatters aprovados; **12 jornadas Chromium mockadas e 2 jornadas com API/PostgreSQL reais**, sem retries. [Fluxos e limites](../../evidencias/entrega-exportacao-pessoal.md).
- Nenhum dado real, credencial de produção, migração de produção ou serviço externo foi usado. O QA aplicou as migrations existentes exclusivamente no banco sintético novo; a exportação não cria migration.

Exemplo sintético de conta vazia, sem telefone armazenado:

```json
{
  "schemaVersion": 2,
  "exportedAtUtc": "2026-10-01T00:00:00+00:00",
  "scope": "personal-basic",
  "profile": {
    "id": "11111111-1111-1111-1111-111111111111",
    "nome": "Pessoa sintética",
    "email": "pessoa@example.test",
    "emailConfirmed": false
  },
  "settings": {
    "timeZoneId": "Etc/UTC",
    "cancellationNoticeHours": 12,
    "usesDefaultNoticeHours": true
  },
  "customers": [],
  "services": [],
  "bookings": [],
  "proposals": [],
  "customerReviews": []
}
```
