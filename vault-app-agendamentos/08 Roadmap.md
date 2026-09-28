---
tags: [agenda, roadmap]
atualizado_em: 2026-09-28
---
# Roadmap de entrega

**Feito:** base v2/corte da v1 publicados e verificados. Piloto empresarial publicado e validado em conta QA, com assinatura mantida inativa.

**Em revisão local:** proprietário atender na própria empresa, manter espaços com proteção de compromissos e configurar catálogo/políticas pela interface. Implementação e QA local concluídos na branch `feature/company-owner-and-spaces`; revisão/CI e publicação ainda pendentes. Contrato: `docs/sdd-v2-gestao-empresa.md`.

**Próximos recortes:**

1. Entrada de pessoa sem conta pelo convite. Link manual, conta gratuita, revisão/aceite do acordo; jamais redefinir senha de conta já existente a partir do convite.
2. Comunicação em caixa local: confirmação, lembretes, fila, falha, reenvio e pendências. Envio real aguarda provedor existente/autorizado.
3. Propostas com aceite do cliente; mudanças de vínculo, saídas, ausências e fechamento sem abandonar atendimento futuro.
4. Manutenção da recorrência, histórico e duplicidade de clientes sem perda de reservas.
5. Recebimentos/despesas/acertos manuais, dashboard e planos. Cobrança real aguarda preço/provedor.
6. Exportação, exclusão/anonimização, transferência da empresa e retenção definida.
7. IA real local, só leitura: resumo da agenda e períodos livres, com avaliação documentada e dados mínimos enviados ao modelo.

**Conclusão geral:** cada pacote exige código, testes proporcionais, documentação, revisão, CI e publicação apropriada. O vault permanece atualizado durante o caminho. O programa inteiro ainda não está concluído.

Fonte viva: [roadmap de execução](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/roadmap-execucao-v2.md) e [regras aprovadas](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/regras-negocio-v2.md).
