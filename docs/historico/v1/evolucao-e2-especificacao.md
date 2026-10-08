Fonte histórica: [a92f7ff / docs/evolucao-e2-especificacao.md](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/docs/evolucao-e2-especificacao.md). Texto/evidências pertencem ao contexto de origem; produto e procedimentos atuais estão no [índice](../../README.md). Os endereços locais foram reconciliados sem renovar o aceite da origem.

# E2 — contrato de implementação

Decisões técnicas dentro do plano autorizado. Implementação pendente.

## Permissão e contas

Preservar Atendente/Prestador. Adicionar permissão independente de gestão de contas, inicialmente concedida à conta responsável de Gabriel por CLI. Nenhum atendente existente recebe essa permissão automaticamente. Conta habilitada é independente de profissional ativo.

Gestor lista contas, cria convite vinculado ao profissional quando aplicável, bloqueia/desbloqueia e gera recuperação. Convite/recuperação são links temporários, de uso único, apresentados somente ao gestor para compartilhar pelo canal escolhido. Não enviar mensagens ou contratar provedor de e-mail. O usuário escolhe a própria senha; o gestor não vê senhas existentes.

Proteger o último gestor habilitado. Bloqueio, alteração de permissão e recuperação revogam credenciais anteriores. Campos e listas não expõem hashes, tokens ou stamps.

## Sessão de navegador

Preservar JWT para clientes da API. Adicionar sessão revogável no banco, identificada por cookie HttpOnly com segredo aleatório e somente hash no banco; validade absoluta inicial de quatro horas, alinhada ao MVP. Recuperar sessão ao atualizar página e encerrá-la no logout.

Usar API sob /api na mesma origem da interface publicada, via encaminhamento Vercel para Railway. Isso evita depender de cookies entre sites distintos. Cookie Secure na publicação, com configuração explícita local para HTTP. SameSite=Strict, Path=/api. Requisições que usam cookie e alteram estado exigem cabeçalho próprio e origem autorizada; CORS é exato. Não persistir JWT em localStorage/sessionStorage.

A validação da sessão consulta conta habilitada e versão da credencial. Senha redefinida ou conta bloqueada deixa a sessão inválida imediatamente. A resposta de restauração não estende a validade absoluta sem nova autenticação.

## Critérios de prova

- Gestor cria conta convidada; link expira, só funciona uma vez e permite definir senha.
- Usuário sem permissão recebe 403 no servidor, inclusive requisição manual.
- Conta bloqueada não entra e tokens/sessões anteriores deixam de funcionar.
- Profissional inativo ainda pode consultar seu histórico se a conta estiver habilitada.
- Duas tentativas concorrentes de consumir link resultam em um único uso.
- Duas mudanças concorrentes não removem o último gestor.
- Recarga mantém acesso durante validade; logout revoga a sessão; expiração exige login.
- Requisição cross-origin indevida não altera dados com cookie.
- Funciona no localhost e por HTTPS na origem publicada; não inferir funcionamento público de testes locais.
