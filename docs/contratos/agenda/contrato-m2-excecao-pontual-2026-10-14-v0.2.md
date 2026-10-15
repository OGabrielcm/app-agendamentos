# M2 — escrita da exceção pontual fora do acordo empresarial

**Versão proposta:** v0.2, 14/10/2026. **Maturidade:** regras de produto aprovadas; contrato técnico em revisão; não implementado.

O [contrato readonly v0.1](contrato-m2-excecao-pontual-2026-10-07.md) permanece histórico e inalterado. A nova versão adiciona escrita; não afirma que API, UI, auditoria ou banco já a implementam.

## Regra de produto aprovada

Criar um atendimento empresarial pontual fora do acordo aceito atual exige dois aceites explícitos: do profissional do acordo atual e do proprietário atual da empresa. Somente o proprietário atual aceita pela empresa. `AgendaGerir`, papel financeiro, delegação e propriedade passada não substituem esse aceite.

A proposta vence no início do atendimento. Enquanto aguarda os dois aceites, não segura horário, não cria hold e não constitui reserva. Qualquer uma das partes pode desistir livremente antes da efetivação. São decisões adotadas em 14/10/2026 para fechar as perguntas abertas no contrato readonly v0.1.

## Proposta de contrato técnico — sujeita a revisão

### Fatos e estados

A proposta registra um snapshot versionado dos fatos que ambos aceitam: empresa, cliente contextual, profissional/vínculo/acordo atual e raiz, serviço, espaço, intervalo/fuso, preço/duração prospectivos e autor/instante. O servidor obtém esses valores e revalida referências; o cliente não escolhe proprietário, preço, duração, papel ou estado.

| Estado proposto | Semântica |
| --- | --- |
| `AwaitingBoth` | Proposta criada, nenhum aceite; não bloqueia disponibilidade. |
| `AwaitingProfessional` | Proprietário atual aceitou os fatos, profissional ainda não. |
| `AwaitingOwner` | Profissional aceitou os fatos, proprietário atual ainda não. |
| `Effective` | Dois aceites e revalidação final; booking e snapshots foram criados atomicamente. |
| `Declined` | Participante recusou antes de efetivar. |
| `Withdrawn` | Participante desistiu livremente antes de efetivar. |
| `Expired` | `now >= startsAtUtc` sem efetivação. |
| `Invalidated` | Fato/autoridade mudou, exigindo proposta nova e aceites novos. |

`Effective`, `Declined`, `Withdrawn`, `Expired` e `Invalidated` são terminais desta proposta. Aceite é válido somente se `now < startsAtUtc`. Troca de proprietário invalida proposta pendente; aceite do proprietário anterior fica no histórico e não autoriza a empresa agora. A mesma regra impede reaproveitar aceite se profissional, acordo/raiz ou outro fato imutável tornar a proposta antiga.

### Autoridade e API

Consultar, propor, decidir e desistir exigem conta/sessão válidas e acesso contextual atual. O aceite profissional revalida que o ator é o profissional do vínculo/acordo aceito atual. O aceite empresarial consulta e revalida `Empresa.ProprietarioId` na operação; não aceita grant, `ownerId`, `actorId`, lado ou `approvedBy` do payload.

Rotas explícitas como `POST /{proposalId}/aceitar-profissional` e `POST /{proposalId}/aceitar-empresa` são uma proposta técnica para expressar cada lado, inclusive quando uma pessoa acumula papéis; qualquer alternativa deve manter duas ações explícitas e autorização independente de cada uma. Criação, aceite, recusa e desistência usam `commandId` idempotente e request vinculado à versão dos fatos.

O preview readonly v0.1 **não retorna `previewDigest`**. O contrato de escrita precisa escolher entre acrescentar esse campo opaco novo à prévia ou aceitar opções explícitas e reler integralmente os fatos ao criar. Um digest nunca é autorização, hold ou substituto da revalidação. Essa escolha é técnica, não uma decisão de produto aprovada.

### Expiração, concorrência e atomicidade

GET de detalhe permanece readonly: para proposta pendente com `now >= startsAtUtc`, devolve `Expired` como estado efetivo calculado sem escrever linha nem auditoria. Um worker/comando pode materializar `Expired` e evento atomicamente; instante causal é `startsAtUtc`, distinto do instante de processamento. Todo aceite rejeita o limite `now >= startsAtUtc`.

No aceite final, uma transação serializável revalida autoridade, profissional, vínculo/raiz, identidade do cliente, serviço/espaço, direitos/cota, proposta e conflitos de profissional/espaço, reserva, série e hold vigente. Se um fato de domínio tornar a proposta inviável, pode-se gravar `Invalidated` e evento em transação consistente sem booking e então responder conflito. Falha de serialização/infraestrutura antes de commit exige rollback integral. Se a confirmação do commit for incerta, reconciliar pelo ID/`commandId` antes de decidir sucesso ou retry; não presumir commit nem rollback. Se ainda válida, criar booking, snapshots e evento de efetivação na mesma transação; não permitir escrita parcial.

### Composição que deve preceder a implementação

Fechar no contrato do Dev os DTOs de criação, detalhe/reconciliação e comandos: incluir `commandId` e cliente contextual na criação, não contar criação como aceite, não receber autoridade/valor/estado do cliente. Criação usa os papéis já permitidos pela v0.1; aprovações continuam exclusivas de cada lado. GET por ID e consulta por comando conservam autorização atual para reconciliar resposta incerta.

Registrar no snapshot IDs histórico e corrente do cliente; mudança da identidade enquanto pendente não pode retargetear fatos aceitos. A composição com a unificação deve invalidar/rejeitar o snapshot obsoleto serializavelmente, sem reaproveitar aceite nem reescrever a referência histórica. Definir testes de disputa merge/aceite antes de aprovar a implementação. Proposta e decisões por lado são imutáveis, com autor, autoridade observada, instante, versão e raiz; chave idempotente é vinculada a ator/operação/recurso/payload canônico. O Down não apaga propostas/decisões persistidas.

`AuditEvent` aponta à proposta por `ResourceId`; lado, versão, raiz e ligação ao booking ficam nos registros estruturados imutáveis, sem dados financeiros ou privados em `Reason`. O instante causal da expiração continua separado do processamento. Esses pontos são critérios da revisão técnica, não novas perguntas de produto.

### Auditoria e dependências

Registrar criação, aceite por lado, recusa, desistência, expiração, invalidação e efetivação junto ao fato transacional, preservando ator, lado, proposta/versão, raiz temporal e vínculo proposal→booking quando efetivada. A inclusão desses eventos na auditoria/consulta profissional exige contrato consumidor temporal revisado; a matriz PR #63 sozinha não amplia a whitelist.

M2 não modifica acordo recorrente nem atendimento confirmado, não cria acesso à agenda privada, não calcula recebimentos/despesas/acertos e não envia comunicação externa. Sem IA real, e-mail externo, QA global, custos, produção, credenciais ou dados reais.

## Dependências a resolver no contrato da fatia

- Aprovar API final e forma de vincular criação à prévia sem presumir que v0.1 já expõe digest.
- Integrar unificação #62 e qualquer contrato produtor/consumidor temporal necessário à cobertura profissional, sem tratar a PR #63 como autorização automática.
- Implementar e verificar a escrita em PostgreSQL sintético, com revalidação e testes proporcionais antes de qualquer alegação de integração.
