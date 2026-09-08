# Autenticação e contas — fase 3

Implementado em 08/09/2026. API interna de treinamento com Identity e JWT próprio conforme ADR-05/14. Não há cadastro público, tela de contas ou refresh token.

## Como funciona

O operador cria uma conta pelo procedimento administrativo. A senha é processada pelo ASP.NET Core Identity e armazenada como hash com salt, nunca em texto simples. `POST /api/auth/login` recebe e-mail/senha e devolve um token assinado HS256 válido por quatro horas.

JWT assinado não é um documento criptografado: seu conteúdo pode ser lido. A assinatura impede alterar claims sem invalidar o token. Quem obtiver o token pode utilizá-lo até expirar ou ser revogado; não colocar senha/hash no payload nem registrar o token em logs.

Claims: `sub` identifica a conta; `papel` é Atendente/Prestador; `prestadorId` vincula o profissional quando houver; `iss`/`aud` identificam emissor/destino; `nbf`/`exp` delimitam validade; `iat` registra emissão; `jti` diferencia tokens; `sst` permite comparar a versão da credencial com o SecurityStamp atual do Identity. A API verifica assinatura, HS256, emissor, audiência, validade, existência da conta, papel e versão de credencial. Reset de senha revoga tokens anteriores.

`Authorization: Bearer <token>` acompanha chamadas protegidas. Atendente administra cadastros; Prestador lê somente sua agenda. As permissões são aplicadas no servidor; esconder botões não substitui autorização. A matriz está em [api.md](api.md).

## Configuração

Carregar o `.env` local conforme README. `Jwt__Key` deve ser aleatória, com pelo menos 32 bytes de texto UTF-8; gere com `openssl rand -hex 32`. `Jwt__Issuer` e `Jwt__Audience` são obrigatórios. Placeholders são rejeitados. Nunca publicar `.env`, connection string ou chave real. Trocar a chave também invalida tokens emitidos anteriormente.

Nesta fase o cliente usa o token em memória para testes; a decisão de armazenamento no frontend continua na fase 5. HTTPS e configuração dos proxies/domínios do ambiente externo entram antes da publicação.

## Criar o primeiro atendente

Depois de aplicar as migrations, com as variáveis carregadas e build Release atualizado:

```bash
dotnet run --project backend/Agendamentos.Api -c Release --no-build -- provision-user --email atendente@example.test --nome "Atendente local" --papel Atendente
```

Endereço/nome acima são exemplos: substitua pelos dados da conta pretendida. O terminal solicita senha com entrada oculta; não passe a senha por argumento de comando. A política do Identity exige pelo menos 12 caracteres, com maiúscula, minúscula, número e caractere especial. O comando retorna o ID, sem senha ou hash, e não inicia o servidor HTTP.

Repetir com o mesmo e-mail, nome, papel e vínculo preserva a conta e não solicita nova senha. Se os dados divergirem, o comando falha sem alterar a conta. O e-mail normalizado é único no banco. Nenhuma conta é criada automaticamente ao iniciar a API.

## Criar conta de prestador

Primeiro, o atendente cadastra o prestador pela API e obtém seu ID. Depois, o operador do ambiente executa:

```bash
dotnet run --project backend/Agendamentos.Api -c Release --no-build -- provision-user --email prestador@example.test --nome "Prestador local" --papel Prestador --prestador-id UUID_DO_CADASTRO
```

Substitua os exemplos e UUID. Cliente não possui conta. Não há endpoint para atribuir papéis ou provisionar usuários remotamente.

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

O limitador usa o endereço da conexão e não confia diretamente em X-Forwarded-For fornecido pelo cliente. Antes de publicar atrás de proxy ou com múltiplas instâncias, configurar proxies confiáveis e revisar o limite para o ambiente. Não há infraestrutura externa configurada nesta entrega.

Referências técnicas: [validação JWT no ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-jwt-bearer-authentication?view=aspnetcore-10.0) e [middleware de rate limiting](https://learn.microsoft.com/en-us/aspnet/core/performance/rate-limit?view=aspnetcore-10.0). O modelo de emissão própria segue o escopo fechado de treinamento acordado no projeto; uma eventual evolução para produto público exige reavaliar o desenho de identidade.
