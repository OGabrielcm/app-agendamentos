# Ensaio isolado de restauração do esquema v2 atual

Plano registrado antes do código em `b45642b`: [contrato e limites](../planejamento/plano-ensaio-restauracao-v2-atual.md). Aplicação permanece `2470624`; a mudança adiciona evidência operacional, sem API/UI/modelo/migration novos. Somente local, sem integração/publicação.

## Mudança e prova

`scripts/tests/test_backup_restore.py` preserva as quatro fases históricas e acrescenta `current-v2`, determinada pela última migration existente no projeto. O histórico aplicado deve corresponder a todos os arquivos de migrations, evitando validar somente um esquema antigo. Na execução atual: **24 migrations, até `20260929183135_AddCompanyMembershipExits`; 26 tabelas; três exclusões contextuais**.

O seed exclusivamente sintético cria uma conta desativada e sem senha/token, cliente com domínio `.invalid`/telefone fictício, serviço, atendimento particular e evento de auditoria. Cinco registros relacionados são exportados pelo `export_snapshot` existente e restaurados pelo `verify_restore` em outro PostgreSQL descartável. Inventário e fingerprints devem ser idênticos; cada uma das cinco tabelas deve conter exatamente um registro. O log mostra contagens calculadas, sem conteúdo/contatos/credenciais.

Presença de tabelas posteriores ao piloto (fila local, caixa local, propostas, convites e saída) também é verificada. A restauração com checksum incorreto e a cópia byte a byte sem constraint obrigatória devem ser rejeitadas; fases antigas conservam suas proteções por versão. O esquema atual foi restaurado com dados; comunicação/propostas/saída permanecem sem registros neste seed. O ensaio não comprova sozinho todas as regras de negócio desses pacotes.

Primeira execução ampliada falhou porque `subprocess.run(text=True)` no Windows enviava texto acentuado em codificação local ao PostgreSQL UTF-8. Correção no helper do teste: transporte `encoding='utf-8'` e leitura do SQL EF `encoding='utf-8-sig'`. Massa acentuada preservada; nenhuma assertion relaxada. O ensaio seguinte passou integralmente em 41,022s. **Versão final após melhoria da contagem: 1/1 aprovado, 41,097s, exit0**, em `work/evidence/retomada-backup-current-v2-final.log`; compilação/sintaxe Python aprovada, exit0.

Comandos: Python313 existente, `python -m py_compile scripts/tests/test_backup_restore.py` e `python -m unittest discover -s scripts/tests -p test_backup_restore.py -v`. DLL Release/SDK10, ferramenta manifestada EF10.0.11 e PostgreSQL18.6 existentes. Há **um método de teste**, com cinco fases válidas e casos negativos; não relatar cinco novos testes independentes.

Revisão independente `gpt-6.1-sol/high` conferiu diff/migrations/seed/histórico/isolamento/limpeza/asserções, sem bloqueador. Observação opcional sobre contagem fixa no log foi corrigida e re-revisada: valores agora vêm do inventário. Revisor não executou Docker; os resultados reais pertencem ao agente executor.

## Isolamento e limites

Teste cria nomes aleatórios próprios e faz limpeza em `finally`, preservando bancos/containers alheios. Dump e arquivos de ambiente são temporários, exclusivamente sintéticos e não entram em Git. Não houve uso de `.env`, base ativa, backup pessoal ou produção, nova credencial real, configuração de segurança, reparo/restart do Docker ou inferência IA.

Como somente teste/documentação mudam, os **222 PostgreSQL/oito E2E reais** da [retomada](validacao-retomada-docker-2026-10-01.md) continuam aplicáveis ao mesmo código de aplicação. Build/publish/unitários/frontend anteriores conservam sua versão; não foram repetidos sem alteração. CI remoto novo e aceite humano continuam pendentes, sem novo push/PR/merge/deploy.

Esta fatia contribui a N0.3/A3 e D14 da demonstração; não encerra toda a massa multicontexto, o roteiro/defesa ou o programa acadêmico. Próximo avanço independente pode preparar a massa de demonstração com duas empresas/papéis distintos nos mecanismos QA existentes. IA real, decisões de fechamento/ausência, financeiro/planos, privacidade/retenção, manutenção restante e transporte externo continuam no [roadmap](../planejamento/plano-rodada-noturna-2026-10-01.md), sem cortes de requisitos ou aceite UX presumido.
