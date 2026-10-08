# Organização do repositório — plano de execução

Plano finalizado em 08/10/2026, America/Fortaleza, para a [issue #53](https://github.com/OGabrielcm/app-agendamentos/issues/53). Gabriel autorizou implementar as três ideias após finalizar o planejamento. Base verificada: `a92f7ff1618556812cf22674112a1a4298c3a6f1`, main limpa e sem PRs abertas nessa consulta. Este documento registra organização documental; não altera decisões de produto ou declara publicação de produção.

## Baseline e resultado esperado

O snapshot contém 573 arquivos versionados, 177 Markdown e 135 Markdown em `docs/`. As seis entradas README/AGENTS/CLAUDE/PROGRESS/vault00/vault01 somam 271.719 bytes e 1.409 linhas. O reconhecimento identificou 24 destinos locais ausentes e um fragmento obsoleto. Esses números pertencem à origem, não são limites para o repositório futuro.

Objetivo: encontrar a regra vigente, o estado corrente e a prova histórica sem copiar checkpoints entre entradas. O código continua um monólito com módulos, React e PostgreSQL; apenas sua documentação de arquitetura é reconciliada contra a implementação.

## Etapa 1 — entradas correntes e preservação

- Preservar os originais completos das seis entradas, ARCHITECTURE, roadmap e vault03 em `docs/historico/continuidade/2026-10-08/`, com caminho, SHA e SHA256 de origem no contrato documental. Snapshots permanecem íntegros; suas referências pertencem ao contexto original.
- README concentra instalação/testes/operação e navegação; AGENTS, instruções estáveis e autorização vigente; CLAUDE, cache de links; PROGRESS, única síntese corrente e fila; vault00/01, mapa e ponteiro.
- Preservar gates de autenticação, concorrência, documentação, autorização e limites de produção/custos/credenciais/dados. ADR e KNOWLEDGE permanecem append-only e seu conteúdo existente é preservado.
- Limites das entradas em linhas/bytes UTF-8: README 200/18000; AGENTS 110/10000; CLAUDE 80/6000 (também abaixo de 200 linhas); PROGRESS 180/20000; vault00 55/5000; vault01 40/4000.

## Etapa 2 — catálogo e navegação por finalidade/domínio

- Criar `docs/README.md` e um catálogo explícito em `docs/documentation-contract.json`. Papéis/maturidade documentais não comprovam implementação ou publicação.
- Categorizar produto, contratos, propostas, operação, qualidade, planejamento, evidências e histórico. Os contratos distinguem agenda, financeiro, auditoria, privacidade e empresas.
- Publicar o mapa origem→destino antes das movimentações. Reconciliar links relativos e preservar compatibilidade dos caminhos consumidos por ADR/KNOWLEDGE e referências externas dinâmicas, incluindo fragmentos conhecidos.
- Arquivar somente documentos inteiramente históricos com sucessor identificado. Datas do nome não bastam: o checkpoint de 05/10 contém estado posterior de 07/10; contratos parciais/readonly e propostas ativas não são entregas encerradas.
- Manter migrations, model snapshot, lockfiles, scripts, manifests e evidências. Criar um índice de scripts por QA/operação/IA, com consumidores e comandos; não mover seus executáveis.

## Etapa 3 — manutenção e validação

- Implementar `scripts/validate-docs.py` com Python stdlib: Markdown local, imagens, referências, wikilinks, fragmentos, inventário, compatibilidade, entradas obrigatórias e budgets.
- Usar somente arquivos descobertos no Git e novos arquivos não ignorados; um destino existente apenas em cache/artefato privado não satisfaz o contrato. A validação é offline e não prova disponibilidade de URLs externas ou comportamento da aplicação.
- Testes temporários demonstram falha e correção para destino removido, renome, fragmento alterado, ambiguidade, Unicode/espaços, escape da raiz e referências canônicas ausentes. Snapshots explícitos verificam integridade/proveniência; históricos comuns continuam no gate normal.
- Criar CI documental em PR/push, sem filtro de paths: um rename somente no código também pode quebrar documentação. Executar somente testes documentais e o validador nesse job; o CI existente mantém seus próprios gates.
- Reconciliar skills/padrões com a arquitetura v2 e comandos de CI atuais; referências históricas preservam a origem. Nenhuma dependência de produção ou comentário de código novo.

## Verificação e integração

1. Demonstrar os defeitos do snapshot original com o validador e registrar o resultado separado do estado final.
2. Conferir integridade dos snapshots, conteúdo normativo preservado, links, catálogo e compressão das entradas.
3. Provar por diff que backend/frontend, schema, dependências e scripts operacionais existentes permanecem inalterados; o novo tooling documental é a única adição executável.
4. Revisão independente, CI da ponta exata, merge com proteção de SHA e confirmação dos checks aplicáveis pós-merge. Atualizar issue, PROGRESS e vault com evidência, mantendo implementação/integração/publicação distintos.

Arquivos compartilhados são compostos preservando mudanças concorrentes. Não criar worktrees, reset/force-push, remover branches, limpar bancos/artefatos de outros trabalhos, executar produção manual ou tomar decisões de produto pendentes. Refatoração física de frontend/testes por domínio é uma entrega futura própria; este plano implementa as três ideias na documentação e sua manutenção.
