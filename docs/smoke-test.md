# Smoke Test — Procedimento

**Status:** placeholder — a preencher na Etapa 12/13 do RoadMap (deploy de produção / hardening).

Checklist manual a rodar contra o ambiente de produção (Railway + Vercel) depois de cada deploy, antes de considerar a rodada encerrada:

1. Login com um usuário atendente — sucesso.
2. Criar um agendamento de um serviço que exige prestador — sucesso.
3. Tentar criar um segundo agendamento sobreposto para o mesmo prestador — deve ser rejeitado.
4. Cancelar um agendamento e confirmar que o horário volta a aparecer disponível.
5. Verificar a agenda do dia filtrada por prestador.

Expandir esta lista conforme os critérios de aceite do PRD (§8) forem implementados.
