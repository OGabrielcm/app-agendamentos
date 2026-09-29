---
tags: [agenda, operacao, publicacao]
atualizado_em: 2026-09-28
---
# Publicação e operação

**Endereço interno publicado:** https://app-agendamentos-alpha.vercel.app. API: https://api-production-ef992.up.railway.app. A interface usa `/api` pela mesma origem; Railway executa .NET com PostgreSQL privado.

**Base v2 verificada:** commit `5614a97`, Vercel `dpl_BeesTF6pLrDsdi9jeNo7cdEWaQP1`, Railway `d7217b4c-307c-4864-a086-397157f5019e`. O corte preservou 11 tabelas compartilhadas, eliminou cinco tabelas fictícias, aplicou 16 migrations e manteve três exclusões contextuais. O backup pós-corte foi restaurado em banco descartável: 22 tabelas.

**Piloto:** merge da PR #19 em `5aefd41`; API Railway `ef4a0d3a-7292-457d-ac15-f99a8d7492bf` publicada na época (substituída pelo recorte seguinte), com migração aditiva 17 ensaiada. Interface Vercel `dpl_BCxddwS2fWSqubnTgi1XTFXJsQsL`. O domínio público serviu a jornada completa: piloto ativado manualmente, convite aceito, permissão concedida e revogada, atendimento criado e cancelado após desativação. A leitura SQL confirmou `AssinaturaAtiva=false`, `PilotoAtivo=false` após o teste, vínculo ativo, reserva cancelada e exatamente um evento de ativação/desativação. Backup pós-publicação restaurado sem problemas: `agenda-20260928T223039Z-5af5e617.tar`. O preDeploy temporário foi removido.

**Gestão empresarial:** merge da PR #21 em `a705e08`; API Railway `ecd8de18-aca1-49f3-a8a5-98bc591c9414` e interface Vercel `dpl_EqaoYdeaH3779jmDWrNiC92YdHFF` publicados no domínio atual. Sem migration. A jornada pública com conta sintética validou configurações, proposta/aceite do dono e reserva dentro do período; a reserva foi cancelada e o piloto desativado. Consulta à API confirmou assinatura e piloto inativos ao final. Backups restaurados antes (`agenda-20260928T231323Z-bebdd036.tar`) e depois (`agenda-20260928T232051Z-a06e7e40.tar`); monitor sem falhas. [Relatório de entrega](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-gestao-empresarial.md).

**Regra para novas publicações:** confirmar commit e CI; backup recente com restauração; revisar SQL da migration; aplicar mudança compatível de forma controlada; verificar `/health/ready`, sessão, autorização, conflitos e persistência no domínio; conferir que preDeploy temporário foi retirado. Nunca executar `Down` do corte nem restaurar backup sobre a base ativa sem procedimento de recuperação aprovado.

**Próximo corte em revisão:** a migration de cadastro pelo convite é aditiva e passou em backup restaurado local (21 tabelas compartilhadas preservadas, 17→18 migrations). Ainda não está em produção. Aplicá-la antes de trocar API é compatível apenas enquanto não houver link empresarial novo; após emissão, a API anterior não é retorno seguro porque não verifica revogação. Confirmar ausência de instâncias antigas antes de liberar a interface e corrigir para frente se houver falha. O `Down` foi bloqueado. [Contrato](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/sdd-v2-cadastro-pelo-convite.md).

O monitor do Mac roda a cada 15 minutos e mantém backups verificados com retenção de sete dias. Gabriel confirmou o recebimento do alerta após reenvio. A confirmação em aparelho físico continua separada do teste automatizado de viewport móvel. Configuração SSH, senhas, arquivos de backup e evidências privadas permanecem fora do Git e deste vault.

Fontes: [operação](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/operacao.md), [entrega da base](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-v2-interna.md) e [[09 Qualidade e testes]].
