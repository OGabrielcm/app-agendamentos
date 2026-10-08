# Operação automatizada no Mac — E4

Autorizada por Gabriel: execução no Mac, sem novos serviços pagos. Não usa modelo de IA para executar rotinas.

## Rotina instalada

LaunchAgent com.gabrielcartaxomerces.agenda.operations, intervalo de 15minutos e execução ao carregar a sessão do usuário. Verifica interface e /health/ready por HTTPS com certificado validado. A cada 24horas gera snapshot privado e verifica restauração em PostgreSQL 18.6 temporário no Docker. Retenção de 7dias; a última cópia verificada e cópias pendentes são preservadas quando não há nova prova válida.

Depende de Mac ligado, conectado e Docker disponível para restauração. Não é monitoramento 24x7 independente do responsável. A meta de atualização é 24horas mais o intervalo de checagem; pausas do computador suspendem essa garantia. Não há retorno automático de dados para produção.

Arquivos operacionais: ~/Library/Application Support/AgendaOperations. Permissões 0700 na pasta e 0600 no estado/configuração/backup. O script usa a chave SSH já configurada no projeto, sem copiar a chave para o repositório. O estado registra falhas e recuperações; notificações são solicitadas ao macOS apenas quando há mudança relevante.

## Backup consistente

scripts/ops_backup.py exporta snapshot PostgreSQL sob transação de leitura e usa esse mesmo snapshot no pg_dump. O pacote contém dump e inventário de todas as tabelas públicas, evitando comparar um dump antigo com dados modificados depois. Na restauração isolada, confere inventário/checksums e as duas constraints de sobreposição. O container temporário criado para a prova é removido; o pacote privado permanece.

Falha de exportação não produz pacote aprovado. Falha de restauração mantém cópia pendente, sem apagar a última válida. A remoção por retenção é limitada a arquivos registrados pelo agente dentro da pasta própria. Backups anteriores de outras execuções não são removidos.

## Operar

- Executar manualmente: python3 scripts/ops_runner.py --config CAMINHO_DA_CONFIGURACAO
- Forçar nova cópia: acrescentar --force-backup.
- Testar aviso claramente identificado: acrescentar --test-alert.
- Instalar/atualizar: python3 scripts/install_ops_agent.py; após publicar API E4, usar --report-to-api.
- Parar: launchctl bootout gui/UID/com.gabrielcartaxomerces.agenda.operations. O UID é o retornado por id -u.

O estado da API é alimentado por CLI autenticada via SSH; não há endpoint público para forjar sucesso de backup. A data da última cópia continua sendo a do snapshot, mesmo quando sua verificação ocorre depois.

## Recuperação de produção

1. Selecionar pacote verificado e conferir SHA256.
2. Restaurar em banco separado e conferir inventário, constraints e migrations.
3. Antes de trocar tráfego, revisar alterações de acesso posteriores ao backup e revogar sessões restauradas; trocar a chave JWT se necessário ao incidente.
4. Validar login, permissões e fluxo de reservas no banco restaurado.
5. Fazer a troca somente com decisão explícita do responsável. Nunca sobrescrever a base ativa automaticamente.

O tempo de restauração isolada é medido nos resultados; prazo de recuperação completa depende de diagnóstico e decisão de troca. Testes locais não provam recuperação de uma indisponibilidade total do provedor.

## Evidências iniciais

Snapshot QA restaurado: 16tabelas antes da tabela operacional, 17 após. Snapshot de produção também restaurado sem modificar a base ativa. Retenção validada em pasta temporária; falha por porta local indisponível e recuperação detectadas. LaunchAgent registrado e primeiro ciclo automático terminou sem problemas. Recebimento humano da notificação depende de confirmação e permissões do macOS.
