# Reinício normal do Docker autorizado — 01/10/2026

Gabriel respondeu **sim** ao pedido de reiniciar especificamente Docker Desktop/motor, preservando dados/volumes/configuração. Esta autorização substitui o estado pendente do [registro anterior](recuperacao-docker-2026-10-01.md), mas não autoriza reset/reinstalação, reiniciar Windows/outras distribuições, alterar segurança/permissões ou publicar código.

Entrada conferida: `543baf55b385a53d02e44c9ce8b43603cecc04a2`, árvore limpa, DESKTOP-D7HP3PJ. Aplicação permanece `2470624`; nenhuma mudança de código ou teste encontrada nesta retomada.

## Resultado das ações autorizadas

| Ação normal | Evidência desta tentativa |
| --- | --- |
| `docker desktop restart` | Expirou após 45s; encerrados apenas CLI/plugin próprios com identidade validada. Não forçar aplicativo/backend. |
| Ajuda instalada do restart | Confirma --detach e --timeout, padrão sem timeout. Leitura concluída com limite 5s. |
| `docker desktop restart --detach --timeout 15` | Sem resultado útil no limite externo de 20s; CLI terminou durante cleanup, gerando aviso de PID já ausente. Nenhum processo da aplicação foi terminado à força. |
| Saúde do motor depois do restart | `docker ... version` não respondeu em 15s. |
| Estado WSL | `docker-desktop` **Stopped**, com.docker.service Stopped; WslService/vmcompute Running. Não atribuir causa única ao serviço parado. |
| `docker desktop stop --timeout 15` | Expirou no limite externo 20s e retornou **Failed to stop Docker Desktop**. Apenas comandos próprios encerrados. |
| Processos da aplicação | Docker Desktop/backend mantêm PIDs/horários de início anteriores; nenhuma evidência de reinício concluído. |

**Motor não recuperado.** Não reabrir repetidamente o aplicativo sobre instâncias ainda presas nem executar fixtures sem saúde do motor. Nenhum comando próprio fica aguardando indefinidamente. Sem shutdown/terminate/reset WSL, UAC/RunAs, reinstalação, reboot, exclusão de arquivos/volumes ou alteração de permissões. Nenhum app diferente ou container alheio alvo de parada. Não foi criado QA novo.

## Gates

222 testes PostgreSQL, oito jornadas reais API/PostgreSQL e backup/restauração **não executados nesta tentativa**, continuam pendentes. Não contar tentativas de infraestrutura como falhas de negócio ou aprovações. A comparação EF via API existente já confirmou HasPendingModelChanges=false no registro anterior e continua aplicável: código/entidades/migrations não mudaram. CLI EF não restaurado continua dependência do teste de backup; nenhuma ferramenta nova instalada.

Logs desta tentativa: `work/evidence/docker-authorized-restart*` e `docker-authorized-normal-stop*`. Configurações/dados/volumes preservados; apenas documentação atualizada, sem push/PR/merge/deploy/produção. [Entrega V1.2](entrega-auditoria-empresa.md), [relatório da manhã](relatorio-manha-2026-10-01.md).

## Próximo passo com impacto diferente

Proposta: encerrar **à força somente Docker Desktop.exe e com.docker.backend.exe desta instalação**, validar PID/path/identidade antes e reabrir o Docker Desktop instalado. Não matar WSL/Windows/serviços/outros aplicativos nem remover/resetar dados. O método é diferente do reinício normal autorizado: encerramento não limpo pode afetar containers e estado transitório do Docker. **Não executado; precisa autorização específica.** Não ampliar silenciosamente a autorização já recebida.
