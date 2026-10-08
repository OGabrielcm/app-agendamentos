# Gestão empresarial publicada para teste interno — 28/09/2026

**Versão:** `main` em `a705e08ff0af706bce9968cde5ee8563b1263465`, [PR #21](https://github.com/emmanuelulb/app-agendamentos/pull/21). API Railway `ecd8de18-aca1-49f3-a8a5-98bc591c9414`; interface Vercel `dpl_EqaoYdeaH3779jmDWrNiC92YdHFF`, no [endereço atual](https://app-agendamentos-alpha.vercel.app). As implantações usam o mesmo conteúdo do merge; `git diff` entre o commit da branch e o merge estava vazio. Não houve migration nem contratação de serviço.

## Funcionalidades

- O dono pode propor períodos para trabalhar como profissional da própria empresa. A identidade e o papel são definidos no servidor; o convite fica pendente até que ele o aceite. O aceite revalida conflitos e então permite escolhê-lo nas reservas, sem duplicar a empresa na lista.
- Quem tem `EspacosGerir` pode renomear e ativar/desativar espaços. Capacidade e compromissos futuros são protegidos; nada é apagado ou cancelado automaticamente.
- A página Empresas expõe modo do catálogo para quem tem `CatalogoGerir` e prazo/exceção de simultaneidade apenas para o proprietário. As permissões são revalidadas pela API em cada escrita.

## Evidências e operação

- Revisão local e CI da PR #21: 11 testes unitários, 104 de integração PostgreSQL, oito jornadas de navegador, formatação, build e modelo EF sem migration pendente aprovados.
- No domínio público, uma conta **sintética de QA** criou empresa em rascunho, manteve espaço, alterou configurações e propôs/aceitou a atuação do dono. O piloto dessa empresa foi ativado administrativamente apenas para criar uma reserva sintética do dono; a reserva foi cancelada e o piloto desativado. Consulta posterior confirmou `assinaturaAtiva=false` e `pilotoAtivo=false`. Nenhum dado real foi apagado.
- API Railway ficou `SUCCESS` e `/health/ready` respondeu 200; Vercel marcou a nova versão `READY` e o domínio canônico apontou para ela. Backup pré-publicação `agenda-20260928T231323Z-bebdd036.tar` e pós-publicação `agenda-20260928T232051Z-a06e7e40.tar` foram restaurados e verificados pelo monitor do Mac, sem alertas de falha.

## Como demonstrar

Entre com uma conta de demonstração autorizada, abra **Empresas**, crie uma empresa e um espaço, marque **Quero atender nesta empresa como profissional**, defina um período e aceite a proposta em **Convites recebidos**. Uma empresa em rascunho não cria reservas. Para demonstrar atendimento, um operador autorizado precisa habilitar o piloto por CLI com motivo, conforme [operação](../operacao/operacao.md); depois, cadastre cliente/serviço da empresa e crie uma reserva dentro do período aceito. Desative o piloto ao encerrar o ensaio.

Esta publicação é interna. Cadastro de pessoa pelo convite, envio real de e-mail, financeiro, cobrança e nova IA local continuam no [roadmap](../planejamento/roadmap-execucao-v2.md). Gabriel ainda não confirmou uso em aparelho físico; o teste móvel automatizado não substitui essa validação.
