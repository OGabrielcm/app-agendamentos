# Contrato G3 — quantidade e variantes de séries — 05/10/2026

Versão **0.1**. Maturidade: **implementável, anterior ao código; verificação pendente**. Branch `feat/cloud-agenda-g3-series-2026-10-05`, baseada em `c21acd7ce9ee2aa2532d5130eca4051c0d56641e`. A PR #36 está integrada e seu [CI pós-merge](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37324840962) passou; publicação e schema de produção não foram verificados. Modelo desta fatia: GPT-6.1 Sol, reasoning Ultra.

## Comportamento e aceite

A quantidade informada no gerador de séries particulares e empresariais precisa ser um inteiro entre 2 e 120. Quantidades fracionárias, vazias, não finitas ou fora do intervalo não montam datas nem habilitam o botão **Montar datas**. Não arredondar nem reduzir a quantidade silenciosamente. A API existente continua recebendo uma lista explícita de 1–120 ocorrências escolhidas; retirada/reposição e aceite explícito da redução continuam preservados.

Usar uma única validação para o gerador e os dois formulários. Preservar semanal, vários dias da semana, duas semanas no mesmo dia, quinze dias corridos e mensal, inclusive último dia versus pular o mês e reposição após fevereiro. Não mudar escolhas por ocorrência, G1.2, estados, permissões, cota ou acordos. Esta fatia não troca serviço/profissional coletivamente nem habilita transições incompatíveis do catálogo.

## Evidência de partida e limites de G3

No baseline, `recurrenceDates("2027-01-31", 2.5, "weekly", [], "last")` gera duas datas; a validação atual do gerador e dos dois botões verifica apenas limites. O defeito está restrito à quantidade da interface; não comprova criação de reserva inválida na API.

Preço, duração e nome já são snapshots em `ContextBookingService` e `CompanyBookingService`; alterações de confirmados usam propostas, e transferência entre profissionais permanece limitada ao catálogo centralizado ativo. `ContextBookingTests` e `CompanyBookingTests` verificam preservação após atualização; `SeriesProposalTests` rejeita fatos de catálogo alterados sem escrita parcial; `continuity-real.spec.ts` cobre catálogo particular inativo com reserva/exportação preservadas. Cobertura completa do lifecycle por profissional, histórico terminal e proposta após mudanças de catálogo continua para recorte próprio, sem declarar G3 inteiro concluído.

## Verificação proporcional

- Registrar antes/depois do caso fracionário e das frequências aprovadas, usando o mesmo gerador de produção.
- Testes Node: quantidade inteira/limites, frações, não finitos e todas as frequências, mês inexistente, ano bissexto e contagem final.
- Jornada Chromium desktop/celular com API/PostgreSQL reais: quantidade fracionária bloqueada sem POST, quantidade corrigida monta datas, prévia real e confirmação gravam a lista integral com IDs/snapshots/série estáveis. Dados exclusivamente sintéticos, manifesto privado via `QA_ENV_FILE`, IA desligada, zero interceptação de respostas/retries.
- Build frontend, Prettier e revisão independente antes da PR; conexão Chromium do ambiente somente em configuração temporária ignorada. Não alterar ferramentas de produção, dependências, migrations ou backend.

Arquivos compartilhados: documentos centrais afetados pelo registro final; sem AppDbContext, DI, snapshot, migration, navegação ou CSS. Autorizado código/testes/docs, commit em inglês, push e PR própria em rascunho; merge/publicação permanecem fora desta rodada.
