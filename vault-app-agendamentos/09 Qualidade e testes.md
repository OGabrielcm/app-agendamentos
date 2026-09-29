---
tags: [agenda, testes, qa]
atualizado_em: 2026-09-28
---
# Qualidade e testes

**Base publicada:** PR #18 e CI da `main` aprovadas. Smoke no domínio cobriu sessão existente, cliente/serviço/reserva particular, 409 de conflito, série, link do cliente, cancelamento, conclusão/falta, isolamento e remoção da v1. Escritas foram conferidas no PostgreSQL. Backup pré/pós-corte restaurado e inventário comparado.

**Piloto:** PR #19 aprovada e integrada; CI da ponta teve 11 testes unitários, 100 de integração/PostgreSQL, oito cenários de interface, build, formatação, modelo EF e restauração de backup. Caso completo local: ativação administrativa, convite, aceite, delegação/revogação, cadastro/atendimento e desativação sem perda de histórico. Jornada pública validada em Chromium: a API e a interface do piloto foram publicadas, a permissão delegada funcionou pela UI, e a desativação preservou reserva/vínculo. SQL confirmou assinatura inativa, auditoria idempotente e cancelamento. Backup pós-publicação restaurado; o teste físico em celular continua pendente.

Para novos recortes, testar no nível certo: regra pura em unidade, autorização e persistência por HTTP/PostgreSQL, experiência em navegador e falhas externas com fila/reenvio. Testar concorrência nas exclusões do banco, não só com mocks. Não repetir uma suíte aprovada sem mudança ou preocupação concreta; a CI da PR confirma a ponta final em ambiente limpo.

**Gestão empresarial publicada:** PR #21 passou na CI com build, formatação, migração sem divergência, 11 unitários, 104 testes de integração PostgreSQL e oito cenários de navegador. Os testes novos cobrem proposta/aceite do dono, tentativa de forjar papel, conflito particular, restrição por permissão, capacidade, convite/acordo/atendimento futuro e corrida entre ativar/criar espaço. A primeira repetição local de QA usou uma conta com acordo semanal anterior; o cenário agora lê acordos existentes e escolhe horário livre. No domínio público, a conta sintética completou a manutenção de espaços, configurações, aceite e reserva do próprio dono; reserva cancelada e piloto desativado. Backups pré/pós-publicação restaurados. A prova em aparelho físico segue pendente.

**Cadastro pelo convite em revisão:** seis testes focados HTTP/PostgreSQL, 11 unitários, 110 integrações e nove jornadas de navegador local passaram; cinco testes de schema passaram após a proteção do `Down`. Cobrem identidade pendente, link vinculado e em hash, revisão, senha de uso único, aceite separado, conta existente/pendente protegida, revogação, renovação, conflito de espaço e concorrência. Migration ensaiada em cópia restaurada do backup: valores compartilhados preservados, 17→18 migrations, reaplicação idempotente e produção intocada. CI e validação no domínio ainda faltam; não inferir publicação desses testes locais.

**Primeira CI da PR #23:** backend aprovado; três cenários de interface falharam por duas corridas observáveis na virada UTC/Fortaleza: escolha da mesma data inicial antes do fuso e 401 tardio durante logout. Correções pequenas e regressão controlada de 401 passaram nos três cenários afetados do QA local. A ponta corrigida ainda depende de nova CI; não contar a primeira CI como aprovada.

**Segunda CI da PR #23:** backend e oito jornadas de interface passaram; a jornada do piloto ainda perdeu a data no Linux. O calendário passou a consultar a escolha do usuário ao aplicar o fuso e a registrar entrada no campo; o teste verifica as datas antes de procurar profissional. Dois cenários afetados passaram no Mac, mas CI da ponta ainda precisa confirmar. A publicação segue bloqueada por esse gate técnico.

**Terceira CI da PR #23:** backend e oito jornadas de interface passaram, inclusive a data do piloto. O cenário restante recebeu 429 após a sequência de logins da suíte no mesmo IP. O teste foi ajustado para aguardar o `Retry-After` do servidor e repetir uma vez; a política de segurança não foi afrouxada. O 429 foi reproduzido apenas no QA isolado, e a jornada passou após a espera indicada pela API. Ainda não há CI verde da ponta nem publicação.

**Limites de prova:** captura móvel do Chromium não é teste em aparelho físico. Solicitação de alerta do Mac não era prova de recebimento; Gabriel confirmou depois. Caixa de e-mail local não prova entrega real ao cliente. Modelo de IA simulado não comprova integração real.

Fontes: [CI](https://github.com/emmanuelulb/app-agendamentos/actions), [entrega v2](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-v2-interna.md), [PROGRESS](https://github.com/emmanuelulb/app-agendamentos/blob/main/PROGRESS.md).
