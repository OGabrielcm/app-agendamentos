# Entrega interna da v2 — 28/09/2026

Versão de aplicação publicada: `5614a972019226061d0bb2836a08ef5fea9dd7e9`, após merge autorizado da PR #18 e CI aprovada. O piloto empresarial posterior pertence a outra branch/PR; não está incluído nesta publicação.

- Interface: https://app-agendamentos-alpha.vercel.app — Vercel `dpl_BeesTF6pLrDsdi9jeNo7cdEWaQP1`; bundle `index-CZfMyJ3Y.js` conferido.
- API: https://api-production-ef992.up.railway.app — Railway `d7217b4c-307c-4864-a086-397157f5019e`; readiness saudável e somente implantação nova ativa.
- PreDeploy de migration retirado depois do corte; nenhum novo serviço, plano ou consumo pago de IA contratado.

## Publicação e integridade

Página temporária de manutenção preparada antes da interrupção. API antiga parada, backup final gerado/restaurado e migration ensaiada antes da aplicação real. Após o corte, a comparação direta preservou os valores das colunas preexistentes de 11 tabelas compartilhadas. Contas, sessões e auditoria permaneceram. Cinco tabelas fictícias v1 removidas; 16 migrations aplicadas; três exclusões de conflito contextuais presentes.

Backup pós-corte restaurado em PostgreSQL descartável e inventário idêntico: 22 tabelas. Monitor do Mac reinstalado na pasta original atualizada, preservando configuração SSH e histórico; ciclo automático concluído sem falhas. Gabriel confirmou o recebimento do alerta de teste após reenvio.

## Verificações executadas

Login e sessão anteriores ao corte; recarga e logout; cadastro de cliente/serviço e reserva pela UI; conflito 409 sem duplicação; série com prévia e gravação de duas ocorrências; cancelamento pela equipe e pelo link anônimo; conclusão e falta; isolamento entre duas contas; gerência de contas negada ao perfil comum; empresa em rascunho sem operação; rotas v1/assistente ausentes. Escritas conferidas diretamente no PostgreSQL. Dois atendimentos exclusivamente QA receberam data passada como pré-condição de conclusão/falta.

Capturas Chromium 1280×800 e largura móvel 390 foram abertas e conferidas. A primeira captura móvel foi substituída porque ainda mostrava carregamento. Isso não equivale a teste em aparelho físico ou Safari. Essa confirmação humana segue pendente.

## Demonstração

1. Entrar com uma conta existente; recarregar a página e observar continuidade da sessão.
2. Em Atuação particular, cadastrar cliente com nome/e-mail/celular e serviço com duração/preço.
3. Na Agenda, escolher data futura, cliente e serviço; criar atendimento e conferir o calendário.
4. Gerar o link do cliente e abri-lo em janela sem login; cancelar e conferir a mudança na agenda.
5. Criar uma série pela prévia e ajustar qualquer ocorrência em conflito.
6. Em Empresas, criar um rascunho. Esta publicação ainda não permite ativação empresarial pela interface.

E-mails, financeiro, assinaturas e nova IA não estão entregues. A IA antiga foi removida; a futura função continua obrigatória para a entrega completa. O piloto administrativo e sua interface estão sendo preparados separadamente.

## Estado residual e evidências

Foram preservadas duas contas QA sem gerência global, um cliente e serviço contextuais, uma empresa em rascunho e seis atendimentos de demonstração (incluindo série, cancelados e resultados). Não houve exclusão de dados reais. Identificadores, credenciais de QA, inventários e backups permanecem somente nos arquivos privados de operação.

Evidências privadas da rodada: `work/release-v2-20260928/`, com manifesto das implantações, comparações de schema, backups, resultados e inventário das capturas. Backups permanecem em `~/Library/Application Support/AgendaOperations/backups/`. Imagem Docker local `app-agendamentos:v2-5614a97` disponível para reprodução. Nenhuma restauração foi feita sobre o banco ativo.

## Piloto empresarial publicado na mesma data

A entrega subsequente `5aefd41` acrescentou acesso por piloto, separado de assinatura, e telas de convites/permissões. A API Railway `ef4a0d3a-7292-457d-ac15-f99a8d7492bf` e a interface Vercel `dpl_BCxddwS2fWSqubnTgi1XTFXJsQsL` foram promovidas. Migração aditiva 16→17 ensaiada em backup, comando temporário retirado e backup posterior restaurado.

No domínio público, uma empresa e duas contas QA concluíram a jornada: ativação idempotente por CLI, convite/aceite, concessão e revogação de espaço, cadastro, reserva e desativação com cancelamento autorizado. SQL confirmou `AssinaturaAtiva=false`, `PilotoAtivo=false` ao final, capacidade cinco, vínculo ativo e um evento por transição de piloto. O atendimento QA permaneceu registrado como cancelado. O piloto não foi liberado indiscriminadamente às empresas existentes; ativação continua por comando administrativo para uma empresa específica. A experiência em celular físico ainda aguarda confirmação humana.
