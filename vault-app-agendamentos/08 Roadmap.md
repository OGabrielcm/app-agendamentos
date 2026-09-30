---
tags: [agenda, roadmap]
atualizado_em: 2026-09-29
---
# Roadmap de entrega

**Feito:** base v2/corte da v1, piloto, gestão empresarial, cadastro por convite e comunicação em caixa local publicados e verificados em contas QA, sem simular assinatura ou entrega de e-mail.

**Último pacote completo publicado:** [comunicação em caixa de testes local](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-comunicacao-local.md), sem provedor externo ou alegação de entrega real.

**Primeira fatia de mudanças publicada:** [proposta de horário com aceite](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-propostas-atendimento.md), rota direta bloqueada e aviso na caixa local.

**Transferência publicada:** [profissional/espaço de destino com aceite do cliente](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-transferencia-atendimento.md), preservando atendimento e preço/duração. Catálogo por profissional com novo serviço/preço, alterações de acordo, saídas, ausências e fechamento continuam posteriores. “Mudanças e resolução” ainda não está concluído.

**Integrada, não publicada:** [alteração dos horários do acordo](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/sdd-v2-alteracao-acordo-horarios.md) em `c4f7328`, com proposta, aceite do profissional e bloqueio até resolver atendimentos futuros afetados. Railway recusou o upload da nova API; versão anterior restaurada. [Retomada mínima](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/publicacao-acordo-horarios-pendente.md). Condições financeiras do acordo, saídas, ausências e fechamento seguem abertos.

**Saída em revisão, não integrada/publicada:** [solicitação, aprovação e resolução](https://github.com/emmanuelulb/app-agendamentos/blob/feature/company-membership-exit/docs/sdd-v2-saida-vinculo.md) têm conclusão automática confirmada por Gabriel para a data aprovada ou depois, apenas com resolução explícita de todos os atendimentos afetados. Horário passado e proposta pendente não resolvem atendimento `Agendado`. Esta rodada autoriza correções, verificações e merge após revisão da PR; publicação está fora do escopo. Ausência e fechamento continuam posteriores.

**Próximos recortes:**

1. Concluir revisão/merge da saída de vínculos; manter publicação da escala como pendência separada e avançar depois para ausências e fechamento sem abandonar atendimentos afetados.
2. Manutenção da recorrência, histórico e duplicidade de clientes sem perda de reservas.
3. Recebimentos/despesas/acertos manuais, dashboard e planos. Cobrança real aguarda preço/provedor.
4. Exportação, exclusão/anonimização, transferência da empresa e retenção definida.
5. IA real local, só leitura: resumo da agenda e períodos livres, com avaliação documentada e dados mínimos enviados ao modelo.

Envio real de e-mail permanece futuro e depende de provedor existente/autorizado; a caixa local não prova entrega.

**Definição de pronto:** cada recorte precisa ligar critério de aceite a evidência e resultado; revisar autorização, isolamento, concorrência e histórico; passar testes proporcionais e CI no commit final; atualizar documentação/vault; e verificar a versão publicada quando prevista. Exceções e validações humanas ficam registradas, sem serem presumidas. A checklist auditável está no [roadmap de execução](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/roadmap-execucao-v2.md#defini%C3%A7%C3%A3o-de-pronto-dod-e-verifica%C3%A7%C3%A3o). O programa inteiro ainda não está concluído.

Fonte viva: [roadmap de execução](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/roadmap-execucao-v2.md) e [regras aprovadas](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/regras-negocio-v2.md).
