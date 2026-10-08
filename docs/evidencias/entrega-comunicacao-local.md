# Entrega interna — comunicação em caixa de testes local

**Publicado em 29/09/2026.** Código da [PR #25](https://github.com/emmanuelulb/app-agendamentos/pull/25), merge `bb28b1f`. API Railway `d795d38e-55ec-48f2-8d86-fbee19307429` e interface Vercel `dpl_5orwkL6HeiX9ynZZaC5TvKvfbgD5`, no [endereço atual](https://app-agendamentos-alpha.vercel.app). Este recorte **não envia e-mail ao cliente**: “capturado” significa apenas gravado na caixa de testes do aplicativo.

## O que está disponível

- Reserva singular cria confirmação e lembretes 24h/1h quando os disparos ainda são futuros. Série cria uma confirmação com as datas e lembretes por ocorrência.
- Remarcação interrompe mensagens ainda não capturadas com o horário antigo e cria aviso novo; cancelamento pela equipe ou pelo link do cliente interrompe lembretes e cria aviso de cancelamento.
- O worker da API captura jobs vencidos na caixa local. Falha transitória tem tentativas limitadas; falha persistente aparece como pendência para reenvio ou correção auditada do endereço.
- A tela **Comunicação** separa atuação particular/empresarial, filtra estados e pagina resultados. A API revalida propriedade, vínculo e funções em cada operação.

## Evidência e definição de pronto do recorte

| Critério | Evidência executada | Resultado |
| --- | --- | --- |
| Agenda e fila transacionais | Testes HTTP/PostgreSQL de reserva, série, remarcação, cancelamento e link do cliente | Aprovado; lembretes obsoletos interrompidos. |
| Autorização, falha e concorrência | Testes de isolamento empresarial, revogação de função, reenvio/correção, falha após três tentativas e dois processadores concorrentes | Aprovado no QA/CI. |
| Interface e contrato | Dez jornadas de navegador na CI, incluindo a nova tela; build, Prettier e formatação .NET | Aprovado na [CI do commit da PR](https://github.com/emmanuelulb/app-agendamentos/actions/runs/36511259927). |
| Migração e preservação | Backup pré-publicação `agendamentos-20260929T021639Z-28ee577c.tar` restaurado; ensaio 18→19 preservou valores de 21 tabelas compartilhadas, criou duas tabelas/seis checks e foi idempotente | Aprovado em PostgreSQL descartável. |
| Publicação | API saudável, instância anterior removida, preDeploy temporário retirado e confirmado vazio; banco com 19 migrations/24 tabelas; aliases da Vercel apontam ao deployment novo | Aprovado. |
| Jornada pública | Conta sintética criou reserva, viu confirmação capturada, cancelou e viu aviso capturado com lembretes interrompidos | Aprovado em Chromium no domínio canônico; nenhum e-mail enviado. |
| Recuperação e monitor | Backup pós-publicação `agendamentos-20260929T035917Z-4bd08762.tar` restaurado com 24 tabelas; agente do Mac reativado e ciclo com interface/API saudáveis, sem pendências | Aprovado. |

O primeiro smoke público foi interrompido quando o Mac hibernou por bateria baixa entre 23:33:51 e 00:00:08 (horário de Fortaleza). O PostgreSQL mostrou o aviso capturado 29 segundos após a criação; a consulta autenticada retornou confirmação e cancelamento. A repetição com o Mac ligado à energia passou em 54 segundos. A falha inicial não foi classificada como defeito do servidor.

## Limites, custo e demonstração

A caixa persiste conteúdo mínimo, mas ainda não tem retenção automática; a política será definida no pacote de privacidade antes de uso amplo. Endereço cadastrado não é verificado e nenhuma entrega externa é comprovada. Propostas de mudança e fechamento terão mensagens quando esses eventos forem implementados. Não houve contratação, aumento de plano nem consumo pago de IA; a fila usa os serviços Railway existentes. O teste em aparelho físico e a confirmação humana da experiência permanecem separados dos testes automatizados.

Para demonstrar: entre com uma conta interna autorizada, crie cliente/serviço sintéticos e uma reserva futura em **Agenda**; abra **Comunicação**, atualize e veja a confirmação como “Capturado na caixa de testes”. Cancele a reserva, atualize e confira o aviso e os lembretes “Interrompidos”. Na empresa, use uma conta com função `AgendaGerir`; corrigir endereço também exige `ClientesGerir`. Nunca apresente essa tela como prova de envio por e-mail.

Próximos pacotes e sua definição de pronto: [roadmap de execução](../planejamento/roadmap-execucao-v2.md).
