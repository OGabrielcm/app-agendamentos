# Alerta de possíveis duplicidades entre clientes visíveis

Estado em 01/10/2026: implementado e verificado localmente no recorte frontend da rodada noturna, sem integração ou publicação. É uma entrega parcial da [manutenção da agenda](../planejamento/roadmap-execucao-v2.md), baseada nas [regras aprovadas, seção 6.1](../produto/regras-negocio-v2.md#61-duplicidade).

## Comportamento

O formulário de clientes na tela **Atuação** compara o e-mail e o celular digitados com os cadastros que a API já retornou para o contexto atual. Uma coincidência apresenta o nome dos candidatos, o contato coincidente e a indicação de cadastro inativo quando aplicável. O aviso sugere revisar os clientes existentes e permite continuar com um novo cadastro. Coincidência de contato não confirma identidade.

O botão **Revisar os clientes neste contexto** desloca a tela e o foco para o título da lista atual, preservando a rota da aplicação. O aviso usa região de status com anúncio educado, texto explícito e associação aos campos de contato. Não depende apenas de cor. Com candidatos presentes, o botão de envio passa a indicar **Continuar com novo cadastro**; a duplicidade não acrescenta bloqueio ao envio.

O e-mail recebe `trim` e conversão para minúsculas, conforme o cadastro existente no backend. O celular usa somente `trim` e comparação exata. Pontuação, códigos de país e outras representações não são convertidos. Nome não é usado para inferir identidade. Cada ID aparece uma única vez, mesmo quando ambos os contatos coincidem. Cadastros inativos também são considerados.

As sugestões são calculadas com os contatos atuais e o resultado atual de `useQuery`. Carregamento, erro ou ausência de dados retiram as sugestões. A chave da consulta inclui a rota do contexto; a implementação existente de `useQuery` descarta a resposta abortada e não entrega dados de uma chave anterior. Não existe cache adicional de candidatos.

## Fonte e cobertura

As rotas existentes `GET /api/v2/particular/clientes` e `GET /api/v2/empresas/{companyId}/clientes` retornam arrays sem paginação, com `{id,name,email,mobile,active}`. A consulta particular contém os cadastros próprios. A empresarial é filtrada pelo servidor conforme as permissões atuais: proprietário ou pessoa com `ClientesGerir` tem acesso à lista empresarial; profissional sem essa função recebe somente o subconjunto autorizado. Ver [contrato de clientes](../contratos/agenda/sdd-v2-clientes-contextuais.md).

O aviso identifica expressamente **cadastros visíveis deste contexto** e explica a limitação da consulta. Ausência de candidato não prova ausência de duplicidade em cadastros não visíveis. Não há cruzamento entre particular e empresas, nem acesso a outro contexto para procurar candidatos.

## Critérios e evidências locais

| Critério | Evidência |
| --- | --- |
| E-mail coincidente apesar de caixa/espaços | Teste Node da comparação e preservação do objeto original. |
| Celular com espaços externos; sem inferência de país/pontuação | Teste Node de coincidência exata e exemplos não equivalentes. |
| Contatos vazios ou somente nome coincidente | Teste Node sem candidatos. |
| Vários candidatos, ambos os contatos e inativos | Teste Node preservando candidatos distintos e deduplicando IDs. |
| Mudança de contexto, carga, erro e recuperação | Testes Node do helper e testes Chromium com requisição atrasada, troca de empresa antes da resposta, falha da consulta e nova tentativa. |
| Edição de contato retira candidato anterior | Teste Node com as entradas atuais. |
| Interface não bloqueia urgência, região acessível e foco | Testes Chromium em 1440px e 390px confirmam envio de um POST com o payload existente, atributos acessíveis e foco no título da lista sem alterar a rota. |

Baseline do HEAD `78891ef1f54d823bb0292a0c234d82f33d574742` antes de editar: `npm run build` passou no runtime inicialmente disponível, Node 25.8.1. O `npm run format:check` apontou 42 arquivos por finais de linha CRLF do checkout local. Foram normalizados somente os finais de linha dos arquivos abrangidos pelo formatter; o diff de conteúdo mantém o recorte autorizado. Nenhuma configuração Git ou regra do formatter foi alterada.

Verificações após a implementação, com Node **22.23.3**, compatível com `engines` do frontend:

- `npm test`: **8 testes aprovados**, sem falhas ou testes ignorados; executa o helper TypeScript real pelo suporte nativo de remoção de tipos do Node, sem dependência nova.
- `npm run build`: TypeScript e Vite aprovados.
- `npm run test:mock`: **4 testes Chromium aprovados**, um worker e zero retries, em 6,2 segundos na execução final.
- `npm run format:check`: aprovado com a configuração padrão.
- `npm exec prettier -- --check tests/customerDuplicates.test.mjs package.json`: aprovado.
- `git diff --check -- frontend`: aprovado; avisos do Git sobre eventual conversão futura LF/CRLF não indicam erro de conteúdo.

O fechamento conjunto aprovou o formatter global e oito jornadas Chromium (quatro deste recorte e quatro da IA), sem retries. Os resultados e limites de cada camada estão no [relatório da rodada](fechamento-rodada-noturna-2026-10-01.md).

O teste de navegador usa `playwright.mock.config.ts`, `vite.mock.config.ts` e `e2e-mocked/customer-duplicates.spec.ts`. O Vite de testes tem `envDir: false`, sem carregar arquivos `.env`, sem proxy para a API real e com `VITE_API_BASE_URL` vazio. O servidor escuta somente em `127.0.0.1:43217`, sem reutilizar servidor existente. Todas as rotas de API são simuladas com dados e sessão sintéticos; endpoint não previsto falha no teste. A configuração não consulta arquivos de ambiente/sessões de usuário.

Os quatro testes cobrem: aviso/revisão/cadastro em desktop; a mesma jornada em celular; descarte de resposta atrasada durante a troca entre empresas, retorno ao contexto particular e alteração dos contatos; erro/carregamento/recuperação da consulta atual. O POST confirmado é observado na camada de rede simulada do navegador. Rotas reais e persistência de backend não foram exercitadas neste recorte.

A execução inicial dos testes encontrou um seletor que usava o texto completo do label; o combobox tinha o nome acessível correto. O teste passou a localizar o papel e nome acessíveis, mantendo os critérios. A primeira execução também teve encerramento preso do Vite no sandbox Windows; somente os processos confirmados destes testes foram encerrados. A execução final com permissão para processos locais encerrou normalmente.

Capturas sintéticas `warning.png`, em `work/qa/customer-duplicates-mocked/`, foram geradas nos dois tamanhos e inspecionadas visualmente. Sem conteúdo cortado ou sobreposto; o teste também verifica ausência de rolagem horizontal. A região de status, associação aos campos e foco foram verificados no Chromium; anúncio falado por leitor de tela físico não foi testado.

## Continuidade

Pendências persistentes de duplicidade, confirmação de pessoas diferentes, unificação com preservação de atendimentos/histórico e reutilização integrada ao formulário de agendamento continuam abertas. As rotas atuais de clientes não têm contrato para registrar ou resolver essas pendências. Operações sobre **este e os próximos** também permanecem abertas. O aviso parcial não conclui esses requisitos nem toda a manutenção da agenda.

Arquivos: `frontend/src/customerDuplicates.ts`, `frontend/src/pages/ContextWorkspacePage.tsx`, `frontend/tests/customerDuplicates.test.mjs`, `frontend/e2e-mocked/customer-duplicates.spec.ts`, `frontend/playwright.mock.config.ts`, `frontend/vite.mock.config.ts` e scripts em `frontend/package.json`. O formatter padrão inclui os novos testes/configurações. A alteração usa os endpoints atuais, preserva o payload de cadastro e não acrescenta migrations ou dependências.
