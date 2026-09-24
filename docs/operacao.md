# Operação e publicação

## Arquitetura de hospedagem

Frontend estático na Vercel; API .NET em Docker no Railway; PostgreSQL 18.6 em serviço privado com volume persistente. Não há porta pública do banco. Configuração parcial da API em .railway/railway.ts usa o SDK Railway; ela preserva banco/volume existentes. Segredos são configurados no provedor, nunca no repositório.

Este procedimento descreve a aplicação já publicada. A v2 da PR #17 ainda não foi migrada nem publicada; seu merge, migração de produção e deploy têm revisão e decisão separados.

## Configuração da API

- ConnectionStrings__Default: conexão à rede privada do PostgreSQL.
- Agenda__TimeZoneId: fuso IANA da unidade (instalação atual: America/Fortaleza).
- Jwt__Key, Jwt__Issuer, Jwt__Audience: chave aleatória e identificadores da autenticação.
- Cors__AllowedOrigins__0: origem HTTPS exata da interface, sem barra final.
- AllowedHosts: domínio da API e healthcheck.railway.app, além de localhost para diagnóstico interno.
- PORT: porta exposta pela plataforma. A aplicação a respeita e não depende de porta local fixa.
- Session__SecureCookie: `true` na publicação HTTPS; `false` apenas em QA local HTTP.
- Assistant__Enabled: `false` no ambiente publicado enquanto a IA permanecer somente local.

CORS não aceita wildcard, origem HTTP externa ou caminho e só permite credenciais de origens exatas. Na publicação, a Vercel encaminha `/api` ao Railway para que o navegador use a mesma origem. O JWT fica em memória; o cookie `AgendaSession` é HttpOnly, Secure e SameSite=Strict e restaura a sessão após recarga. A Vercel aplica CSP, bloqueio de frames, HSTS, nosniff e Referrer-Policy. Proxies confiáveis e limites devem ser revistos se o tráfego ou a topologia crescerem; o limitador de login usa o endereço da conexão e não confia em cabeçalho enviado diretamente pelo cliente. Ver [contas e sessões](contas-e-sessoes.md).

## Publicar ou atualizar

1. Executar build, testes do backend e regressão de interface. Não publicar com falhas obrigatórias.
2. Na raiz, `npm ci` instala o SDK de infraestrutura. Autenticar a CLI Railway, vincular o projeto correto e revisar `npm run infra:plan` antes de aplicar.
3. `npm run infra:apply` configura Docker, health check e pre-deploy da API. Nunca confirmar um plano destrutivo sobre banco/volume sem revisão específica.
4. Enviar a API com `npx @railway/cli@5.49.6 up --service api`. O pre-deploy executa `dotnet Agendamentos.Api.dll migrate`; falha interrompe a publicação. /health/ready precisa responder 200.
5. No frontend, manter `VITE_API_BASE_URL` ausente ou vazio na Vercel para usar `/api` na mesma origem; conferir o encaminhamento sem cache em `frontend/vercel.json` e publicar com `vercel --prod`. Usar Node 22 e o lockfile. Não colocar token JWT/chave/conexão em variáveis VITE_.
6. Validar o domínio canônico publicado: login, restauração após recarga, encerramento da sessão, permissões, criação, conflito, cancelamento e agenda. Confirmar que o cookie Secure pertence ao domínio da interface e que `/api` não é armazenado em cache. A URL de preview não substitui a URL de produção no CORS.

Para a v2, parar antes da migração da base publicada: conferir revisão da PR, backup atualizado, reconciliação dos dados legados, proteção de conflito entre agendas e ensaio isolado. O [inventário de integração](revisao-integracao-v2.md) registra as pendências; não usar este roteiro do MVP como autorização de deploy da v2.

## Contas

Provisionar e recuperar contas conforme docs/auth.md. No ambiente remoto, executar a CLI dentro do serviço da API usando Railway SSH. A senha é enviada pela entrada oculta/stdin, sem argumento nem log. A conta inicial usa o e-mail fornecido pelo responsável e senha gerada entregue separadamente, fora do Git.

## Logs e saúde

/health/live confirma processo; /health/ready confirma conexão e migrations. O health check do Railway é uma barreira de publicação, não um monitor contínuo. Consultar logs com a CLI vinculada ao serviço correto. Nunca habilitar log de dados sensíveis nem publicar tokens, connection strings ou dumps em logs/artefatos de CI.

Na branch de revisão v2, uma falha interna registra apenas o tipo da exceção e o SQLSTATE do PostgreSQL, se houver. Para investigar um 500 de concorrência, compare esses campos com as respostas e o estado do banco; a mensagem bruta da exceção não deve aparecer no log nem na resposta ao cliente. Esta instrumentação ainda não está publicada.

## Backup e recuperação

Usar pg_dump em formato custom no serviço PostgreSQL e baixar o arquivo por canal autenticado. Guardar com acesso restrito, checksum e data. Validar pg_restore em banco descartável antes de depender do backup. Não restaurar sobre a base ativa sem uma decisão explícita de recuperação.

Comandos de referência dentro do serviço: `pg_dump -U agendamentos -d agendamentos -Fc -f /tmp/agendamentos-backup.dump`. Para restauração em banco isolado: `pg_restore --exit-on-error --no-owner --no-privileges -U agendamentos -d BANCO_DESCARTAVEL backup.dump`.

A atualização normal não apaga volume. Voltar a uma imagem anterior só é seguro quando compatível com o schema atual; não executar Down de migration em produção como tentativa automática. Se o schema for incompatível, corrigir para frente ou restaurar backup em ambiente separado e validar antes de trocar tráfego.

Evidências de publicação, backup e restauração serão registradas no relatório final após execução efetiva.


## Instalação verificada

Os IDs abaixo documentam a primeira publicação do MVP em 08/09/2026. A publicação posterior da evolução E1–E4, no commit de aplicação `2424497`, e seus IDs de deploy estão em [entrega da evolução](entrega-evolucao.md). Nenhuma implantação v2 foi registrada.

- Interface: https://app-agendamentos-alpha.vercel.app
- API: https://api-production-ef992.up.railway.app
- Projeto Railway app-agendamentos; PostgreSQL 18.6 privado, volume de 500 MB, sem TCP público.
- Aplicação no commit f245898: API deployment 939a8f92-486a-4f2b-823c-4121044080ed; frontend deployment dpl_mAaJLyU6AxYxMBW5TzU6y691UCdd.
- Health 200, login público, fluxo UI e permissões confirmados; backup de 08/09/2026 restaurado em banco isolado com inventário de sete tabelas idêntico e duas constraints presentes. A base ativa não foi sobrescrita.
- Chave administrativa dedicada registrada na conta do responsável; material privado e configuração ficam fora do Git. Para outra máquina, registrar uma chave própria e usar Railway SSH, sem copiar segredos para o repositório.
- Registros de publicação com prefixo QA foram preservados para auditoria; reservas finais canceladas e catálogos do fluxo final inativos. Uma conta de prestador QA também foi mantida. A lista de IDs está no relatório privado de execução.

A imagem usa autenticação de banco por senha na rede privada. Um aviso de biblioteca GSS/Kerberos apareceu no comando administrativo, sem impedir a operação; Kerberos não é utilizado por este projeto. Não desabilitar validação de certificados para contornar configuração de ferramentas locais.
