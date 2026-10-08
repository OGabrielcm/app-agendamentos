Fonte histórica: [a92f7ff / docs/fase-3-validacao.md](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/docs/fase-3-validacao.md). Texto/evidências pertencem ao contexto de origem; produto e procedimentos atuais estão no [índice](../../README.md). Os endereços locais foram reconciliados sem renovar o aceite da origem.

# Entrega da fase 3 — autenticação e cadastros

Data: 08/09/2026. Branch local: `feat/gabriel-auth-cadastros`.

A API agora autentica usuários, aplica permissões, administra cadastros e disponibilidade e permite consultar a agenda com isolamento de prestador. Não há frontend nem criação/cancelamento/reagendamento de reservas ou cálculo de horários nesta entrega. Alterações não enviadas ao remoto nesta rodada.

## Implementado

- Login por e-mail/senha com Identity, JWT HS256 de quatro horas e validação de emissor, audiência, assinatura, algoritmo e expiração.
- Verificação da versão da credencial em cada requisição; redefinir senha invalida tokens anteriores.
- Mensagens genéricas de credenciais inválidas, bloqueio após cinco falhas por 15 minutos e limite de login de 20 requisições/minuto/IP por processo.
- CLI `provision-user` e `reset-password`, com senha oculta/stdin e sem cadastro público; provisionamento repetido preserva conta e senha.
- Cadastro, consulta, edição, inativação e exclusão de clientes, prestadores e serviços, conforme histórico e reservas futuras.
- Consulta da agenda: atendente acessa o conjunto; prestador acessa somente seu vínculo. Filtro de outro profissional é rejeitado.
- Disponibilidade por serviço/dia, com validação de janela e cancelamento atômico dos agendamentos futuros afetados; retorno da lista de contato.
- DTOs explícitos, rejeição de campos extras, horários HH:mm e envelope de erros padronizado.
- Unidade de trabalho Serializable, contexto novo por tentativa e até três tentativas para falhas de serialização/deadlock, incluindo falha no commit.
- Migration UniqueUserEmail aplicada localmente, preservando a migration inicial. E-mail normalizado é único.

A leitura de agenda comprova o isolamento de acesso. A cascata acompanha o cadastro de disponibilidade para que essa rota seja segura com reservas existentes. A integração com novas reservas concorrentes continua na fase 4.

## Evidências

| Verificação | Resultado |
|---|---|
| Build Release com warnings como erros | Aprovado |
| Testes unitários | 11 aprovados |
| Testes de integração com PostgreSQL | 53 aprovados |
| Total | 64 aprovados; zero falhas/ignorados |
| Restore --locked-mode e formatação | Aprovados |
| Modelo versus migrations | Sem alterações pendentes |
| Migration no banco de desenvolvimento | UniqueUserEmail aplicada; nenhum e-mail duplicado encontrado antes da aplicação |
| Consulta de vulnerabilidades NuGet | Nenhum pacote vulnerável apontado pelas fontes consultadas |
| CLI + HTTP/Kestrel em banco temporário | Aprovado; banco removido após a verificação |

TRX locais: `TestResults/phase3-verified`, ignorados pelo Git. O teste por linha de comando provou criação idempotente, login com a senha criada, CRUD autorizado, resposta 403 ao prestador, consulta da própria agenda e revogação após reset. Credenciais desse teste eram efêmeras e não foram publicadas.

Durante a verificação, o teste concorrente real revelou que a exceção de serialização vinha encapsulada em dois níveis pelo provider. O tratamento foi corrigido para percorrer a cadeia; depois disso, concorrência real, falha no commit, rollback e esgotamento passaram. O teste de audiência inválida também foi corrigido para não carregar a audiência válida herdada junto da incorreta. Não foram relaxadas as garantias para obter aprovação.

## Qualidade do código desta fase

**8,5/10 — Bom. Confiança alta para o comportamento local exercitado.**

| Critério | Nota | Peso |
|---|---:|---:|
| Correção e requisitos da fase | 9,0 | 25% |
| Clareza e intenção | 8,0 | 20% |
| Coesão e simplicidade | 8,0 | 15% |
| Acoplamento e arquitetura | 8,5 | 15% |
| Testes e testabilidade | 9,0 | 15% |
| Erros, validação e segurança | 8,5 | 10% |

Média ponderada 8,525, arredondada para 8,5. Não foram identificados bloqueadores remanescentes para esta fase. A avaliação não afirma que o produto inteiro está pronto.

**Observações para continuidade:** o limitador é por processo e usa o IP da conexão; revisar proxies confiáveis/escala e HTTPS antes da publicação. A conferência de SecurityStamp faz uma consulta de conta por requisição. Cadastros permanecem sem paginação no volume pequeno definido pelo MVP. O procedimento administrativo só existe para o operador do ambiente.

## Documentação e limites

Comandos de criação/recuperação e explicação do JWT estão em `docs/auth.md`; contratos em `docs/api.md`; decisões em ADR-14. README e arquitetura foram reconciliados com o código.

CI remoto não executado para esta branch, pois ela ainda não foi publicada. Windows, frontend e hospedagem não foram validados. Não há proteção de overlap nem comandos mutáveis de reserva nesta fase. A matriz global do produto permanece parcialmente pendente, inclusive cenários de UI e concorrência entre criação de reserva e alterações de disponibilidade.

**Próxima fase:** núcleo de agendamento — horários livres, exclusões de overlap, criação, cancelamento, reagendamento e conclusão. Iniciar somente após liberação de Gabriel.
