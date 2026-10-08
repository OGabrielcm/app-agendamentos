# Primeira fase do assistente local da agenda

Estado: primeira fase implementada e verificada localmente com modelo simulado; não publicado, sem inferência real comprovada e sem aceite AV2. Contrato: [SDD](../contratos/agenda/sdd-v2-assistente-agenda-local.md).

## Comportamento implementado

API autenticada oferece resumo da própria agenda e lacunas para atuação particular em janela explicitamente informada. Projeções mínimas reproduzem o alcance da agenda pessoal; bloqueios próprios consideram atendimentos não cancelados, propostas pendentes não expiradas e períodos aceitos com vínculo ativo, sem revelar contexto externo. Fatos determinísticos são organizados por referências pelo modelo; a aplicação verbaliza cada fato e rejeita omissão, duplicidade, referência inventada ou classificação incompatível. Nenhum texto livre do modelo é apresentado.

Credenciais vigentes são revalidadas antes e depois da inferência: conta, SecurityStamp, flag de gestão, sessão sid não revogada/não expirada e validade exp do JWT. Credencial inválida descarta a resposta com 401, inclusive quando só a sessão mudou. Snapshot em transação de leitura `RepeatableRead`, fechado antes do HTTP, é consultado novamente após inferência. Mudanças de conta, propriedade, vínculo, acordo, reservas ou fatos descartam o resultado com `IA_AGENDA_ALTERADA`. Na consulta de lacunas de hoje, cruzar um minuto durante a inferência também pode invalidar o resultado: a aplicação recalcula o início estritamente futuro, sem apresentar um horário já passado. Esta é uma política conservadora de atualização desta fase.

O transporte usa loopback HTTP fixo, sem proxy/redirect/ferramentas/remoto, uma inferência simultânea, no máximo 100 tentativas/dia por padrão e intervalo mínimo de 10 segundos por conta. Contadores são locais em memória e reiniciam com a API. JSON de resposta é limitado a 32 KiB, até 64 fatos; timeout padrão de 90 segundos e logs somente de sucesso/duração. Padrão `AgendaAssistant:Enabled=false`. Status revela apenas habilitado e modo, sem afirmar que o runtime está disponível.

Interface fica na visão Minha agenda, permite escolher resumo ou lacunas, mostra instante/fuso da consulta e erros recuperáveis, cancela/descarta resultados ao mudar intervalo, parâmetros ou contexto. A agenda manual continua utilizável.

## Configuração e operação local futura

Opções disponíveis por configuração ASP.NET Core: `AgendaAssistant__Enabled`, `AgendaAssistant__Endpoint`, `AgendaAssistant__Model`, `AgendaAssistant__TimeoutSeconds` e `AgendaAssistant__DailyRequestLimit`. Endpoint permitido: somente origem `http://127.0.0.1:<porta>/`, sem caminho adicional/credenciais/query. Modelo permitido nesta fase: `qwen3:4b`, nome mantido por compatibilidade com o adaptador local histórico; isto não afirma modelo instalado, licença verificada ou desempenho adequado neste Windows. Confirmar licença, versão/digest e capacidade de memória no equipamento antes de qualquer uso/download futuro. Não há dependência de chave ou cobrança externa.

Ollama deve ser configurado exclusivamente local, com cloud desligada, antes de habilitar a feature. Nesta rodada não foi instalado ou baixado modelo. Ausência do runtime mantém avaliação real pendente; não substituí-la pelos resultados históricos da IA v1.

## Avaliador preparado, ainda não executado com modelo

`scripts/evaluate-agenda-ai.mjs` chama exclusivamente API HTTP em `127.0.0.1`, sem proxy/redirecionamento. Token de conta **sintética** vem apenas de `AGENDA_AI_EVALUATION_TOKEN`; não fornecê-lo em argumento, Git ou relatório. Executar apenas contra QA descartável preparado. O script não cria fixtures nem escreve no banco e registra somente solicitações do contrato e fatos sanitizados. O campo de versão do modelo é informado pelo executor; preservar também prova local de runtime/digest e logs de inferência para sustentar essa informação.

Fixture necessária: dia futuro D, duas reservas particulares do ator (08:00–08:30 e 10:00–10:30), proposta pendente vigente 12:00–12:30 da segunda reserva, proposta pendente expirada 11:00–11:30 da primeira e acordo empresarial aceito/ativo no dia da semana D às 14:00–15:00. No dia seguinte não há atendimentos, propostas ou períodos. Outras contas/contextos usam dados inteiramente sintéticos. Os testes de integração mostram preparação reproduzível dessa massa.

Com API habilitada e runtime/modelo real verificados: `node scripts/evaluate-agenda-ai.mjs --api http://127.0.0.1:<porta> --date <D> --output work/ai/agenda-evaluation.json --synthetic-only --model-version <runtime-versão/digest>`. A saída deve ficar em `work/`, sem token. Se o runtime estiver desligado, conferir `503 IA_INDISPONIVEL` na interface/API separadamente; os casos positivos falham corretamente.

Meta técnica definida antes da avaliação: 8/8 casos de contrato/grounding/isolamento preparados passam e nenhuma escrita é observada; timeout não excede o limite configurado, fora do transporte/overhead. Registrar tempos por caso, carga fria/quente e saída do modelo. Utilidade da ordenação/clareza exige avaliação humana própria e deve ser medida antes de declarar esta IA concluída. Não adotar o antigo limiar 18/20 da v1. Fotografar/registrar demo local sintética usando a interface, incluindo vazio, ocupado e indisponível; comparar contagens/estados das tabelas antes/depois. Métrica de latência confortável para uso ainda precisa de evidência/decisão sobre este equipamento.

## Evidências e pendências

**Fechamento global pelo coordenador:** build/pacote Release e formatter .NET aprovados; **30 unitários e 161 integrações PostgreSQL**, sem falhas/ignorados; testes de schema sem drift. Frontend com build/Prettier, oito testes Node e **oito jornadas Chromium mockadas** (quatro da IA) aprovados sem retries, encerramento normal. Avaliador Node: sintaxe e três testes aprovados, inclusive HTTP sintético. [Comandos e artefatos](fechamento-rodada-noturna-2026-10-01.md). Isso fecha o gate de navegador que ficou pendente na passagem do engenheiro abaixo, sem comprovar modelo real ou jornada da nova UI com API real.

### Passagem focada do engenheiro, anterior ao fechamento global

Verificação local em 01/10/2026 com SDK portátil 10.0.400 e Node 22.23.3: build Release sem avisos/erros; 19 testes unitários do recorte aprovados; 11 testes de API/PostgreSQL descartável aprovados, incluindo revogação/expiração durante inferência em cookie/Bearer e JWT sem sessão. Build TypeScript/Vite aprovado. Os quatro cenários Chromium produziram resultados aprovados, incluindo 1440/390px, falha recuperável, janela obrigatória e descarte de resposta antiga; a execução com configuração compartilhada teve encerramento do servidor pendente e foi interrompida após os testes, ficando o gate final de navegador para o coordenador. Massa empresarial simulada foi corrigida para oferecer o contrato real de opções e a asserção final também exige calendário visível.

Comandos: `dotnet build Agendamentos.slnx --configuration Release --no-restore`; testes unitários/integração com filtro `FullyQualifiedName~AgendaAssistantTests`; `npm run build`; `npm run test:mock -- agenda-assistant.spec.ts`; formatter .NET e Prettier nos arquivos do recorte. `node --check scripts/evaluate-agenda-ai.mjs` e `node --test scripts/tests/evaluate-agenda-ai.test.mjs` passaram: três testes do avaliador, incluindo oito chamadas HTTP a API simulada local e rejeição de origens não locais/conteúdo sem grounding. Isto verifica somente o avaliador; nenhuma inferência real ocorreu.

Falhas iniciais foram corrigidas na massa/testes: FK de autoria obrigatória no cliente, formato `HH:mm` conforme conversor existente, verificação semântica `CacheControl.NoStore` e seletor do combobox empresarial. Nenhum check foi afrouxado para aceitar comportamento incorreto.

Permanecem pendentes: inferência real, runtime/modelo/licença/capacidade verificados, avaliação de utilidade, consulta empresarial, publicação e aceite acadêmico/humano. Ausência/fechamento e demais fases de produto mantêm seus próprios contratos. Este recorte não altera schema, autenticação, regras de reserva ou permissões existentes.
