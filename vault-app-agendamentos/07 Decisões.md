---
tags: [agenda, decisoes]
atualizado_em: 2026-10-01
---
# Decisões vigentes

Implementação/testes da ADR-49 em `99d0a4e`, somente local; [versão verificada](../docs/retomada-rodada-noturna-2026-10-01.md).

**Decisão técnica local ADR-49, após checkpoint `9ab1aaf`:** exportação pessoal básica gratuita usa snapshot coerente, DTOs explícitos, limites sem truncamento e reconsulta da credencial após serializar. Não exporta empresa/financeiro/segredos nem implementa exclusão/retenção. [ADR](../ADR.md), [SDD](../docs/sdd-v2-exportacao-pessoal.md), [commits e verificação](../docs/retomada-rodada-noturna-2026-10-01.md). Implementada/testada localmente; sem integração/publicação.

**Decisão técnica local ADR-48:** primeira fase da IA organiza fatos mínimos da própria agenda; lacunas são calculadas pela aplicação em janela explícita. Revalidar credencial e snapshot após inferência, sem escrita. Feature desabilitada por padrão; inferência real/utilidade e fase empresarial continuam abertas. A autorização desta rodada limita o trabalho a commits locais. [ADR](../ADR.md) e [contrato](../docs/sdd-v2-assistente-agenda-local.md).

| Decisão | Efeito prático | Fonte |
| --- | --- | --- |
| V2 é o domínio único | Rotas/tabelas antigas foram retiradas; seus dados eram fictícios. | ADR-36 |
| Corte não tem `Down` operacional | Recuperação por backup isolado ou correção para frente. | ADR-37 |
| Piloto não é assinatura | Flag separada, administração por CLI com motivo/auditoria, capacidade existente. | ADR-38 |
| Dono atende por acordo explícito | Proposta própria fixa identidade/papel, exige aceite; desativar espaço preserva compromissos. | ADR-40 |
| Link empresarial não toma conta existente | Só nasce com identidade pendente e convite próprio; senha ativa conta sem aceitar vínculo. | ADR-41, publicado `681e9e5` |
| E-mail não verificado no piloto | O link manual prova posse, não titularidade do endereço; `EmailConfirmed=false` até existir verificação real. | ADR-41, publicado `681e9e5` |
| Merges autônomos só neste repositório | Revisão e verificações continuam obrigatórias; a permissão não se estende a outro projeto. | Gabriel, 28/09/2026 |
| Sem novas despesas | Não contratar serviços, aumentar planos nem usar IA paga sem limite autorizado. Não apagar dados reais. | Gabriel, sessão do projeto |
| Comunicação inicial local | E-mails primeiro em caixa de testes, sem afirmar envio real a clientes. | Gabriel, 28/09/2026 |
| Fila local preserva histórico | Jobs transacionais com agenda, captura persistida e `Down` bloqueado; publicada em `bb28b1f`. | ADR-42, 29/09/2026 |
| Proposta reserva alternativa sem alterar original | Linha separada, prazo, GiST entre propostas e revalidação serializável contra reservas; publicada em `07e4298`. | ADR-43, 29/09/2026 |
| Transferência guarda origem e exige serviço compatível | Mesmo atendimento muda só após aceite; novo profissional exige catálogo centralizado e `AgendaGerir`; migration faz backfill das origens. Publicada em `7fad2e3`. | ADR-44, 29/09/2026 |
| Escala do acordo é versionada | Proposta nova não edita períodos antigos; troca do vínculo espera aceite e resolução dos atendimentos futuros incompatíveis. Integrada em `c4f7328`, ainda não publicada. | ADR-45, 29/09/2026 |
| Saída automática confirmada após aprovação e resolução explícita | Na data aprovada ou depois, worker encerra sem novo clique apenas com todos os afetados resolvidos. Horário passado e proposta pendente não resolvem atendimento `Agendado`; transferência aceita compatível resolve. Pedido sem resposta nunca encerra vínculo. Implementação integrada em `fc7eb0b` pela [PR #33](https://github.com/emmanuelulb/app-agendamentos/pull/33); fora da produção. | [ADR-47 no commit validado](https://github.com/emmanuelulb/app-agendamentos/blob/1d11cae6e9e3684c5ffa1cd99583536375acac9e/ADR.md), Gabriel, 29/09/2026; ADR-46 preservado como decisão inicial |
| IA nova e local | Resumir agenda e explicar períodos livres a partir de dados autorizados, sem alterar atendimento. | Gabriel, 28/09/2026 |
| Vault vivo | Atualizar estas notas à medida que código/produto/publicação evoluem; não esperar o fim do roadmap. | Gabriel, 28/09/2026 |

Preços, provedor de cobrança, política de retenção e uso de e-mail real ainda não foram definidos. Não inventar esses valores na implementação. Os ADRs anteriores permanecem como histórico, mesmo quando decisões posteriores os substituem.

Fonte normativa append-only: [ADR.md](https://github.com/emmanuelulb/app-agendamentos/blob/main/ADR.md). Próximo destino das escolhas: [[08 Roadmap]].
