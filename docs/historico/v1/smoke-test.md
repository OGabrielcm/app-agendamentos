Fonte histórica: [a92f7ff / docs/smoke-test.md](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/docs/smoke-test.md). Texto/evidências pertencem ao contexto de origem; produto e procedimentos atuais estão no [índice](../../README.md). Os endereços locais foram reconciliados sem renovar o aceite da origem.

# Smoke Test — Procedimento

**Status em 08/09/2026:** fluxo público executado e aprovado. Login de atendente, criação pela UI, 409 sem duplicação, cancelamento/liberação de slot e isolamento de prestador com 403/zero gravações confirmados em HTTPS e PostgreSQL remoto. Os quatro cadastros retornam Location relativo, preservando HTTPS sob proxy. Evidências em docs/entrega-final.md.

Os cenários complementares 7–10 abaixo foram validados na regressão local isolada; não alegamos que todos foram repetidos no banco publicado. O roteiro permanece para futuras publicações.

Checklist manual a rodar contra o ambiente de produção (Railway + Vercel) depois de cada deploy, antes de considerar a rodada encerrada:

1. Login com um usuário atendente — sucesso.
2. Criar um agendamento de um serviço que exige prestador — sucesso.
3. Tentar criar um segundo agendamento sobreposto para o mesmo prestador — deve ser rejeitado.
4. Cancelar um agendamento e confirmar que o horário volta a aparecer disponível.
5. Verificar a agenda do dia filtrada por prestador.

Expandir esta lista conforme os critérios de aceite do PRD (§8) forem implementados.

6. Entrar como prestador: apenas própria agenda; escrita e agenda de outro são rejeitadas.
7. Reagendar e confirmar que apenas a reserva substituta fica ativa; falha de destino preserva original.
8. Concluir após o término e confirmar que cancelar/reagendar não é permitido.
9. Reduzir disponibilidade em dados de teste e conferir a lista de futuros cancelados.
10. Conferir fuso da unidade e rejeição de início passado/virada de dia.

Usar dados de teste e registrar evidências reais antes de marcar concluído. Este roteiro não substitui testes de concorrência da [matriz de aceite](criterios-aceite.md).
