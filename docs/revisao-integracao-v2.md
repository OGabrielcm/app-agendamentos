# Revisão de integração da v2 inicial

Estado em 24/09/2026: [PR #17](https://github.com/emmanuelulb/app-agendamentos/pull/17) aberta para revisão, comparada diretamente com `main`. Esta revisão organiza a entrada das PRs #3–#16 na branch de produção; não publica a aplicação nem aplica migrações no banco publicado.

## Histórico e decisão sobre as branches

`main` continua sendo a linha de produção e contém o MVP e os contratos v2 aprovados. `staging` é compartilhada e permanece intocada. As branches v2 formam uma cadeia linear, sem merge paralelo na `main` desde o seu ponto de partida. Os recortes menores continuam acessíveis para revisar uma mudança de cada vez:

| Recortes | PRs | Resultado |
| --- | --- | --- |
| Fundação, clientes e serviços por contexto | #3–#5 | Empresa, vínculo, permissão e cadastros isolados |
| Agenda, convites e calendário | #6–#13 | Horários contratados, proteção de conflitos, marcação e resultado |
| Séries e primeira comunicação ao cliente | #14–#16 | Recorrência particular/empresarial e link individual de consulta/cancelamento |

A integração pela PR #17 evita depender da ordem de merge das 14 bases intermediárias. Somente depois de revisão e merge da #17, encerrar as PRs #3–#16 como substituídas, apontando para o merge, e avaliar a remoção das branches remotas. Não apagar branches antes disso.

## Evidência técnica disponível

- `origin/main` é ancestral da ponta da #17, sem conflitos de histórico; a comparação agrega a cadeia de recortes v2 e os ajustes de revisão.
- As nove migrações v2 são aditivas no método `Up`: não há remoção, renomeação nem alteração de coluna existente. O caminho de reversão `Down` não é procedimento de produção.
- Os testes de integração incluem migração do esquema legado com dados existentes, reaplicação do esquema e concorrência no PostgreSQL. A [CI da ponta da #16](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35951936971) passou: 37 testes unitários, 180 de integração e 13 cenários de navegação; um cenário antigo de IA permaneceu ignorado.
- A [CI da #17 contra `main`](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35952396089) passou com frontend e backend. O gate de revisão de código do [padrão Git](../padroes/git.md) continua necessário, com atenção especial a autorização por empresa, autenticação, exclusões de sobreposição e migrações.
- A revisão encontrou falhas na revogação das funções padrão do atendente e na aplicação de `EspacosGerir`. A correção usa exceções individuais explícitas, preserva as concessões antigas na migração, retorna as permissões efetivas e aplica a função delegada na criação de espaços. A [CI do ajuste](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35954756712) passou com 37 testes unitários, 181 de integração/PostgreSQL, formatação, modelo EF e navegação; a PR segue sem revisão de código.
- A revisão de visibilidade dos clientes corrigiu a leitura do profissional: clientes dos seus atendimentos aparecem mesmo se cadastrados pelo dono ou atendente; cadastros empresariais sem vínculo com sua agenda continuam ocultos. Teste HTTP/PostgreSQL específico acompanha a correção.
- A revisão de concorrência ampliou a resposta 409 `CONCORRENCIA_REPETIR` para deadlocks detectados pelo PostgreSQL nas duas agendas v2. Teste HTTP/PostgreSQL injeta esse erro no commit e confirma que nenhuma reserva persiste. A [CI da revisão](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35956939726) passou com 37 testes unitários, 182 de integração, formatação, modelo EF e interface; a execução paralela também passou. Uma falha 500 intermitente em execução anterior do teste de corrida particular não teve seu SQLSTATE capturado, então sua causa permanece não identificada.
- Uma execução posterior falhou intermitentemente na disputa pelo quinto espaço: zero criações em vez de uma, e a [repetição](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35957274252/attempts/2) passou. O teste não registrava as respostas individuais; ele e o teste de corrida da agenda particular agora incluem status e corpo HTTP nas falhas. Isso melhora o diagnóstico, sem provar a causa nem reduzir as exigências de concorrência.
- Na revisão seguinte, 20 repetições locais dos dois testes de corrida passaram sem reproduzir a intermitência. A inspeção encontrou que a criação de espaços tratava `40001` mas deixava `40P01` sem conversão; o retorno de deadlock foi alinhado às agendas v2 como 409 `CONCORRENCIA_REPETIR`. Um teste injeta `40P01` no commit e confere que nenhum espaço é gravado. Essa correção cobre o erro identificado, mas não prova a causa das duas falhas intermitentes anteriores.
- Para tornar uma eventual repetição do 500 diagnosticável sem expor dados, o tratador de falhas internas passou a registrar somente tipo de exceção e SQLSTATE, quando presente. Um teste injeta `55P03` no commit, verifica 500 genérico sem gravação e confirma que a mensagem sensível injetada não aparece na resposta nem no log. O teste não reproduz a falha intermitente anterior nem identifica sua causa.
- Ensaio de migração em cópia descartável do backup verificado de produção: 17 tabelas originais, nove migrations v2 aplicadas (histórico de 5 para 14), 27 tabelas finais. Os valores de todas as colunas preexistentes nas 16 tabelas de dados permaneceram iguais; o histórico de migrations mudou como esperado. Uma segunda aplicação não alterou o estado. Nenhuma escrita foi feita na base publicada. A revisão estática dos nove métodos `Up` não encontrou operações destrutivas; não substitui revisão de cada mudança de contrato antes do merge.
- A conferência de autorização encontrou que revogar `ClientesGerir` não impedia o atendente de criar novos clientes. Agora a revogação também fecha o POST empresarial para ele; proprietário e profissional mantêm sua criação permitida. O teste HTTP/PostgreSQL cobre revogação e restauração; a [CI do ajuste](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35958722484) passou nas duas execuções com 37 testes unitários, 183 de integração, modelo EF e interface.

## Limites para o merge

O MVP e a agenda legada permanecem em funcionamento e os registros antigos não são atribuídos automaticamente a pessoas ou empresas v2. A v2 ainda não cobre e-mail automático, lembretes, avisos internos, propostas de remarcação, financeiro, assinatura paga, retenção operacional ou IA redesenhada. O merge da #17 não deve ser anunciado como lançamento completo da v2. Migração da base publicada, publicação da API/interface e reconciliação de dados legados são decisões operacionais posteriores, com ensaio e revisão próprios.
