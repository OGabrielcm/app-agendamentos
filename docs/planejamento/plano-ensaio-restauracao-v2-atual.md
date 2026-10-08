# Plano — ensaio de restauração do esquema v2 atual

Plano antes do código, sobre aplicação `2470624`/checkpoint documental `c79eac5`. Retomada autorizada para gates e próxima fase pequena/reversível do roadmap, sem ação remota. [N0.3/A3](plano-rodada-noturna-2026-10-01.md) e [operação](../operacao/operacao.md) exigem massa sintética/demonstração e recuperação verificável.

## Lacuna verificada e recorte

`scripts/tests/test_backup_restore.py` passou integralmente após a retomada do motor, mas suas fases terminam em `AddCompanyPilotAccess`. Não comprova um backup com as migrations posteriores de comunicação/propostas/acordos/saída nem conservação de registros v2 após restore. Estender este teste, mantendo todas as fases e o caso negativo existentes.

1. Acrescentar fase atual até `20260929183135_AddCompanyMembershipExits`, última migration existente. Conferir quantidade de migrations/tabelas e presença das tabelas específicas posteriores ao piloto; não confiar apenas no nome da fase.
2. Inserir somente massa sintética explícita no container que o teste acabou de criar: conta, cliente, serviço, atendimento particular e evento de auditoria. Sem cadastro com senha utilizável/token, contatos reais, banco externo, volume persistente ou conexão herdada.
3. Exportar pelo mesmo `export_snapshot` e restaurar pelo `verify_restore`, comprovando inventário/fingerprints idênticos e três exclusões contextuais; dados não vazios devem estar presentes no inventário. Nenhuma alteração em migration/modelo ou algoritmo de produção é necessária.
4. Verificar também rejeição por checksum incorreto e por proteção contextual ausente. Manter limpeza no `finally`, apenas containers criados por este teste.

## Verificação e entrega

Executar antes/depois o teste PostgreSQL/backup real existente; validar sintaxe Python e diff, revisar asserções contra o esquema e o isolamento, atualizar operação/changelog/progresso/vault afetados e conferir links. Como só teste operacional/documentação mudam, os 222 PostgreSQL/oito E2E da aplicação continuam válidos; não repetir suites sem causa nova.

Não implementar UX, financeiro, IA, política de retenção ou comandos destrutivos de produção. Não introduzir pacote/runtime novo ou fixture que lê dados reais. Sem `/plan` ou `/go` instalados no projeto: usar contrato escrito, código, prova real e commit local. Entrega é evidência de restauração sintética, não ensaio de backup real nem publicação.
