# Recuperação do Docker existente — 01/10/2026

**Atualização posterior:** autorização específica recebida de Gabriel; [reinício normal tentado e ainda bloqueado](reinicio-docker-autorizado-2026-10-01.md). O estado pendente abaixo é histórico. Motor não recuperado; encerramento forçado é outra ação e não foi executado.

Retomada solicitada por Gabriel no `DESKTOP-D7HP3PJ`. Entrada conferida: HEAD `e56630bbca09d127b385f223a611564762122234`, árvore limpa; aplicação continua `2470624`. Sem alterações posteriores do usuário encontradas, sem push/PR/merge/deploy/produção. [Relatório anterior](relatorio-manha-2026-10-01.md).

## Tentativas normais, com prazo

| Ação | Resultado verificável |
| --- | --- |
| Processos/pipes/serviços existentes | Docker Desktop/backend já abertos, pipes Docker presentes; com.docker.service Stopped, WslService/vmcompute Running. Token atual não administrativo. |
| Consulta de versão do motor | Timeout em 15s; encerrado apenas CLI próprio, com PID/executable/commandline validados. |
| Abrir executável Docker Desktop instalado | Solicitado normalmente, janela oculta, sem instalação, UAC ou configuração. Motor depois continuou timeout 15s. |
| `wsl --status` e `wsl --list --verbose` | Responderam: WSL 2, distribuição padrão docker-desktop **Stopped**. Prazo máximo 10s. |
| `wsl --distribution docker-desktop --exec /bin/true` | Exit0, sem mudar arquivos/configuração; depois distribuição novamente Stopped e consulta Docker timeout 15s. |
| `docker desktop start` | Exit0: **Docker Desktop is already running**. Não comprova motor saudável. |
| Processos próprios pendentes | Nenhum CLI/plugin/wsl próprio de diagnóstico permaneceu preso ao conferir. Aplicativo/backend/serviços e recursos anteriores preservados. |

Não houve shutdown/terminate/reset WSL, reinício de serviços, alteração de virtualização, ACL/ownership/segurança, nova instalação ou remoção de dados/volumes. Não repetir Start-Service recusado anteriormente nem presumir que esse serviço parado seja a causa única do problema. Git elevado recusou ownership numa leitura; nenhuma exceção configurada, commits executados somente pelo ambiente normal autorizado.

## Verificação independente concluída

Verificação do **modelo EF aprovada** sem Docker e sem instalar ferramenta: programa isolado ignorado, com bibliotecas já em cache, executou `db.Database.HasPendingModelChanges()` e retornou **false/exit0**. A mesma execução confirmou novamente tradução SQL da consulta. Não conectou ao banco nem executou migrations. Evidência: `work/evidence/docker-recovery-ef-model.log`.

Isso resolve a comparação modelo/snapshot via API EF existente. O comando CLI `dotnet ef` não foi executado: dotnet-ef 10.0.11 manifestado não está restaurado nem encontrado nos caminhos de ferramentas existentes. O teste Python de backup usa esse CLI para gerar scripts históricos; quando o Docker recuperar, restaurar ferramenta requer autorização aplicável a nova instalação, sem alterar o script para fingir aprovação.

**Continuam pendentes:** 222 testes PostgreSQL, oito jornadas UI/API/PostgreSQL reais e backup/restauração. Não disparar novamente fixtures sobre motor indisponível nem reutilizar resultados noturnos como prova da árvore nova. Nenhum teste de aplicação desses grupos executado nesta tentativa.

## Menor próximo passo e autorização

Reiniciar somente o Docker Desktop/motor instalado, sem reset/reinstalação/mudar configurações, é o próximo passo proposto. Requer autorização adicional porque o pedido atual proíbe fechar aplicativos/interromper containers alheios; motor indisponível impede inventariar os containers que o reinício pode afetar. Solicitação explícita enviada; **não recebida nem presumida neste registro**. Não reiniciar o computador nem executar como administrador sem autorização própria caso se tornem necessários.

Logs e JSON sanitizado em `work/evidence/docker-recovery-*`; não imprimir manifestos de credenciais ou logs pessoais. DoD V1.2/M4 corrigido permanece em validação. [Entrega V1.2](entrega-auditoria-empresa.md), [QA seguro](../qualidade/qa-ui-windows.md).
