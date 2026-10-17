# M2 — contrato técnico da escrita da exceção pontual fora do acordo empresarial

**Versão:** v0.4, 14/10/2026, America/Fortaleza. **API:** `m2-write-v0.4` (escrita) e `m2-preview-v0.2` (prévia com digest). **Maturidade:** contrato técnico aprovado na PR [#73](https://github.com/OGabrielcm/app-agendamentos/pull/73); implementação integrada na PR [#82](https://github.com/OGabrielcm/app-agendamentos/pull/82). Estado de integração, matriz concorrente e CI/pós-merge no [relatório do marco](../../evidencias/relatorio-parada-obrigatoria-2026-10-17.md) e em [PROGRESS](../../../PROGRESS.md). Esta versão continua sendo a especificação contratual; atualizar maturidade não altera suas regras.

Base: branch `docs/m2-f2-approved-rules-2026-10-14` ([PR #65](https://github.com/OGabrielcm/app-agendamentos/pull/65)), que compõe a identidade persistente da [PR #64](https://github.com/OGabrielcm/app-agendamentos/pull/64). O [contrato readonly v0.1](contrato-m2-excecao-pontual-2026-10-07.md) e o [contrato de escrita v0.2](contrato-m2-excecao-pontual-2026-10-14-v0.2.md) permanecem inalterados como fontes históricas; esta versão fecha os pontos técnicos que o v0.2 deixou em aberto, sem reabrir regra de produto.

Fontes consumidas: [regras v2 §17](../../produto/regras-negocio-v2.md) itens 2 e 6, ADR-60/61/62 em [ADR](../../../ADR.md), [unificação de identidade v0.4](contrato-unificacao-identidade-cliente-2026-10-08.md), [auditoria profissional v1](../auditoria/contrato-auditoria-profissional-2026-10-07.md) e o código readonly existente em `backend/Agendamentos.Api`: `CompanyBookingExceptionPreviewService`, `CompanyBookingExceptionPreviewContracts`, `CompanyBookingExceptionPreviewsController`, `CompanyBookingService.CreateAsync`, `BookingProposalHoldPolicy`, `ManualBookingReceiptService` (idempotência F1) e `CustomerMergeOperations` (confirmação serializável).

## 1. Regras aprovadas consumidas — não reabertas

1. Dois aceites explícitos: do profissional do acordo atual e do **proprietário atual** da empresa (`Empresa.ProprietarioId` lido na operação). `AgendaGerir`, delegação, papel financeiro e propriedade histórica não substituem o aceite empresarial.
2. Mesmo quando uma pessoa acumula os dois papéis, são duas ações explícitas e separadas. Criar a proposta não conta como aceite.
3. A proposta expira no início do atendimento (`now >= StartsAtUtc`).
4. Não há hold nem reserva de vaga enquanto aguarda: a proposta não participa de nenhuma constraint de exclusão nem de `BookingProposalHoldPolicy`; a disputa é decidida na revalidação final.
5. Qualquer parte pode desistir livremente antes da efetivação.

O que segue são escolhas técnicas sujeitas ao gate da implementação. Fonte publicada preservada: [v0.3](contrato-m2-excecao-pontual-2026-10-14-v0.3.md), PR #68 `6126d9c`, e [revisão pública](https://github.com/OGabrielcm/app-agendamentos/pull/68#issuecomment-6180042710). Esta v0.4 foi reconstruída dessas fontes e do handoff #71; o pacote externo não estava disponível neste workspace. Não comprova recuperação ou identidade byte a byte do rascunho anterior.

## 2. Vínculo da criação à prévia — `previewDigest`

Escolha: **híbrida**. A prévia passa a devolver um campo opaco novo `previewDigest` (versão `m2-preview-v0.2`, mudança aditiva no DTO de resposta; entrada e semântica v0.1 inalteradas). A criação recebe as opções explícitas **e** o digest; o servidor relê integralmente os fatos na transação de criação e recalcula o digest. O digest nunca é autorização, hold ou substituto da revalidação.

- Algoritmo, alinhado ao `previewDigest` da unificação: `Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(obj)))`, 64 caracteres hexadecimais maiúsculos. `obj` é um objeto de ordem fixa com prefixo `"m2-preview-digest-v1"` e: `companyId`, `professionalId`, `membershipId`, `currentInvitationId`, `rootInvitationId`, `spaceId`, `serviceId`, `serviceName`, `durationMinutes`, `price`, `date`, `startTime`, `endTime`, `timeZoneId`, `startsAtUtc`, `endsAtUtc`, `periods` (ordem já definida pela prévia), `withinAgreement`, `financialTermsState` e códigos de `conflicts` em ordem ordinal.
- Ficam fora: `previewedAtUtc`, nomes de profissional/espaço (exibição) e mensagens de conflito. Mudança de nome de serviço entra, porque `ServiceName` é congelado na reserva.
- A releitura dupla da prévia (`ReadAsync` com comparação JSON) continua válida porque o digest é determinístico.
- Entrada: exatamente 64 dígitos hexadecimais, caso contrário `400`. Comparação ordinal. Divergência, ou `canPrepareException=false` na releitura, retorna `409 PREVIA_EXCECAO_DESATUALIZADA`.

O cliente contextual não faz parte da prévia v0.1/v0.2 e é validado separadamente na criação (§5).

## 3. Rotas

Prefixo: `api/v2/empresas/{companyId:guid}/agendamentos/excecoes`, controlador novo `CompanyBookingExceptionProposalsController`, `[Authorize]`, `ResponseCache(NoStore = true, Location = None)` como na prévia. Todas as respostas, inclusive erros, `Cache-Control: no-store`.

| Método e rota | Operação | Autoridade atual exigida |
| --- | --- | --- |
| `POST /propostas` | Criar proposta | Mesmos papéis de criação da v0.1: `AgendaGerir` para qualquer profissional atual; profissional ativo com acordo aceito somente para si |
| `GET /propostas?status=&limit=&cursor=` | Listar | Proprietário atual ou `AgendaGerir`: todas da empresa; profissional: somente as próprias |
| `GET /propostas/{proposalId}` | Detalhe e reconciliação | Mesma visibilidade da lista |
| `POST /propostas/{proposalId}/aceitar-profissional` | Aceite pelo lado profissional | Ator é `ProfessionalId` da proposta, com vínculo/acordo atual |
| `POST /propostas/{proposalId}/aceitar-empresa` | Aceite pelo lado empresarial | Ator é `Empresa.ProprietarioId` atual |
| `POST /propostas/{proposalId}/recusar` | Recusa por parte que ainda não aceitou | Parte atual (profissional da proposta ou proprietário atual) |
| `POST /propostas/{proposalId}/desistir` | Desistência livre antes de efetivar | Parte atual, mesmo sem aceite prévio |
| `GET /comandos/{commandId}` | Reconciliar resultado incerto | Credencial válida; visibilidade atual da proposta referida |

A prévia (`GET /opcoes`, `POST /previa`) permanece no controlador existente. Nenhuma rota recebe `ownerId`, `actorId`, lado, `approvedBy`, grant, preço, duração, estado ou flag de bypass. O lado do aceite é expresso somente pela rota.

`recusar` registra `Declined` quando a parte ainda não aceitou; `desistir` registra `Withdrawn` para qualquer parte atual enquanto a proposta aguarda, inclusive em `AwaitingBoth`. Desistência não exige aceite prévio. Quando uma pessoa acumula papéis, as rotas de aceite continuam separadas. Criador que não seja parte não ganha poder de decidir/desistir. A UI usa `AllowedActions`; autoridade é sempre revalidada no servidor.

## 4. DTOs

Entradas seguem a política estrita já usada em `CompanyInvitationService`: `[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]`; campo desconhecido, ausente ou `Guid.Empty` retorna `400 DADOS_INVALIDOS`. Datas `YYYY-MM-DD`, horários `HH:mm`, instantes UTC; instantes persistidos são truncados a microssegundos antes do save e a resposta é mapeada dos valores **recarregados** dentro da transação (lição registrada no ADR-61).

### 4.1 Entradas

```csharp
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CreateCompanyBookingExceptionProposalInput(
    Guid? CommandId, Guid? CustomerId, Guid? ProfessionalId, Guid? SpaceId, Guid? ServiceId,
    DateOnly? Date, TimeOnly? StartTime, string? PreviewDigest, bool? ConfirmSimultaneous);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CompanyBookingExceptionCommandInput(Guid? CommandId, string? FactsDigest);
```

`CompanyBookingExceptionCommandInput` serve aos quatro comandos de decisão. `FactsDigest` é o valor devolvido pelo detalhe e vincula a decisão aos fatos exibidos; ele não substitui autorização. Toda decisão persiste esse digest imutável, igual ao da proposta; divergência retorna `409 M2_FATOS_DIVERGENTES`. `ConfirmSimultaneous` é obrigatório: `false` não consente sobreposição de cliente; `true` é escolha explícita exibida e aceita por ambos. A configuração atual da empresa também é exigida na efetivação.

### 4.2 Saídas

```csharp
public sealed record CompanyBookingExceptionPartyDto(bool Accepted, DateTime? AcceptedAtUtc);

public sealed record CompanyBookingExceptionProposalDto(
    string ContractVersion, Guid Id, Guid CompanyId,
    string Status, string EffectiveStatus, string? EffectiveReason,
    Guid ProfessionalId, string ProfessionalName, Guid MembershipId,
    Guid CurrentInvitationId, Guid RootInvitationId,
    Guid SpaceId, string SpaceName,
    Guid ServiceId, string ServiceName, int DurationMinutes, decimal Price, bool ConfirmSimultaneous,
    Guid CustomerId, Guid IdentityCustomerId, string CustomerName,
    DateOnly Date, TimeOnly StartTime, TimeOnly EndTime, string TimeZoneId,
    DateTime StartsAtUtc, DateTime EndsAtUtc, DateTime ExpiresAtUtc,
    string FinancialTermsState, string FactsDigest,
    CompanyBookingExceptionPartyDto Professional, CompanyBookingExceptionPartyDto Company,
    bool CreatedByViewer, DateTime CreatedAtUtc,
    DateTime? TerminalAtUtc, Guid? BookingId,
    IReadOnlyList<string> AllowedActions, bool ReservationHeld);

public sealed record CompanyBookingExceptionProposalPageDto(Guid CompanyId,
    IReadOnlyList<CompanyBookingExceptionProposalDto> Items, string? NextCursor);

public sealed record CompanyBookingExceptionCommandDto(Guid CommandId, string State,
    string? Kind, Guid? ProposalId);
```

- `ContractVersion = "m2-write-v0.4"`; `ReservationHeld` é sempre `false`; `ExpiresAtUtc == StartsAtUtc`.
- `Status` é o estado persistido; `EffectiveStatus` é o estado calculado na leitura (§7) e `EffectiveReason` o código da expiração/invalidação calculada, ou `null`.
- `CustomerId` é o ID histórico da criação; `IdentityCustomerId` é a projeção corrente; `CustomerName` é o nome corrente do cadastro `CustomerId`, sem alegação de snapshot (mesma semântica de reservas na v0.4 de identidade).
- `AllowedActions` ⊆ `AcceptProfessional`, `AcceptCompany`, `Decline`, `Withdraw`, calculado pela autoridade atual do leitor. É dica de interface, nunca autorização: cada comando revalida tudo.
- Não há IDs de decisor, proprietário, criador, versão financeira, valores do acordo ou `RequiresAbsenceApproval`. `FinancialTermsState` é apenas `Known`/`Unknown`, como na prévia.
- `CompanyBookingExceptionCommandDto.State` ∈ `Applied`, `NotFound`; `Kind` ∈ `Create`, `AcceptProfessional`, `AcceptCompany`, `Decline`, `Withdraw`.

Lista: `status` ∈ `pending` (persistido aguardando e `StartsAtUtc > now`), `closed` (demais) ou omitido; `limit` 1–100, padrão 50; ordenação `StartsAtUtc` ascendente e `Id` para `pending`, `CreatedAtUtc` descendente e `Id` para as demais; cursor versionado e vinculado a ator/empresa/filtro, no formato do cursor F1 (`1|m2-proposals|…`). Cada página tem snapshot próprio.

### 4.3 Digest dos fatos consentidos

`FactsDigest` = hexadecimal maiúsculo SHA-256 do UTF-8 de um objeto JSON de ordem fixa: `schema` (`m2-facts-v1`), `contractVersion`, `proposalId`, `companyId`, `professionalId`, `membershipId`, `currentInvitationId`, `rootInvitationId`, `ownerIdAtCreation`, `customerId`, `spaceId`, `serviceId`, `serviceName`, `durationMinutes`, `price`, `date`, `startTime`, `endTime`, `timeZoneId`, `startsAtUtc`, `endsAtUtc`, `expiresAtUtc`, `financialTermsState`, `confirmSimultaneous`. Serialização compacta, sem whitespace: GUIDs lowercase formato `N`; datas `yyyy-MM-dd`; horas `HH:mm`; instantes UTC ISO com exatamente seis casas e `Z`; preço string invariant com duas casas; inteiros base 10 e booleanos JSON. Nome de serviço usa o snapshot exato, sem normalização adicional. Strings usam escaping padrão explícito de System.Text.Json (mesmas JsonSerializerOptions congeladas no helper, sem mudar encoder); conteúdo textual exato, sem normalização Unicode. O helper escreve os nomes na ordem declarada. Nenhum campo depende de cultura/ordem de reflection. Contrato e testes mantêm vetores canônicos de igualdade/diferença.

Ficam fora: `IdentityCustomerId` corrente, nome corrente do cliente/profissional/espaço, estado, aceites, terminais, ações permitidas e mensagens. Mudanças de projeção não alteram o digest nem os fatos antigos; identidade posterior invalida somente propostas aguardando. A criação calcula o digest dos campos persistíveis do snapshot antes da decisão `Create`. Todas as decisões incluem `FactsDigest NOT NULL` igual ao snapshot; `PayloadHash` sozinho não prova quais fatos foram aceitos.

### 4.4 Códigos HTTP

| Resposta | Uso |
| --- | --- |
| 200 | Criação, decisão ou replay idempotente (mesmo ator, `commandId` e payload canônico): devolve o detalhe atual. Leituras válidas, inclusive proposta com `EffectiveStatus` terminal. |
| 400 `DADOS_INVALIDOS` | Payload malformado, campo desconhecido, digest fora do formato, data/horário inválido, passado, com segundos, que atravessa o dia ou local ambíguo/inexistente (`BookingSlotValidator`), `limit`/cursor inválido. |
| 401 | Credencial ausente ou revogada. |
| 403 `M2_LADO_NAO_AUTORIZADO` | O ator enxerga a proposta, mas não detém o lado da rota agora (por exemplo, `AgendaGerir` sem ser proprietário em `aceitar-empresa`). |
| 404 `RECURSO_NAO_ENCONTRADO` | Sem visibilidade atual, outra empresa, referência fora do contexto, cliente não visível ao criador. Indistinguível de inexistência. |
| 409 | Códigos da tabela abaixo. |

| Código 409 | Escreve? | Significado |
| --- | --- | --- |
| `PREVIA_EXCECAO_DESATUALIZADA` | Não | Digest divergente ou prévia releitura com `canPrepareException=false`. |
| `M2_COMANDO_DIVERGENTE` | Não | `commandId` já usado pelo ator com outro payload canônico. |
| `M2_FATOS_DIVERGENTES` | Não | `factsDigest` diferente do persistido. |
| `M2_LADO_JA_ACEITO` | Não | O lado já aceitou por outro comando. |
| `M2_ACAO_INCOMPATIVEL` | Não | `recusar`/`desistir` fora do mapeamento de §3. |
| `M2_PROPOSTA_ENCERRADA` | Não | Estado persistido terminal. |
| `M2_PROPOSTA_EXPIRADA` | Sim: materializa `Expired` | `now >= StartsAtUtc` em qualquer comando sobre proposta aguardando. |
| `M2_PROPOSTA_INVALIDADA` | Sim: materializa `Invalidated` | Invalidação estrutural detectada (§7.2). |
| `M2_HORARIO_INDISPONIVEL` | Não | Revalidação final encontrou conflito de profissional, espaço, cliente, proposta/hold ou período contratado, ou a GiST rejeitou a reserva (`23P01`). |
| `ASSINATURA_INATIVA`, `CADASTRO_INATIVO`, `SERVICO_INDISPONIVEL`, `ESPACO_INDISPONIVEL` | Não | Disponibilidade reversível; a proposta continua aguardando. |
| `PROFISSIONAL_INDISPONIVEL`, `ACORDO_INDISPONIVEL` | Não na criação | Na criação, mesmo significado da prévia. Em decisões, viram invalidação (§7.2). |
| `M2_CONCORRENCIA_REVALIDAR` | Não | Falha de serialização/deadlock/unicidade sem comando aplicado após reconciliação. |

Um 409 que materializa estado grava a transição e o evento em transação própria **confirmada** e só então responde; o serviço devolve um resultado discriminado ao controlador, em vez de lançar exceção antes do commit.

## 5. Criação

Transação `Serializable` única:

1. Validar formato (400). Bloquear a credencial (`FOR SHARE` em `AspNetUsers` e sessão, como `LockCredentialAsync` do F1) e `VerifyAsync`.
2. Idempotência (§8). Antes de qualquer replay, verificar a visibilidade atual da proposta referida; se perdida, 404. Replay não reabre autoridade antiga.
3. Autoridade de criação (§3) e cliente com a mesma regra de `CompanyBookingService.Customer`: cadastro do contexto empresarial, resolvido por `CustomerIdentityResolver` para a identidade corrente, ativo, e visível ao ator (`ClientesGerir`, cadastrado pelo ator ou atendido por ele). `FOR SHARE` na linha `ClientesContextuais` resolvida.
4. Executar o `Reader.PreviewAsync` existente sobre o `DbContext` da transação com a entrada recebida; exigir `canPrepareException=true` e digest igual (§2). Isso repete autoridade, vínculo, acordo atual e raiz, saída, serviço, espaço, direitos, `withinAgreement` e conflitos.
5. Ler `Empresa.ProprietarioId` com `FOR SHARE` em `Empresas` e gravá-lo como `OwnerIdAtCreation`.
6. Gravar proposta `AwaitingBoth` com o snapshot (§9), `FactsDigest`, decisão `Create` e `AuditEvent` `ExcecaoAgenda.Proposta`. A decisão `Create` registra `ObservedIdentityReviewId`, igual ao `ReviewId` do participante de identidade já existente para o cliente resolvido, ou `null` quando não existe, lido nesta mesma transação. Essa prova estrutural imutável distingue uma unificação anterior de uma posterior mesmo quando os timestamps coincidem ou o relógio recua; não integra o payload/DTO nem altera FactsDigest. Nenhuma reserva, snapshot financeiro, hold ou aviso.
7. Revalidar a credencial em contexto novo (padrão F1), salvar, recarregar, mapear, commit.

`CustomerId` grava o ID resolvido na criação; `IdentityCustomerId` começa igual. Propostas simultâneas para o mesmo intervalo são permitidas, porque não há hold: a primeira efetivação vence e as demais recebem `M2_HORARIO_INDISPONIVEL` no aceite final.

## 6. Decisões e efetivação

### 6.1 Sequência comum a todos os comandos

Transação `Serializable`:

1. Formato, credencial bloqueada e verificada, idempotência (§8).
2. `SELECT … FROM "PropostasExcecaoAgenda" WHERE "Id" = @id AND "CompanyId" = @companyId FOR UPDATE`. Sem visibilidade atual: 404.
3. Autoridade do lado na hora: profissional = ator é `ProfessionalId` e vínculo `Ativo`/`Profissional`, conta habilitada, sem convite pendente; empresa = `FOR SHARE` em `Empresas` e `ProprietarioId == actor`. Sem o lado: 403. `FactsDigest` igual ao persistido.
4. Estado persistido terminal: `M2_PROPOSTA_ENCERRADA`. Lado já aceito (aceite): `M2_LADO_JA_ACEITO`.
5. `now >= StartsAtUtc`: materializar `Expired` (§7.1), commit, `409 M2_PROPOSTA_EXPIRADA`.
6. Invalidação estrutural (§7.2): materializar `Invalidated`, commit, `409 M2_PROPOSTA_INVALIDADA`.
7. Aplicar a ação.

`recusar` → `Declined`; `desistir` → `Withdrawn`; ambos terminais, com decisão e evento, sem reserva. Primeiro aceite → `AwaitingProfessional` (empresa aceitou) ou `AwaitingOwner` (profissional aceitou), com decisão e evento.

### 6.2 Aceite final

Quando o aceite completa os dois lados, a mesma transação ainda:

1. `FOR SHARE` na linha do cliente `CustomerId` (disputa com o `FOR UPDATE` da unificação).
2. Revalida na mesma transação autoridade, acordo/raiz, saída, operação, direitos e disponibilidade, reusando as regras da prévia. Um helper de validação final recebe o intervalo e preço/duração congelados: não recalcula o slot com a duração corrente do catálogo nem exige igualdade ao previewDigest antigo. Consulta espaço/serviço atuais para existência/contexto/atividade. Exige `withinAgreement=false` para o intervalo aceito e ausência dos impedimentos atuais. Preço/duração do snapshot continuam os consentidos. Verifica sobreposição do cliente pela identidade corrente, usando a escolha explícita `ConfirmSimultaneous` consentida e a configuração atual `Empresa.AllowCustomerOverlap` (§17.1 das regras); profissional e espaço jamais recebem bypass. Só admite sobreposição de cliente se ambas forem verdadeiras. Chama `BookingProposalHoldPolicy.EnsureAvailableAsync(professionalId, companyId, spaceId, identityCustomerId, startsAtUtc, endsAtUtc, null)`.
3. Conflito de agenda ou disponibilidade reversível: **rollback integral** e 409 da tabela; o aceite final não é registrado e o primeiro aceite permanece.
4. Caso válido: cria `ContextBooking` com `CompanyId`, `ProfessionalId`, `SpaceId`, `CustomerId = IdentityCustomerId = proposta.CustomerId`, `ServiceId`, `ServiceName`, `DurationMinutes`, `Price`, data/horários do **snapshot**, `AllowCustomerOverlap` igual ao resultado do mecanismo já existente `CompanyBookingService.CustomerOverlap` (sobreposição real + configuração vigente + confirmação explícita), `CreatedAtUtc` igual ao instante da decisão; chama `BookingFinancialSnapshotService.CaptureAsync(actor, booking, membership)` (versão financeira pela data do atendimento, contrato #44); grava decisão de aceite, decisão `Effectivate`, `Status=Effective`, `BookingId`, eventos `ExcecaoAgenda.Aceita*`, `ExcecaoAgenda.Efetivada` e `AgendamentoEmpresa.Criado`; se houver simultaneidade de cliente efetivamente confirmada, também `AgendamentoEmpresa.SimultaneidadeConfirmada`. Essa ação exige prova M2 específica do snapshot/decisões/booking, sem ampliar sua seleção genérica na auditoria profissional.
5. As GiSTs existentes `excl_v2_profissional`, `excl_v2_espaco` e `excl_v2_cliente_empresa` continuam sendo a última barreira; não são alteradas.
6. Revalida a credencial em contexto novo, salva, recarrega, mapeia e confirma. Nenhuma escrita parcial: proposta, decisões, reserva, snapshot financeiro e eventos são confirmados juntos ou nenhum deles.

Preço e duração vêm do snapshot aceito pelas duas partes. Mudanças posteriores de preço/duração no catálogo não alteram nem invalidam a proposta; inativação do serviço ou espaço é disponibilidade reversível.

FinancialTermsState da proposta conserva a observação da criação e integra o FactsDigest histórico. A captura financeira da reserva usa a versão aceita aplicável à data do atendimento, conforme CaptureAsync; seu estado pode diferir daquela observação quando há prova concreta dessa versão no mesmo vínculo/raiz. A guarda SQL confere versão aceita, número, vigência, condição e campos monetários do snapshot contra a versão referida, sem reescrever proposta, aceites ou digest. Sem versão que justifique a diferença, a origem é incoerente e permanece recusada.

## 7. Expiração e invalidação

### 7.1 Expiração

- **GET sem escrita:** proposta aguardando com `now >= StartsAtUtc` tem `EffectiveStatus=Expired`, `EffectiveReason=EXPIRADA`. A leitura não grava linha, decisão nem auditoria.
- **Materialização:** worker novo `CompanyBookingExceptionExpiryWorker`, no padrão de `BookingProposalExpiryWorker`, e qualquer comando (§6.1 passo 5). Grava `Status=Expired`, `TerminalCausalAtUtc = StartsAtUtc`, `TerminalAtUtc = instante de processamento`, decisão `Expire` com `ActorId=null` e `AuditEvent` com `ActorId=null`, `OccurredAt = StartsAtUtc`.
- O worker processa em lotes de transação `Serializable`; falha de concorrência descarta o lote inteiro sem escrita parcial e tenta na próxima rodada.
- Precedência na leitura: depois de `StartsAtUtc` vale `Expired`, mesmo que uma invalidação também fosse calculável, porque nada foi materializado antes.

### 7.2 Invalidação estrutural

Invalidam exclusivamente propostas em `AwaitingBoth`, `AwaitingProfessional` ou `AwaitingOwner`, porque mudam quem consente ou o que foi consentido. Terminais retornam o estado persistido antes de avaliar expiração/invalidação; uma projeção de identidade posterior não muda estado, digest, aceites, decisões ou reserva terminal:

| `EffectiveReason` / `ReasonCode` | Condição observada na transação |
| --- | --- |
| `PROPRIETARIO_ALTERADO` | `Empresa.ProprietarioId != OwnerIdAtCreation`. O aceite do proprietário anterior fica no histórico e não autoriza a empresa agora. |
| `IDENTIDADE_CLIENTE_ALTERADA` | `IdentityCustomerId != CustomerId`, ou o `ReviewId` corrente de `CustomerIdentityMergeMember` para `CustomerId` (ou `null`) difere de `ObservedIdentityReviewId` da decisão `Create`. A comparação estrutural, com igualdade de nulos explícita, detecta Source e Survivor posteriores sem depender de ordenar timestamps; cliente já sobrevivente na criação conserva a prova da revisão então observada. |
| `ACORDO_ALTERADO` | Vínculo atual diferente de `MembershipId`, `AcceptedInvitationId != CurrentInvitationId`, convite não `Accepted`, ou raiz resolvida diferente de `RootInvitationId` (emenda semanal também invalida, como na v0.1). |
| `PROFISSIONAL_INDISPONIVEL` | Vínculo não `Ativo`/`Profissional`, conta desabilitada ou convite pendente. |
| `SAIDA_APROVADA` | `MembershipExitPolicy.EnsureCanBookAsync` recusa a data. |

O GET calcula essas condições somente nos estados aguardando, sem escrever (`EffectiveStatus=Invalidated`); depois do início prevalece a expiração se nada foi materializado antes. Terminais são preservados. A materialização ocorre somente por comando; nenhum fluxo de unificação, saída ou troca de propriedade grava estado M2 por conta própria. Disponibilidade reversível (assinatura, cliente/serviço/espaço inativos, agenda ocupada) nunca invalida.

## 8. Idempotência, concorrência e reconciliação

- Chave: `(ActorId, CommandId)` única na tabela de decisões, inclusive para a criação. `PayloadHash` = SHA-256 hexadecimal maiúsculo de `"m2-command-v1"`, tipo do comando, `companyId`, `proposalId` (ou `-` na criação) e campos de entrada canônicos (GUIDs `N`, data/hora ISO, digest).
- Mesmo ator, chave e hash: replay; devolve 200 com o detalhe atual, depois de revalidar credencial e visibilidade. Mesmo ator e chave com hash diferente: `409 M2_COMANDO_DIVERGENTE`. Comandos recusados não são registrados; nova tentativa reavalia.
- Reconhecimento de concorrência percorre **toda** a cadeia `InnerException` e trata como concorrência `DbUpdateConcurrencyException` e `PostgresException.SqlState` ∈ `40001` (`SerializationFailure`), `40P01` (`DeadlockDetected`), `23505` (`UniqueViolation`) e `23P01` (`ExclusionViolation`), no mesmo formato de `BookingChangeProposalService.Concurrent`. Também cobre o passo de commit.
- Em concorrência: desfazer/liberar a transação antes da reconciliação. A liberação assíncrona faz rollback se ainda ativa; se o provider já encerrou a transação ao rejeitar o commit, apenas libera, sem tentar `RollbackAsync` em transação concluída e mascarar o erro original. Contexto novo, `VerifyAsync`, busca `(actor, commandId)`. Encontrado com mesmo hash: 200 com o detalhe. Hash diferente: `M2_COMANDO_DIVERGENTE`. Não encontrado: `M2_HORARIO_INDISPONIVEL` quando a cadeia contém `23P01`, senão `M2_CONCORRENCIA_REVALIDAR`.
- Sem retry automático no servidor. Exceção não classificada (por exemplo, conexão perdida durante o commit) segue o tratamento genérico 500 com SQLSTATE no log; o cliente marca o resultado como **incerto** e consulta `GET /comandos/{commandId}` e o detalhe antes de oferecer nova tentativa, que só pode reenviar o mesmo payload por ação do usuário. Isso segue o protocolo de resposta incerta da unificação v0.4.
- `GET /comandos/{commandId}` devolve `Applied` com `Kind` e `ProposalId` somente se o ator ainda enxerga a proposta; caso contrário, `NotFound`.

Disputas que o desenho resolve: dois aceites finais simultâneos (lock de linha e `40001` no segundo); efetivação contra marcação comum, série ou proposta de alteração no mesmo intervalo (SSI e GiST); efetivação contra unificação (`FOR SHARE`/`FOR UPDATE` no cliente e leitura da projeção); efetivação contra saída de vínculo ou troca de proprietário (`FOR SHARE` em `Empresas`, leitura serializável de `VinculosEmpresa`/saídas); efetivação contra expiração do worker (lock de linha da proposta); recebimento F1 não se aplica antes da reserva existir.

## 9. Schema e migration especificados na v0.4

Migration aditiva `AddCompanyBookingExceptionProposals`, aplicada só a banco sintético na implementação. Nenhuma migration existente é reescrita.

### 9.1 `PropostasExcecaoAgenda` (`CompanyBookingExceptionProposal`)

| Coluna | Tipo | Regra |
| --- | --- | --- |
| `Id` | uuid PK | `<> 00000000-…` |
| `CompanyId` | uuid FK `Empresas` Restrict | |
| `ProfessionalId` | uuid FK `AspNetUsers` Restrict | |
| `MembershipId` | uuid FK `VinculosEmpresa` Restrict | |
| `CurrentInvitationId`, `RootInvitationId` | uuid FK `ConvitesEmpresa` Restrict | Acordo atual e raiz na criação |
| `OwnerIdAtCreation` | uuid FK `AspNetUsers` Restrict | |
| `SpaceId` | uuid FK `EspacosEmpresa` Restrict | |
| `ServiceId` | uuid FK `ServicosContextuais` Restrict | |
| `ServiceName` | varchar, mesmo limite de `ContextBooking.ServiceName` | |
| `DurationMinutes` | int | `> 0` |
| `Price` | mesma precisão de `ContextBooking.Price` | `>= 0`; não decide preço zero |
| `CustomerId` | uuid FK `ClientesContextuais` Restrict | Histórico, imutável |
| `IdentityCustomerId` | uuid FK `ClientesContextuais` Restrict | Projeção corrente |
| `Date`, `StartTime`, `EndTime`, `StartsAtUtc`, `EndsAtUtc`, `TimeZoneId` | como `ContextBooking` | `StartsAtUtc < EndsAtUtc` |
| `FinancialTermsState` | varchar(16) | `Known` ou `Unknown` |
| `PreviewDigest`, `FactsDigest` | char(64) | `~ '^[0-9A-F]{64}$'` |
| `ContractVersion` | varchar(32) | |
| `ConfirmSimultaneous` | boolean NOT NULL | Escolha explícita consentida; não altera configuração da empresa |
| `CreatedById`, `CreatedAtUtc` | uuid FK, timestamptz | |
| `Status` | varchar(24) | `AwaitingBoth`, `AwaitingProfessional`, `AwaitingOwner`, `Effective`, `Declined`, `Withdrawn`, `Expired`, `Invalidated` |
| `ProfessionalAcceptedAtUtc`, `OwnerAcceptedAtUtc` | timestamptz nulo | |
| `TerminalAtUtc`, `TerminalCausalAtUtc` | timestamptz nulo | |
| `TerminalReason` | varchar(48) nulo | Códigos de §7.2 |
| `BookingId` | uuid FK `AgendamentosContextuais` Restrict, nulo | Único quando não nulo |

`CHECK`s de coerência: `AwaitingBoth` ⇔ ambos os aceites nulos e sem terminal; `AwaitingProfessional` ⇔ só `OwnerAcceptedAtUtc`; `AwaitingOwner` ⇔ só `ProfessionalAcceptedAtUtc`; `Effective` ⇔ ambos os aceites, `BookingId` e `TerminalAtUtc` não nulos; demais terminais ⇔ `TerminalAtUtc` não nulo e `BookingId` nulo; `Expired` ⇒ `TerminalCausalAtUtc = StartsAtUtc`; `Invalidated` ⇔ `TerminalReason` não nulo.

Todos os terminais exigem TerminalAtUtc e TerminalCausalAtUtc não nulos. Expired tem causal=início e registro>=causal; outros terminais têm causal=registro<início. Aceites, quando presentes, são anteriores ao início. A projeção atualizada pela unificação preserva essas colunas.

Índices: `(CompanyId, Status, StartsAtUtc)`, `(ProfessionalId, Status, StartsAtUtc)`, `(StartsAtUtc)` parcial em estados aguardando (worker), `(CustomerId)` e `(IdentityCustomerId)` (inventário da unificação), único parcial `(BookingId)`. **Nenhuma** constraint de exclusão: a proposta não segura horário.

### 9.2 `DecisoesExcecaoAgenda` (`CompanyBookingExceptionDecision`)

Registro append-only de cada fato da proposta.

| Coluna | Regra |
| --- | --- |
| `Id` uuid PK; `ProposalId` FK Restrict | |
| `FactsDigest` char(64) NOT NULL | Digest imutável igual ao da proposta, incluindo decisões automáticas; CHECK hexadecimal maiúsculo |
| `Kind` varchar(24) | `Create`, `AcceptProfessional`, `AcceptCompany`, `Decline`, `Withdraw`, `Expire`, `Invalidate`, `Effectivate` |
| `ActorId` uuid nulo; `CommandId` uuid nulo; `PayloadHash` char(64) nulo | Obrigatórios nos cinco tipos de comando; nulos em `Expire`; `Invalidate`/`Effectivate` têm ator e nenhum comando próprio |
| `ActedAsProfessional`, `ActedAsOwner` bool | Papéis de parte observados no instante; `AcceptProfessional` ⇒ `ActedAsProfessional`; `AcceptCompany` ⇒ `ActedAsOwner` |
| `ObservedOwnerId`, `ObservedMembershipId`, `ObservedCurrentInvitationId`, `ObservedRootInvitationId` uuid nulos | Fatos lidos na transação; `AcceptCompany` ⇒ `ObservedOwnerId = ActorId` |
| `ObservedIdentityReviewId` uuid nulo, FK `RevisoesClientesSemelhantes` Restrict | Somente `Create`: revisão de identidade observada na criação, ou null se nenhuma. Outros Kind exigem null. Imutável; não é autoridade ou dado exibido. |
| `FromStatus`, `ToStatus` varchar(24) | |
| `ReasonCode` varchar(48) nulo | Só `Invalidate` |
| `CausalAtUtc`, `RecordedAtUtc` timestamptz | `Expire`: causal = `StartsAtUtc`; demais: causal = registro |
| `TriggeredByDecisionId` uuid FK nulo | `Effectivate` aponta o aceite final |

No aceite final, AcceptProfessional/AcceptCompany e Effectivate compartilham FromStatus aguardando e ToStatus=Effective, instante e digest; Effectivate aponta ao aceite final por TriggeredByDecisionId. São duas provas da mesma efetivação, sem estado intermediário inventado nem segunda transição terminal. No primeiro aceite, a decisão registra exatamente AwaitingBoth→AwaitingOwner/AwaitingProfessional. Create registra inserção AwaitingBoth.

Índices únicos: `(ActorId, CommandId)` parcial onde `CommandId` não nulo; `(ProposalId, Kind)` parcial para `Create`, `AcceptProfessional`, `AcceptCompany`, `Effectivate`; `(ProposalId)` parcial para os tipos terminais (`Decline`, `Withdraw`, `Expire`, `Invalidate`, `Effectivate`).

### 9.3 Triggers e Down

- `BEFORE UPDATE OR DELETE` em decisões: rejeita sempre.
- `BEFORE UPDATE` em propostas: colunas de fato imutáveis (todas exceto `Status`, aceites, terminais, `BookingId` e `IdentityCustomerId`); transições só a partir de estados aguardando, nos destinos de §6/§7; terminal imutável salvo atualização exclusivamente de `IdentityCustomerId` na composição da unificação, validada pela resolução PostgreSQL. Essa exceção não permite tocar nenhum outro campo terminal. `BEFORE DELETE`: rejeita.
- Constraint trigger `DEFERRABLE INITIALLY DEFERRED`: cliente, espaço, serviço e vínculo pertencem ao `CompanyId`, com `PersonalOwnerId` nulo no cliente; `IdentityCustomerId` igual à resolução de `CustomerId` pela relação de participantes. A função de projeção já existente para reservas/propostas é estendida para esta tabela, sem alterar seu comportamento nas demais. Na transição para `Effective`, a reserva coincide com empresa, profissional, espaço, `CustomerId`, serviço, intervalo, preço e duração do snapshot; existe exatamente uma decisão `Effectivate` e as duas de aceite, todas com o mesmo FactsDigest. Essa validação completa ocorre ao efetivar, não redefine os fatos em uma projeção terminal posterior. Uma remarcação/transferência aceita pelo fluxo existente pode mudar profissional/espaço/data/horário correntes da reserva. Proposta, decisões, raiz e snapshot financeiro M2 permanecem a prova da origem: nas consultas/projeções posteriores conferir vínculo único, contexto, CustomerId histórico/identidade resolvida, serviço/preço/duração e instante de criação estáveis, sem exigir que os campos remarcáveis atuais ainda coincidam com o intervalo/profissional/espaço originais. As proteções do fluxo de alteração continuam próprias; isso não concede transferência ou remarcação por uma rota M2. Na inserção de `Create`, a guarda SQL confere ObservedIdentityReviewId contra o participante corrente do cliente resolvido e o contexto da revisão; validações futuras não substituem essa observação histórica pelo estado atual. Toda decisão valida FK da proposta, digest, transição e observações de autoridade conforme Kind; fatos da proposta e digest são NOT NULL. Flags de simultaneidade da reserva precisam da escolha consentida e da prova de efetivação, nunca de payload livre.
- `Down` recusa executar se houver qualquer linha nas duas tabelas; vazio, remove só os objetos novos. Rollback de produção continua operação própria com backup.

### 9.4 Composição obrigatória com a unificação (v0.4)

`CustomerMergeOperations.ConfirmMergeAsync` e a prévia de unificação incluem `PropostasExcecaoAgenda` com `CustomerId = source`, em qualquer estado, no inventário e no `previewDigest`, e atualizam somente `IdentityCustomerId` dessas linhas na mesma transação, como já fazem com reservas e `BookingChangeProposals`. A unificação **não** grava estado M2, não bloqueia por proposta M2 pendente (não há GiST de cliente M2) e não reaproveita aceites. Somente proposta aguardando afetada fica `EffectiveStatus=Invalidated` na leitura e é materializada pelo próximo comando autorizado; terminais conservam todos os fatos e recebem apenas projeção. O digest da unificação inclui IDs, estado, snapshot/digest e decisões M2 ordenados deterministicamente, mesmo em terminais, sem incorporar nomes correntes como fatos históricos. Esta é a única alteração prevista em código de outra fatia e precisa ser composta pelo orquestrador.

## 10. Produtor de eventos de auditoria temporal

`AuditEvent.ResourceId` = ID da proposta (exceto `AgendamentoEmpresa.Criado`); `EmpresaId = CompanyId`; `Reason = null` sempre. Lado, raiz, versão e ligação à reserva ficam na decisão estruturada imutável, nunca em `Reason`. Cada evento é gravado na **mesma transação** do fato e da decisão.

| `Action` | Recurso | Ator / categoria | Pessoa afetada | Raiz no instante causal | Instante causal (`OccurredAt`) |
| --- | --- | --- | --- | --- | --- |
| `ExcecaoAgenda.Proposta` | Proposta | Criador: titular ou outra pessoa | `ProfessionalId` | `RootInvitationId` do snapshot, lida na transação | Registro |
| `ExcecaoAgenda.AceitaProfissional` | Proposta | Titular | `ProfessionalId` | `ObservedRootInvitationId` da decisão | Registro |
| `ExcecaoAgenda.AceitaEmpresa` | Proposta | Proprietário atual: outra pessoa, ou titular se acumula papéis | `ProfessionalId` | `ObservedRootInvitationId` lida na transação | Registro |
| `ExcecaoAgenda.Recusada` / `ExcecaoAgenda.Desistida` | Proposta | Parte | `ProfessionalId` | Observada na transação | Registro |
| `ExcecaoAgenda.Invalidada` | Proposta | Ator do comando que detectou | `ProfessionalId` | Snapshot; observada pode faltar justamente porque mudou | Detecção, não o instante desconhecido da mudança |
| `ExcecaoAgenda.Expirada` | Proposta | Sistema (`ActorId` nulo) | `ProfessionalId` | Snapshot; nenhuma observação no instante causal | `StartsAtUtc` (processamento em `RecordedAtUtc`) |
| `ExcecaoAgenda.Efetivada` | Proposta; reserva via `BookingId`/decisão | Autor do aceite final | `ProfessionalId` | Observada no aceite final | Registro |
| `AgendamentoEmpresa.SimultaneidadeConfirmada` | Reserva criada | Autor do aceite final | `ProfessionalId` | Prova M2 específica + snapshot financeiro corrente | Registro |
| `AgendamentoEmpresa.Criado` | Reserva criada | Autor do aceite final | `ProfessionalId` | Snapshot financeiro da reserva (classe já coberta pela auditoria profissional v1) | Registro |

Limites para o contrato consumidor (outra sessão):

- Nenhuma classe `ExcecaoAgenda.*` entra na whitelist automaticamente. O consumidor decide inclusão, prova exigida (proposta + decisão imutável + raiz) e rotulagem.
- `AgendamentoEmpresa.Criado` mantém a prova da v1. A ação adicional de simultaneidade só entra no consumidor pela prova M2 nominalmente aprovada; nenhuma reserva comum recebe ampliação por inferência.
- `ExcecaoAgenda.Expirada` é gravado depois do instante causal; paginação por `OccurredAt` desc pode receber evento novo com instante antigo. O consumidor não pode presumir chegada monotônica.
- Sem `ActorId` como prova isolada, sem backfill, sem valores financeiros e sem cliente em campos genéricos.

## 11. Interface

- O painel de prévia em `ContextCalendarPage.tsx` ganha seletor de cliente, reutilizando o seletor de clientes da marcação empresarial existente, e a ação “Propor exceção”, habilitada só com `canPrepareException=true`. Envia `previewDigest` e um `commandId` gerado no cliente e preservado até o resultado ser conhecido.
- Lista e detalhe de propostas mostram fatos, os dois lados, estado efetivo e só as ações de `AllowedActions`. Quem acumula papéis vê dois botões distintos. O texto deixa claro que a proposta não reserva horário e vence no início do atendimento.
- Resposta perdida/500/timeout: estado “resultado incerto” bloqueante, reconciliado por `GET /comandos/{commandId}` e pelo detalhe; não some com atualização da lista; sem retry automático.
- Trocar empresa, data, campo ou identidade descarta resultados anteriores; respostas atrasadas são ignoradas, como na prévia v0.1.
- Chamadas em módulo de API próprio, regras de estado/ação em módulo de domínio, sem trocar React nem acrescentar dependência de produção.

## 12. Plano de testes

Baseline antes do código: build Release e o recorte PostgreSQL de prévia M2, reservas, propostas, saídas, unificação e F1 na fonte de partida; mesmo recorte na candidata.

**Integração PostgreSQL real (banco sintético descartável):**

- Migration: Up a partir de banco preenchido; `CHECK`s, índices únicos parciais, triggers de imutabilidade e coerência de contexto atacados por SQL direto; Down recusado com linhas.
- Criação: papéis permitidos/negados, cliente fora do contexto/inativo/não visível, `Source` resolvido para sobrevivente, digest divergente, `canPrepareException=false`, payload com campo extra, replay e divergência de `commandId`.
- Aceites nas duas ordens; pessoa com papéis acumulados exigindo duas chamadas; `AgendaGerir` sem propriedade recebe 403 em `aceitar-empresa`; proprietário histórico após troca; `factsDigest` divergente; recusar pelo lado ainda não aceito; desistir antes de qualquer aceite e após primeiro aceite, nas duas ordens.
- Expiração: GET após `StartsAtUtc` sem nenhuma escrita (inventário antes/depois); worker materializa `OccurredAt = StartsAtUtc`; comando após o início materializa e responde 409; aceite exatamente no limite.
- Invalidação de identidade com relógio fixo/timestamps iguais e com precisão submicrossegundo: Source e Survivor incorporados depois da criação são detectados pela prova estrutural; proposta criada depois de uma unificação já concluída continua válida.
- Invalidação: cada código de §7.2, incluindo unificação concluída durante pendência (como `Source` e como `Survivor`) e emenda semanal com mesma raiz.
- **Disputa real com duas conexões e barreira:** dois aceites finais; efetivação × marcação comum, série, proposta de alteração/hold e outra proposta M2 no mesmo intervalo; efetivação × unificação; efetivação × saída aprovada; efetivação × worker de expiração; aceite × troca de proprietário. Cada caso prova um vencedor determinístico, o outro com 409 documentado e inventário sem escrita parcial.
- Classificação de SQLSTATE com exceções aninhadas (`DbUpdateException` → `PostgresException`) para `40001`, `40P01`, `23505` e `23P01`, inclusive no commit; reconciliação por `commandId` após rollback.
- Atomicidade: falha injetada após inserir a reserva e antes do commit não deixa proposta `Effective`, reserva, snapshot financeiro ou evento.
- Efetivação: reserva com preço/duração do snapshot mesmo após mudança no catálogo; captura financeira pela data; simultaneidade aceita explicitamente ou recusada, com configuração atual revalidada; eventos e decisões coerentes; F1 posterior funciona sobre a reserva.
- Efetivação seguida de remarcação/transferência aceita pelo fluxo existente: reserva corrente muda; proposta/aceites/raiz/digest/fatos de origem continuam íntegros e elegíveis à auditoria da raiz original autorizada. Unificação posterior muda somente projeções e não falha por comparar o horário atual ao original. Rejeitar divergência de contexto/cliente/serviço/preço/duração/instante de criação estáveis e corrupção dos fatos imutáveis.
- Igualdade exata POST/detalhe/lista/replay com relógio de precisão submicrossegundo (ADR-61).
- Isolamento: outra empresa, agenda particular e detalhes de impedimento sem vazamento; lista do profissional só com as próprias; cursor adulterado.

**Jornadas reais desktop e celular (runner isolado, API e PostgreSQL reais, titulares sintéticos exclusivos):** prévia → proposta → aceite empresa → aceite profissional → reserva visível na agenda; mesma pessoa com papéis acumulados; recusa e desistência; proposta expirada exibida sem ações; conflito no aceite final por reserva concorrente; resultado incerto reconciliado. Mocks não comprovam persistência; resultados pertencem ao SHA testado.

Gates: CI padrão, `/code-review` e `/security-review` (concorrência, criação contextual e autorização), formatador .NET, modelo EF sem drift, frontend build/Prettier/testes.

## 13. Limites de decisão e gates contratuais

Nenhuma pergunta adicional é indispensável à escrita mínima. Criador sem papel de parte não decide. Não há aviso de proposta nesta fatia; a lista apresenta os dois aceites. Efetivação conserva aviso de criação apenas em caixa local, na mesma política da reserva comum, sem habilitar envio externo. Simultaneidade §17.1 já aprovada é consumida, não reaberta. Política futura de canais/avisos de proposta continua fora do recorte.

A revisão final deve conferir: desistência sem aceite; FactsDigest persistido nas decisões; ações Create/Accept históricas provadas por transições imutáveis, sem exigir estado corrente inicial; preservação terminal na unificação; nominalidade e relógios iguais ao consumidor; replay após perda de acesso sem vazamento. CI documental não prova implementação dessas condições.

## 14. Fora desta versão

Hold ou reserva temporária, delegação do aceite empresarial, alteração do acordo recorrente, alteração de reserva confirmada (continua no fluxo de proposta de alteração), M3/M4, recebimentos/despesas/acertos, inclusão automática na auditoria profissional, comunicação externa, IA real, QA global, produção, credenciais e dados reais.

**Estado histórico na publicação inicial:** v0.4 proposta para revisão técnica; a implementação ainda não havia começado. **Acompanhamento corrente:** contrato aprovado na #73; implementação #82 integrada e evidências verificadas no [relatório do marco](../../evidencias/relatorio-parada-obrigatoria-2026-10-17.md). Aprovação contratual, integração e publicação são estados distintos.
