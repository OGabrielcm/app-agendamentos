# Publicação pendente — alteração dos horários do acordo

**Estado em 29/09/2026, 18:12 UTC:** código integrado pela [PR #31](https://github.com/emmanuelulb/app-agendamentos/pull/31) em `c4f7328`; CI `36605848143` aprovada. **Não publicado.** O domínio continua com a interface Vercel `dpl_A5o8w12NxrBK3xkEuHc2kppPaD2S` e a API da transferência empresarial: imagem anterior `f40d77eb-caf6-4450-9d86-cc02362b2006`, restaurada como deployment Railway `463de0e5-837e-41b9-9f90-8fe77968b96a`. O banco ativo segue com **22 migrations**, 25 tabelas e sem `ConvitesEmpresa.ReplacesInvitationId`. Nenhuma conta ou dado real foi apagado.

## O que ocorreu

1. Backup fresco `agendamentos-20260929T175831Z-043b741e.tar` foi restaurado. Migração 22→23 ensaiada em banco descartável: 24 tabelas compartilhadas preservadas, 25 totais, três exclusões, nova coluna/FK/índice e reaplicação idempotente.
2. Monitor Mac foi suspenso, apenas a implantação antiga da API foi parada e o banco permaneceu ativo. Backup **final** `agendamentos-20260929T180128Z-a7b92956.tar` foi restaurado e a mesma migração passou sobre essa cópia. O preDeploy temporário `dotnet Agendamentos.Api.dll migrate` foi habilitado somente após confirmar a API parada.
3. O envio da nova imagem foi recusado pelo Railway com `UPLOAD_FAILED: Deploys have been paused temporarily`. Nenhum deployment novo foi criado e a migration **não** rodou no banco ativo. O preDeploy foi removido e confirmado `[]`; leitura SQL confirmou 22 migrations e ausência da coluna nova.
4. A revisão automática bloqueou a primeira tentativa de rollback porque a implantação anterior constava `REMOVED` e seu histórico incluía o comando temporário de migration. Depois de confirmar no Railway `canRollback=true`/`canRedeploy=true`, o esquema 22 intacto e o preDeploy atual vazio, o rollback oficial da imagem anterior foi aceito. A nova instância de recuperação `463de0e5-837e-41b9-9f90-8fe77968b96a` ficou como única ativa em `SUCCESS`; `/health/ready` retornou `Healthy`.
5. Vercel não foi promovida. Monitor Mac reativado no caminho original; ciclo `2026-09-29T18:10:25Z` registrou UI/API HTTP 200 e `issues=[]`. Não foi solicitado novo alerta de teste nem presumido recebimento humano.

O Railway documenta que pausas de capacidade podem afetar novos deploys de planos inferiores sem alterar implantações existentes; aqui a CLI recusou o **upload**, então não havia fila criada para esta tentativa. [Referência de deploys](https://docs.railway.com/deployments/reference), [ações de recuperação](https://docs.railway.com/deployments/deployment-actions).

## Retomada mínima

- Manter a API recuperada em execução. **Não iniciar nova janela nem parar a API enquanto o Railway estiver recusando novos deploys.** Confirmar a capacidade de publicação no provedor antes da próxima interrupção; não aumentar plano nem contratar serviço sem decisão de Gabriel.
- Quando o Railway voltar, conferir commit/CI e mudanças posteriores à `main c4f7328`. Gerar backup novo, restaurar e ensaiar 22→23 com aquele mesmo pacote. Suspender o monitor apenas durante a troca efetiva.
- Parar somente a API anterior, confirmar PostgreSQL e volume ativos; gerar backup final sem escritas, ensaiar nele, habilitar `migrate` temporariamente e subir a imagem nova. Depois verificar API saudável, 23 migrations, dados e constraints; retirar o preDeploy e publicar/promover a interface.
- Fechar com smoke sintético no domínio, backup pós-publicação restaurado, monitor sem pendências e relatório de entrega. Antes desses passos, a definição de pronto da escala permanece **não atendida**.

Se a tentativa voltar a falhar **antes** da migration, retirar o preDeploy, confirmar esquema 22 e recuperar a última imagem elegível pelo rollback oficial antes de liberar tráfego; verificar `canRollback` no momento. Se o esquema já tiver mudado, não iniciar uma API antiga sobre ele: manter manutenção e corrigir para frente ou ensaiar recuperação isolada antes de qualquer substituição do banco.
