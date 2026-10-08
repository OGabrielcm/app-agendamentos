# Entrega interna — proposta de horário com aceite do cliente

**Publicado em 29/09/2026.** Código da [PR #27](https://github.com/emmanuelulb/app-agendamentos/pull/27), merge `07e4298`. API Railway `2003d34e-a520-486d-b8db-362adf9a0e8c` e interface Vercel `dpl_FqcpaNP3q38xehqTeLv67SQQ3TCK`, no [endereço atual](https://app-agendamentos-alpha.vercel.app). É a **primeira fatia** de “Mudanças e resolução”, ainda não o pacote completo.

## Comportamento entregue

O operador autorizado propõe outro horário para uma ocorrência futura, mantendo profissional, espaço, cliente e serviço. O atendimento original continua confirmado. A alternativa fica reservada até a resposta, por no máximo 24 horas e sem ultrapassar o início mais próximo. O cliente aceita ou recusa no próprio link individual; a equipe pode revogar. Aceite revalida cota, acordo, operação habilitada e conflitos, altera o mesmo atendimento e invalida o link anterior. Recusa, revogação, cancelamento ou expiração liberam a alternativa sem apagar histórico. A proposta gera aviso na **caixa de testes local**, sem e-mail externo ou segredo no texto.

**Mudança de contrato:** `PUT .../agendamentos/{id}/reagendar` agora devolve 409 `PROPOSTA_OBRIGATORIA` sem escrita. Clientes da API precisam usar `POST .../propostas` e a decisão do cliente pelo link. Os contratos completos estão no [SDD](../contratos/agenda/sdd-v2-propostas-atendimento.md) e em [API](../contratos/api.md).

## Definição de pronto desta fatia

| Critério | Evidência executada | Resultado |
| --- | --- | --- |
| Original preservado até decisão; aceite e recusa | Testes HTTP/PostgreSQL particular e empresarial e jornada de navegador | Aprovado; mesmo ID de atendimento após aceite. |
| Autorização, prazo e disputa por vaga | Testes de acesso cruzado, piloto inativo, expiração, revogação, reserva concorrente e duas decisões simultâneas | Aprovado em PostgreSQL real. |
| Comunicação e link | Testes do aviso local vinculado à proposta, interrupção de aviso obsoleto, link rotacionado e ausência de token no corpo | Aprovado; sem envio externo. |
| Código e interface | 11 unitários, 130 integrações e 11 jornadas de navegador, build/publish, Prettier, formatação .NET e modelo EF sem divergência | Aprovado localmente e na [CI da PR](https://github.com/emmanuelulb/app-agendamentos/actions/runs/36538743273). |
| Migração e preservação | Backup pré-corte `agendamentos-20260929T075244Z-145ce24a.tar` restaurado; ensaio 19→21 preservou valores de 23 tabelas, criou tabela/3 exclusões e vínculo do aviso; reaplicação idempotente | Aprovado em banco descartável; `Down` bloqueado. |
| Publicação e recuperação | API saudável, 21 migrations, antiga implantação removida, preDeploy temporário confirmado vazio, domínio Vercel no deployment novo; smoke público e backup pós-corte `agendamentos-20260929T080231Z-a44f418c.tar` restaurado com 25 tabelas | Aprovado. |

No domínio, uma conta sintética percorreu interface → proposta → link → aceite → link antigo inválido; a reserva final foi cancelada. Outra proposta sintética foi capturada na caixa local, depois revogada; leitura agregada confirmou proposta invalidada e atendimento cancelado. Nenhum dado real foi apagado. O monitor Mac foi reativado: o primeiro ciclo teve interface/API saudáveis, mas falhou no reporte remoto; a execução seguinte concluiu com **zero pendências**. O recebimento de um novo alerta pelo usuário não foi solicitado nem presumido.

## Limites, custo e demonstração

Este recorte não troca profissional ou espaço e não resolve alteração de acordo, saída de vínculo, ausência ou fechamento. O link ainda é compartilhado manualmente; “capturado na caixa local” não significa e-mail entregue. Não houve serviço novo, aumento de plano ou consumo pago de IA. A fila e as propostas usam Railway/PostgreSQL existentes e acumulam histórico até a política de retenção do pacote de privacidade. Uso em aparelho físico permanece sem confirmação humana.

Para demonstrar: entre com conta de teste autorizada, crie um atendimento futuro em **Agenda**, abra **Proposta de mudança**, escolha outra vaga e compartilhe o link individual. No link, compare original e alternativa, aceite ou recuse. Após o aceite, atualize a agenda: o mesmo atendimento aparece no novo horário e o link antigo não abre mais. A equipe pode emitir novo link. Em **Comunicação**, o aviso aparece somente como captura local. [Roadmap e próximos recortes](../planejamento/roadmap-execucao-v2.md).
