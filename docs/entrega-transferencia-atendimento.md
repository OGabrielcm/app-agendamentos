# Entrega interna — transferência empresarial com aceite do cliente

**Publicado e verificado em 29/09/2026.** Código da [PR #29](https://github.com/emmanuelulb/app-agendamentos/pull/29), merge `7fad2e3`. API Railway `f40d77eb-caf6-4450-9d86-cc02362b2006` e interface Vercel `dpl_A5o8w12NxrBK3xkEuHc2kppPaD2S` no [domínio atual](https://app-agendamentos-alpha.vercel.app). É a segunda fatia de “Mudanças e resolução”; alteração de acordos, saída, ausência e fechamento ainda faltam.

**Estado operacional posterior:** na tentativa de publicar a alteração de horários, o Railway pausou novos deploys antes de executar a migração. A mesma imagem da API acima foi recuperada pelo rollback oficial como deployment ativo `463de0e5-837e-41b9-9f90-8fe77968b96a`; a interface permaneceu `dpl_A5o8w12NxrBK3xkEuHc2kppPaD2S` e o banco continua no esquema 22. [Registro e retomada](publicacao-acordo-horarios-pendente.md).

## Comportamento entregue

Na **Agenda** empresarial, proprietário ou pessoa com `AgendaGerir` escolhe outro profissional, espaço e/ou horário da mesma empresa. O atendimento original permanece confirmado enquanto o cliente decide pelo link individual. A alternativa reserva destino e cliente durante o prazo da proposta. A página do cliente mostra origem e destino; no aceite, o servidor revalida operação, catálogo, vínculo, período, espaço e conflitos, altera o **mesmo atendimento** e invalida o link anterior. Preço, duração e origem histórica são preservados. O aviso entra apenas na caixa de testes local.

Trocar profissional exige serviço ativo do catálogo **centralizado**. No catálogo por profissional, a equipe pode propor outro horário/espaço para o mesmo prestador quando o acordo o permite; uma troca de prestador exige fluxo futuro de novo serviço/preço, sem equivalência presumida. Quem opera apenas o próprio atendimento continua sem permissão para transferi-lo a colega. [Contrato técnico](sdd-v2-transferencia-atendimento.md) e [API](api.md).

## Definição de pronto desta fatia

| Critério | Evidência executada | Resultado |
| --- | --- | --- |
| Autorização e histórico | Integrações PostgreSQL verificaram `AgendaGerir`, origem/destino, acesso do profissional anterior e novo, catálogo incompatível, espaço fora do acordo e destino desabilitado antes do aceite | Aprovado; recusa sem mutação indevida. |
| Concorrência e reserva | Testes da proposta existente cobrem disputa com reserva comum e decisões simultâneas; o teste novo verifica reserva temporária do profissional/espaço de destino | Aprovado em PostgreSQL real; exclusões e transações serializáveis mantidas. |
| Interface e API | [CI da PR #29](https://github.com/emmanuelulb/app-agendamentos/actions/runs/36562746187): formatação, build, 11 unitários, 133 integrações, modelo EF sem divergência e 12 jornadas de navegador; smoke no domínio com cinco cenários | Aprovado. Profissional sem permissão recebeu 404; propostas com e sem mudança de horário responderam 201; cliente comparou e aceitou. |
| Migração e preservação | Backup final `agendamentos-20260929T114659Z-1738b8ff.tar` restaurado; ensaio 21→22 na mesma cópia preservou 24 tabelas compartilhadas, 25 tabelas totais, preencheu origens antigas e foi idempotente | Aprovado sem alterar produção no ensaio. Banco publicado: 22 migrações, três exclusões e check de origem; nenhuma origem nula. |
| Publicação e recuperação | API nova única e saudável, comando temporário de migração removido, domínio Vercel no deployment novo; backup pós-publicação `agendamentos-20260929T120224Z-2eb059cc.tar` restaurado com 25 tabelas/3 exclusões | Aprovado. Monitor Mac reativado, ciclo às 12:03 UTC com UI/API HTTP 200 e `issues=[]`. |

O smoke criou somente dados sintéticos: seis contas profissionais QA e três empresas QA após duas tentativas de montagem com sessão compartilhada. Essas duas tentativas pararam **antes** dos cenários por revogação da sessão anterior quando outra identidade entrou no mesmo contexto de navegador. A execução final isolou as identidades e passou. Uma segunda reserva QA comprovou a troca simultânea de profissional, espaço e horário, com link anterior invalidado. As duas reservas foram canceladas; as três empresas ficaram com piloto desativado. Cadastros e auditoria QA foram preservados para rastreabilidade. O relatório local de QA, com três capturas e duas confirmações diretas no banco, está em `work/qa/transferencia-v2-20260929-0854/` (ignorado pelo Git, sem credenciais no repositório).

## Limites, custo e demonstração

Este recorte não altera acordos vigentes, não transfere serviços próprios de outro profissional e não resolve saída de vínculo, ausência ou fechamento. O link segue compartilhado manualmente; a caixa local não entrega e-mail ao cliente. O teste em viewport móvel Chromium não é validação em aparelho físico, Safari ou Firefox. A solicitação de alerta pelo monitor não foi tratada como recebimento humano. Não houve contratação, aumento de plano ou consumo pago de IA; as plataformas existentes continuam sujeitas aos limites dos respectivos planos, sem novo custo atribuído a esta fatia.

Para demonstrar com uma **empresa de teste autorizada**, habilite o piloto pelo procedimento administrativo, aceite acordos de dois profissionais em espaços compatíveis e crie um atendimento em catálogo centralizado. Na **Agenda**, abra **Proposta de mudança**, selecione profissional e espaço de destino e crie a alternativa. O atendimento ainda aparece na origem. Abra o link individual do cliente em outra sessão, compare ambos e aceite. Atualize a Agenda: o mesmo atendimento estará no destino, e o link anterior deixa de funcionar. Ao terminar a demonstração, cancele a reserva sintética e desative o piloto. [Próximos recortes](roadmap-execucao-v2.md).
