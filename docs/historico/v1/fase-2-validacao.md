Fonte histórica: [a92f7ff / docs/fase-2-validacao.md](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/docs/fase-2-validacao.md). Texto/evidências pertencem ao contexto de origem; produto e procedimentos atuais estão no [índice](../../README.md). Os endereços locais foram reconciliados sem renovar o aceite da origem.

# Entrega da fase 2 — base executável

Data: 08/09/2026. Branch local: `feat/gabriel-base-executavel`.

A base local foi implementada: solution/API .NET, PostgreSQL, entidades/Identity, migration inicial, testes e CI. Não há login, CRUD, frontend ou regras de agendamento implementados nesta fase. Nenhuma alteração foi publicada no GitHub ou em hospedagem externa.

## O que foi entregue

- SDK 10.0.400; EF Core/Identity/EF CLI 10.0.11; Npgsql EF 10.0.3; PostgreSQL 18.6; dependências transitivas travadas em lockfiles.
- Três projetos: API, testes unitários e integração com xUnit/Testcontainers.
- Seis entidades do contrato, enums, campos ativo/inativo e modelo de usuário Identity sem hash próprio paralelo.
- Migration InitialCreate com tabelas, FKs restritivas de domínio, checks de duração, preço, janela, minutos, status e vínculo do usuário; janela única por serviço/dia.
- Compose com volume persistente, porta apenas em loopback e btree_gist. Configuração local com segredos aleatórios no .env ignorado; exemplo sem segredos reais.
- Health checks de processo e banco/schema. Inicialização não aplica migrations automaticamente e exige conexão/fuso configurados.
- Workflow de CI com restore travado, formatação, build, testes e comparação modelo/migration; sem deploy.
- README com setup, verificação, variáveis de ambiente e parada do ambiente.

## Verificações realizadas

| Verificação | Resultado |
|---|---|
| Build Release | Passou, sem avisos ou erros |
| Restore com --locked-mode | Passou |
| Formatação --verify-no-changes | Passou |
| Testes unitários | 6 aprovados, nenhum ignorado |
| Integração em PostgreSQL real | 18 aprovados, nenhum ignorado |
| Migration no banco local | 20260908113935_InitialCreate aplicada |
| Modelo versus migration | Sem mudanças pendentes |
| Extensão no banco local | btree_gist confirmada |
| HTTP local /health/live e /health/ready | Healthy em ambas |
| Pacotes vulneráveis, incluindo transitivos | Nenhum apontado pelas fontes NuGet consultadas |
| Segredos locais nos arquivos versionáveis | Nenhum encontrado; .env ignorado |

Os arquivos TRX estão em TestResults/verified no repositório local e são ignorados pelo Git. Resultados anteriores que falharam não foram contabilizados como sucesso. O teste de preservação do histórico foi corrigido para exercer a FK no banco em vez de ser interceptado pelo rastreador do EF e para validar o SQLSTATE 23001 de ON DELETE RESTRICT no PostgreSQL 18, junto ao nome da constraint e à permanência da reserva. A tabela oficial distingue [restrict_violation de foreign_key_violation](https://www.postgresql.org/docs/18/errcodes-appendix.html).

## Avaliação do código desta fase

**Qualidade: 8,6/10 — Bom. Confiança: alta para a base local testada.**

| Critério | Nota | Peso |
|---|---:|---:|
| Correção e requisitos da fase 2 | 9,0 | 25% |
| Clareza e intenção | 8,5 | 20% |
| Coesão e simplicidade | 9,0 | 15% |
| Acoplamento e arquitetura | 8,0 | 15% |
| Testes e testabilidade | 8,5 | 15% |
| Erros, validação e segurança deste escopo | 8,0 | 10% |

Média ponderada 8,575, arredondada para 8,6. Esta nota não avalia o produto completo. Não foi identificado bloqueador para a fase 2. As limitações abaixo não são funcionalidades entregues.

## Limitações e continuidade

- O workflow ainda não executou no GitHub; seus comandos foram verificados localmente. A publicação da branch não foi feita.
- Windows e ambiente hospedado não foram testados. A validação local ocorreu no macOS com PostgreSQL em Docker.
- Schema não substitui validações de negócio: cadastro com futuras reservas, autorização, horários livres, reagendamento, cascata e transações Serializable ainda serão implementados nas fases 3/4.
- Exclusões de overlap entram na fase 4. Não há endpoint mutável de agenda nesta base.
- A API local não tem interface visual; as únicas rotas existentes são health checks. Contratos de negócio permanecem no SDD/docs/api.md.
- O PDF de requisitos continua sendo a versão anterior, sinalizada nos documentos.

**Próxima fase proposta:** autenticação JWT, provisionamento administrativo de contas, autorização por papel/vínculo e cadastros. Aguardar liberação de Gabriel antes de iniciá-la.
