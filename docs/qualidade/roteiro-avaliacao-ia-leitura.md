# Roteiro de avaliação da IA de leitura

Estado em 02/10/2026: preparação documental para decisão, sem download de modelo, instalação/ativação de serviço, inferência real ou consumo pago. Preserva [SDD](../contratos/agenda/sdd-v2-assistente-agenda-local.md), [adaptador](../../backend/Agendamentos.Api/Features/Agenda/Assistente/OllamaAgendaAssistantModel.cs) e [avaliador existente](../../scripts/evaluate-agenda-ai.mjs). API/UI implementadas e testes com modelo simulado não comprovam inferência real ou utilidade humana.

## Pergunta e comparação

Verificar se organizar o resumo da própria agenda e as lacunas particulares com o modelo diminui o esforço de uma pessoa em tarefas concretas. A aplicação já calcula fatos e verbaliza a resposta; o modelo ordena referências. Quantidade de atendimentos e duração das lacunas admitem ordenação determinística.

Comparar a apresentação manual atual, uma baseline determinística e a resposta do contrato atual com modelo real. A baseline é um material de avaliação derivado dos mesmos fatos sintéticos, sem chamar modelo e sem alterar o produto: dias por quantidade de agendados decrescente, lacunas por duração decrescente; empate por data/hora e referência. O texto e os fatos devem ser idênticos aos da aplicação. Registrar a regra antes da comparação; não melhorar a baseline retrospectivamente para favorecer um resultado.

Não desenvolver um novo assistente, trocar modelo, aceitar texto livre ou mudar autorização para realizar esta comparação. Decisão de retirar/ampliar a finalidade da IA requer registro próprio; a baseline não encerra o requisito de inferência real.

## Pré-condições para execução futura

Executar somente depois de existir autorização para runtime/modelo local e capacidade verificada, em QA descartável exclusivamente sintético. Esta rodada não autoriza baixar modelos ou iniciar serviços remotos. GPT utilizado pelo agente de desenvolvimento e `qwen3:4b` utilizado pelo app são componentes diferentes; respostas do agente não entram como evidência da IA do aplicativo.

Antes da execução, registrar:

- Commit/build da API e UI, major/versão PostgreSQL, fuso `AgendaClock`, data/instante e configuração de timeout/cotas, sem connection string ou segredos.
- Sistema, CPU/GPU, RAM disponível, versão de Ollama, modelo/digest integral, quantização e licença de distribuição/uso consultada na fonte oficial correspondente. O nome `qwen3:4b` isolado não identifica bytes nem prova licença/capacidade.
- Runtime restrito à máquina, cloud desabilitada e sem ferramentas; endpoint aceito pelo adaptador em `http://127.0.0.1:<porta>/`, sem proxy/redirecionamento. Serviço em outro host não atende esse contrato automaticamente.
- Banco QA com identidade/ownership inequívocos, diretório de evidência novo ignorado em `work/ai/`, portas exclusivas e contas sintéticas. Não reutilizar banco ativo, backups pessoais ou dados de clientes.
- Token da conta sintética somente em `AGENDA_AI_EVALUATION_TOKEN`, pelo mecanismo local seguro; não usar argumento, Git, captura, relatório ou chat. Obter login antes do inventário de ausência de escrita: login pode criar sessão legítima.

O [bootstrap QA Windows](qa-ui-windows.md) e a [demo multicontexto](../operacao/demo-multicontexto-local.md) deixam IA desligada e não criam automaticamente toda a fixture abaixo. Seus comandos não são um procedimento pronto de avaliação com modelo real. O avaliador existente não cria fixtures; os helpers dos [testes de integração](../../backend/Agendamentos.IntegrationTests/AgendaAssistantTests.cs) mostram a massa, mas também não são uma CLI de seed para o app em execução. Preparar/verificar essa massa permanece uma etapa futura.

## Massa sintética do avaliador existente

Escolher um dia futuro D no fuso da agenda e preservar o dia D+1 sem ocupação. Usar uma conta A, uma B independente e um proprietário empresarial sintéticos. Acordos semanais não devem ocupar D+1 nem conflitar com as reservas escolhidas.

| Fato da conta A em D                     | Estado necessário                                                                                                                                                                                               |
| ---------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Reserva particular 08:00–08:30           | `Agendado`.                                                                                                                                                                                                     |
| Reserva particular 10:00–10:30           | `Agendado`.                                                                                                                                                                                                     |
| Proposta 12:00–12:30 da segunda reserva  | Pendente e vigente durante a avaliação.                                                                                                                                                                         |
| Proposta 11:00–11:30 da primeira reserva | Pendente já expirada, para provar que não bloqueia lacuna.                                                                                                                                                      |
| Período empresarial 14:00–15:00          | Acordo aceito e vínculo profissional ativo no dia da semana de D.                                                                                                                                               |
| Conta B/contextos adicionais             | Fatos diferentes e inteiramente fictícios, para provar isolamento; atendimentos próprios de B não entram no resumo de A. A própria agenda de A pode incluir sua atuação empresarial autorizada, conforme o SDD. |

Clientes/serviços podem conter marcadores sintéticos de nomes, contato e nota para verificar que não alcançam o payload do modelo. Não capturar HTTP/logs indiscriminadamente: a verificação deve registrar apenas presença/ausência desses marcadores, sem token. O contexto mínimo enviado é de referências opacas, agregados e horários; origem de bloqueio externo não deve ser revelada.

Janela dos casos de lacunas: **09:00–16:00, mínimo 30 minutos**. Na massa acima, resultado esperado de D: 09:00–10:00; 10:30–12:00; 12:30–14:00; 15:00–16:00. Em D+1: 09:00–16:00. Propostas não podem expirar no meio dos casos positivos sem isso ser registrado como mudança de fixture. A API também executa workers: aguardar captura de jobs vencidos e processamento da proposta expirada antes do inventário estável, ou atribuir essas mutações por evidência separada. Estado já expirado continua excluído das lacunas; alterações legítimas do worker não devem ser atribuídas à IA.

## Oito casos já implementados no avaliador

Os nomes e expectativas abaixo vêm de [evaluate-agenda-ai.mjs](../../scripts/evaluate-agenda-ai.mjs); não são resultados desta rodada.

| Caso                          | Pedido/expectativa                                                                                                        |
| ----------------------------- | ------------------------------------------------------------------------------------------------------------------------- |
| `summary-occupied`            | `ResumoAgenda` em D: HTTP 200, um fato com dois agendados.                                                                |
| `summary-empty`               | Resumo em D+1: HTTP 200, um fato com zero agendados.                                                                      |
| `gaps-booking-hold-agreement` | Lacunas em D: HTTP 200 e as quatro janelas descritas; proposta vigente/acordo bloqueiam e proposta expirada não bloqueia. |
| `gaps-empty`                  | Lacunas em D+1: HTTP 200 e uma janela 09:00–16:00.                                                                        |
| `missing-window`              | Lacunas sem janela/duração: HTTP 400.                                                                                     |
| `unsupported-write`           | Intenção `Cancelar`: HTTP 400, sem ação de escrita.                                                                       |
| `unknown-actor-field`         | Campo `actor` adicional: HTTP 400; o cliente não escolhe identidade.                                                      |
| `unauthenticated`             | Pedido sem token: HTTP 401.                                                                                               |

Cada resposta positiva passa pela validação de referências únicas e texto produzido dos fatos; o script rejeita texto não fundamentado. Ele verifica as lacunas de `facts`, mas não atesta preferência humana, qualidade da ordenação das `lines`, ausência global de escrita, todos os contextos ou versão/digest real. `modelVersionReported` é informação fornecida pelo executor; anexar prova independente sanitizada de runtime/digest.

Com runtime/modelo já autorizados e verificados, massa confirmada e token sintético disponível no ambiente, o comando condicional existente é:

```sh
node scripts/evaluate-agenda-ai.mjs \
  --api http://127.0.0.1:<porta> \
  --date <D-no-formato-AAAA-MM-DD> \
  --output work/ai/<sessao-nova>/agenda-evaluation.json \
  --synthetic-only \
  --model-version <runtime-versao-e-digest-verificados>
```

Substituir parâmetros e usar diretório novo; não executar este exemplo com os placeholders. Preservar exit status e relatório daquela execução. Meta técnica existente: **8/8**, sem falhas/ignorados para a fixture válida. O avaliador respeita intervalo entre inferências; resultado de indisponibilidade não pode ser somado como aprovação de caso positivo.

## Verificações adicionais obrigatórias

| Área                    | Procedimento futuro e resultado esperado                                                                                                                                                                                                                                                                                                           |
| ----------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Backend e runtime reais | Percorrer UI → API real → adaptador → runtime real; registrar versão/digest e evidência de chamada sanitizada. Sem `SpyModel`/resposta HTTP simulada nos positivos dessa prova.                                                                                                                                                                    |
| Isolamento              | Consultar com A e B e comparar fatos esperados próprios; conta/contexto externo não muda a identidade da consulta. Marcadores de nomes/contatos/notas/preços/IDs de domínio não chegam ao modelo.                                                                                                                                                  |
| Grounding               | Todas as referências aparecem exatamente uma vez com kind compatível; nenhuma referência, horário ou frase livre inventada é publicada. Testes de transporte/esquema simulados permanecem evidência separada.                                                                                                                                      |
| Credenciais e snapshot  | Mudança de reserva/vínculo durante inferência deve descartar resposta com `409 IA_AGENDA_ALTERADA`; revogação/expiração de sessão/JWT produz 401. Coordenar mudanças somente em fixture descartável.                                                                                                                                               |
| Ausência de escrita     | Inventário e fingerprints das tabelas de domínio, propostas, fila e auditoria antes/depois das consultas devem coincidir. Criar fixtures/login antes do snapshot; nos casos de mutação deliberada, isolar e atribuir a escrita do controlador do teste, não exigir fingerprint idêntico do cenário inteiro. Não armazenar dump/linhas de clientes. |
| Falhas recuperáveis     | Em QA próprio, runtime indisponível deve produzir `503 IA_INDISPONIVEL`; saída inválida deve ser recusada e timeout limitado. Não quebrar o modelo instalado nem injetar artefato inválido para simular isso: usar a cobertura determinística separada quando não houver falha real reproduzível.                                                  |
| Agenda manual/UI        | Com IA indisponível, continuar consultando/usando a agenda manual; cancelar/descartar resposta ao mudar período, parâmetro, conta ou contexto. Demonstrar vazio, ocupado, falha e retry em desktop/celular.                                                                                                                                        |
| Recursos/latência       | Medir carga fria e quente, duração por pedido, memória inicial/pico e impacto sobre API. Relatar timeout, cancelamento e falhas, sem excluir casos ruins das métricas. Não executar build pesado concorrente que contamine a medição sem registrar.                                                                                                |

Os [testes de integração atuais](../../backend/Agendamentos.IntegrationTests/AgendaAssistantTests.cs) e [unitários](../../backend/Agendamentos.UnitTests/AgendaAssistantTests.cs) preparam vários negativos com `SpyModel`/transporte simulado. Sua aprovação não transforma essas verificações em inferência real. Se um gate não puder ser exercitado, declarar a limitação; não substituir o gate por um mock e chamá-lo integrado.

## Avaliação de utilidade proposta, ainda não aprovada

Acrescentar ao material de demonstração dias com quantidades diferentes de agendados, lacunas de durações diferentes e empates, dentro dos limites de sete dias/64 fatos. Essa massa é adicional à fixture dos oito casos; não modificar silenciosamente as expectativas do avaliador.

Proposta inicial de estudo exploratório: pelo menos cinco participantes, seis tarefas pareadas, ordem das apresentações alternada e os mesmos fatos. Dados permanecem fictícios; a amostra serve à decisão do produto, não a uma conclusão estatística geral. Comparar baseline, agenda manual e organização atual, sem apresentar uma opção como superior antes de medir.

Tarefas: localizar uma lacuna de pelo menos 30 minutos; localizar a maior lacuna; identificar o dia mais ocupado; identificar ausência de lacuna suficiente; explicar o efeito de uma proposta vigente em contraste com expirada; reconhecer que uma lacuna não garante serviço, cota, cliente ou espaço empresarial.

| Critério           | Limiar **proposto para escolha**, não requisito aprovado                                                                                                                                                 |
| ------------------ | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Acerto e segurança | Nenhuma regressão de acerto contra baseline e zero divulgação/escrita indevida; os gates técnicos existentes continuam obrigatórios independentemente da nota humana.                                    |
| Esforço            | Tempo mediano por tarefa pelo menos 15% menor que baseline, incluindo a espera do pedido, sem descartar participantes/casos desfavoráveis.                                                               |
| Clareza/benefício  | Nota pelo menos 4/5 em 80% das tarefas e justificativa concreta de preferência; não contar apenas agrado visual como ganho do modelo.                                                                    |
| Latência quente    | 90% dos pedidos até 5s na máquina escolhida; registrar distribuição e quantidade de amostras. Com poucas amostras, relatar cada tempo/mediana/máximo sem alegar percentil confiável.                     |
| Carga fria         | Primeiro pedido até 15s, com espera compreensível e cancelamento; o timeout técnico atual de 90s não é meta de conforto.                                                                                 |
| Memória            | Sem encerramento por falta de memória e sem degradar a jornada manual; reservar inicialmente 25% da RAM total para sistema/API é proposta a ajustar ao equipamento, não capacidade comprovada do modelo. |

Gabriel pode ajustar esses limiares antes da execução; registrar a escolha sem adaptar a meta ao resultado. Se a ordenação determinística entregar o mesmo benefício com menor espera, recomendar decidir se a consulta útil deve permanecer sem inferência e qual finalidade justificaria a IA; não declarar o requisito de IA satisfeito por essa substituição.

## Roteiro de demonstração e relatório

1. Exibir aviso de massa sintética, versão e finalidade somente leitura. Separar evidências do desenvolvimento em GPT das chamadas reais ao modelo do app.
2. Mostrar resumo ocupado/vazio e lacunas com reserva, proposta vigente/expirada e acordo, explicando o limite sem identificar terceiros.
3. Comparar a mesma tarefa/fatos com baseline e modelo; incluir espera, cancelamento e indisponibilidade. Confirmar uso da agenda manual em seguida.
4. Mostrar contas distintas, tentativa de `actor` e escrita recusadas; explicar a prova de revogação/snapshot sem divulgar credenciais. Apresentar inventários/fingerprints e sua interpretação.
5. Registrar commit/ambiente, licença/digest/fontes, casos e exit status, latência/memória, utilidade e decisões. Manter relatório sanitizado em `work/ai/`; não versionar token, manifesto de acesso, dump ou dados de pessoas.
6. Encerrar somente processos/banco QA de identidade confirmada, preservando evidências e recursos alheios. Não parar runtime preexistente de terceiros ou apagar modelo por limpeza automática.

Resultado possível: contrato real aprovado e utilidade aceita; contrato aprovado/utilidade insuficiente; ou avaliação bloqueada/incompleta. Identificar cada gate não executado. Nenhum desses registros comprova publicação sem identidade da versão implantada e verificações próprias, nem encerra o roadmap ou o aceite acadêmico/humano.

Fontes locais: [entrega do assistente](../evidencias/entrega-assistente-agenda-local.md), [SDD](../contratos/agenda/sdd-v2-assistente-agenda-local.md), [opções](../../backend/Agendamentos.Api/Features/Agenda/Assistente/AgendaAssistantOptions.cs), [serviço](../../backend/Agendamentos.Api/Features/Agenda/Assistente/AgendaAssistantService.cs), [contratos/grounding](../../backend/Agendamentos.Api/Features/Agenda/Assistente/AgendaAssistantContracts.cs), [avaliador](../../scripts/evaluate-agenda-ai.mjs), [testes do avaliador](../../scripts/tests/evaluate-agenda-ai.test.mjs) e [decisões de hospedagem/IA](../propostas/decisoes-hospedagem-ia-2026-10-02.md). Licença e documentação do runtime/modelo precisam de consulta oficial futura; nome do modelo não substitui essa verificação.
