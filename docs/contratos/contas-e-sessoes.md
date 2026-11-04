# Contas e sessões — evolução E2

## Quem administra

Cada pessoa tem uma conta única. A permissão global de gerenciar contas pertence somente a quem recebeu `CanManageUsers`; os papéis de empresa dependem do vínculo ativo. Para o responsável inicial, executar no ambiente correto:

```sh
dotnet Agendamentos.Api.dll grant-account-admin --email EMAIL_DO_RESPONSAVEL
```

O comando não define senha e é idempotente quando a permissão já existe. As contas antigas permanecem habilitadas após a migration, mas não recebem gestão automaticamente. Não é possível bloquear ou retirar a permissão do último gestor habilitado com primeiro acesso concluído.

## Convite e recuperação

Em Contas da equipe, convidar a pessoa por nome e e-mail; a gestão de contas pode ser concedida separadamente. A resposta contém link de uso único por 24 horas. O gestor copia e compartilha diretamente; o sistema não envia e-mail nem conhece a senha escolhida pela pessoa. O vínculo profissional com empresa é tratado por convite da empresa, não pela conta global.

Gerar link em uma conta habilitada produz novo convite, se ainda pendente, ou recuperação por 30 minutos. O novo link expira os anteriores. A troca efetiva de senha revoga acessos anteriores. Bloquear uma conta impede o acesso sem apagar o histórico; desbloquear não restaura tokens antigos.

O segredo do link fica no fragmento da URL e no corpo do POST de definição, nunca na query enviada ao servidor. O banco guarda somente hash SHA256 de segredo aleatório de 256 bits, data de expiração, finalidade e controle de uso. A definição é atômica sob Serializable. Link inválido, usado ou expirado recebe a mesma mensagem. Não marcar e-mail como confirmado sem verificação real.

Publicado para teste interno em `681e9e5`: links de cadastro empresarial têm finalidade `empresa` e vínculo opcional com o convite. A definição de senha só consome esse link se a conta ainda estiver pendente e o convite vigente; não concede automaticamente função empresarial. A API do proprietário só emite esses links para identidade ainda não ativada. Reemissão invalida o segredo anterior; links administrativos antigos mantêm o contrato anterior. Ver [SDD](empresas/sdd-v2-cadastro-pelo-convite.md).

Minha conta permite alterar a própria senha informando a atual. Após a mudança, entrar novamente.

## Sessão do navegador

Login com X-Agenda-Request:1 cria sessão de navegador. Cookie AgendaSession: HttpOnly, Secure na publicação, SameSite=Strict e Path=/api, sem Domain. O segredo opaco tem somente hash no banco; sua validade absoluta é de quatro horas. O JWT correspondente inclui sid e é recusado quando a sessão expira, é revogada ou sua versão de credencial muda.

GET /api/auth/session restaura o acesso dentro da validade existente; não renova indefinidamente. POST /api/auth/logout revoga a sessão e seu JWT. JWT continua apenas em memória; nenhum token é gravado em localStorage/sessionStorage. Cliente API sem cabeçalho de opt-in mantém login somente JWT.

Requisições mutáveis de navegador com cookie exigem X-Agenda-Request:1 e, havendo Origin, ele precisa coincidir com uma origem configurada. CORS aceita credenciais somente de origens exatas. Respostas autenticadas são no-store.

## Publicação e configuração

A imagem única do Railway entrega a interface e /api na mesma origem, sem cache nas rotas da API. VITE_API_BASE_URL fica vazio para o navegador usar a mesma origem. A Vercel foi retirada em 23/10/2026. No Railway, Session__SecureCookie=true. HTTP local de QA usa Session__SecureCookie=false explicitamente. O assistente antigo não pertence a este contrato.

O encaminhamento e os cookies precisam ser medidos no domínio real após publicar. Os testes locais não substituem essa prova.

## Rotas

| Método e rota | Permissão | Resultado |
|---|---|---|
| GET /api/contas?pagina=1 | Gestor | Página de 25 contas e total |
| POST /api/contas/convites | Gestor | Convite para nova conta |
| PUT /api/contas/{id} | Gestor | Habilitação e gestão, campos obrigatórios |
| POST /api/contas/{id}/link | Gestor | Novo link temporário |
| POST /api/acesso/definir-senha | Portador do link | Consumo único e definição de senha |
| PUT /api/acesso/senha | Usuário autenticado | Troca com senha atual e revogação |
| GET /api/auth/session | Sessão válida em cookie | Restauração sem ampliar validade |
| POST /api/auth/logout | Cookie correspondente | Revogação e remoção do cookie |

Nunca registrar links, senhas, cookies ou JWT em logs e relatórios. Auditoria de contas registra ação, autor, recurso e horário sem valores secretos.
