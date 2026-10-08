# Autenticação e contas

Identity/JWT continuam depois do corte do protótipo v1. A evolução E2 acrescentou gestão de contas e sessão de navegador; detalhes atuais em [contas-e-sessoes.md](contas-e-sessoes.md). Os procedimentos CLI abaixo continuam disponíveis para bootstrap/recuperação operacional. Não há cadastro público livre ou refresh token armazenado no navegador.

## Como funciona

O operador cria uma conta pelo procedimento administrativo. A senha é processada pelo ASP.NET Core Identity e armazenada como hash com salt, nunca em texto simples. `POST /api/auth/login` recebe e-mail/senha e devolve um token assinado HS256 válido por quatro horas.

JWT assinado não é um documento criptografado: seu conteúdo pode ser lido. A assinatura impede alterar claims sem invalidar o token. Quem obtiver o token pode utilizá-lo até expirar ou ser revogado; não colocar senha/hash no payload nem registrar o token em logs.

Claims: `sub` identifica a pessoa; `manageUsers` marca o gestor de contas do sistema; `iss`/`aud` identificam emissor/destino; `nbf`/`exp` delimitam validade; `iat` registra emissão; `jti` diferencia tokens; `sst` permite comparar a versão da credencial com o SecurityStamp atual do Identity. A API verifica assinatura, HS256, emissor, audiência, validade, existência da conta, acesso e versão de credencial. Uma pessoa só ganha funções de empresa por propriedade/vínculo e permissão conferidos no banco. Reset de senha revoga tokens anteriores.

`Authorization: Bearer <token>` acompanha chamadas protegidas. Cada pessoa administra sua atuação particular; a empresa é autorizada pelas funções do vínculo ativo. Gestão global de contas usa `CanManageUsers` e não dá acesso automático à agenda de outras empresas. As permissões são aplicadas no servidor; esconder botões não substitui autorização. Ver [api.md](api.md).

## Configuração

Carregar o `.env` local conforme README. `Jwt__Key` deve ser aleatória, com pelo menos 32 bytes de texto UTF-8; gere com `openssl rand -hex 32`. `Jwt__Issuer` e `Jwt__Audience` são obrigatórios. Placeholders são rejeitados. Nunca publicar `.env`, connection string ou chave real. Trocar a chave também invalida tokens emitidos anteriormente.

JWT permanece em memória. Na E2, uma sessão opaca em cookie HttpOnly permite restaurá-lo após recarga, sem estender a validade absoluta. Ver ADR-19.

## Criar a primeira conta

Depois de aplicar as migrations, com as variáveis carregadas e build Release atualizado:

```bash
dotnet run --project backend/Agendamentos.Api -c Release --no-build -- provision-user --email pessoa@example.test --nome "Pessoa local"
```

Endereço/nome acima são exemplos: substitua pelos dados da conta pretendida. O terminal solicita senha com entrada oculta; não passe a senha por argumento de comando. A política do Identity exige pelo menos 12 caracteres, com maiúscula, minúscula, número e caractere especial. O comando retorna o ID, sem senha ou hash, e não inicia o servidor HTTP.

Repetir com o mesmo e-mail e nome preserva a conta e não solicita nova senha. Se os dados divergirem, o comando falha sem alterar a conta. O e-mail normalizado é único no banco. Nenhuma conta é criada automaticamente ao iniciar a API. O responsável concede a gestão global com `grant-account-admin --email EMAIL` depois de confirmar o primeiro acesso.

Uma pessoa pode atuar como profissional em uma empresa mediante convite e aceite de vínculo empresarial. A conta não precisa de um cadastro `Prestador` ou papel global. Cliente não possui conta. Convites de acesso à conta continuam disponíveis na interface/API somente ao gestor autorizado.

Publicado para teste interno em `681e9e5`: o proprietário pode convidar alguém **sem conta** para sua empresa por um link vinculado ao acordo. Esse link cria apenas uma conta pendente, sem `CanManageUsers`; a pessoa vê horários e função antes de definir senha, entra e aceita ou recusa o vínculo separadamente. Um e-mail já cadastrado nunca recebe link empresarial para redefinir senha. O compartilhamento ainda é manual e não verifica o e-mail; [contrato e limites](empresas/sdd-v2-cadastro-pelo-convite.md).

## Recuperar acesso

O operador do ambiente pode redefinir explicitamente a senha:

```bash
dotnet run --project backend/Agendamentos.Api -c Release --no-build -- reset-password --email atendente@example.test
```

A nova senha usa a mesma entrada oculta. Identity altera o hash/SecurityStamp, desbloqueia a conta e os tokens anteriores passam a ser recusados. Repetir o provisionamento não é recuperação de senha.

Automação controlada pode fornecer a senha por stdin, sem echo e sem gravá-la em scripts, arquivos versionados ou logs. Os testes usam somente credenciais efêmeras. Qualquer acesso ao procedimento pressupõe permissão do operador ao ambiente/banco; ele não é disponibilizado via HTTP.

## Falhas e limites

- E-mail desconhecido, senha incorreta ou conta temporariamente bloqueada: mesma resposta 401 `CREDENCIAIS_INVALIDAS`.
- Cinco falhas de senha bloqueiam a conta por 15 minutos; recuperação administrativa é explícita.
- Login tem limite de 20 requisições por minuto por IP, por processo, sem fila; excesso retorna 429 `TENTATIVAS_EXCEDIDAS` com Retry-After.
- Token ausente/expirado/alterado/revogado: 401 `NAO_AUTENTICADO`, sem redirecionar para HTML.
- Conta autenticada sem permissão: 403 `ACESSO_NEGADO`.

O limitador usa o endereço da conexão e não confia diretamente em X-Forwarded-For fornecido pelo cliente. Antes de publicar atrás de proxy ou com múltiplas instâncias, configurar proxies confiáveis e revisar o limite para o ambiente. A instalação Railway/Vercel está descrita em operacao.md; a configuração de E2 ainda deve ser validada no domínio publicado.

Referências técnicas: [validação JWT no ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-jwt-bearer-authentication?view=aspnetcore-10.0) e [middleware de rate limiting](https://learn.microsoft.com/en-us/aspnet/core/performance/rate-limit?view=aspnetcore-10.0). O modelo de emissão própria segue o escopo fechado de treinamento acordado no projeto; uma eventual evolução para produto público exige reavaliar o desenho de identidade.
