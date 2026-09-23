# Instruções para agentes neste repositório

Estas orientações valem para todo o projeto, inclusive em novos chats. Leia `CLAUDE.md` para o contexto existente, `PROGRESS.md` para continuidade e os arquivos aplicáveis em `padroes/`. Preserve as instruções e decisões existentes; não reinicie etapas concluídas.

## Próxima alteração de código: organizar a documentação

Pedido de Gabriel registrado em 18/09/2026: junto da próxima implementação ou refatoração autorizada, concluir a organização documental abaixo. Esta tarefa documental está autorizada; não é necessário pedir novamente autorização apenas para executá-la. Uma consulta ou revisão sem mudança de código não dispara essa tarefa.

- Consolidar neste `AGENTS.md` o ponto de entrada para agentes, referenciando os padrões existentes sem duplicar ou contradizer regras de `CLAUDE.md`.
- Criar `CHANGELOG.md`, com seção de mudanças ainda não lançadas e registros sustentados pelo Git e pela documentação. Não inventar versões, datas de publicação ou entregas concluídas.
- Incorporar o checklist abaixo ao fluxo documentado anterior aos commits e atualizar o índice de documentação no README.
- Manter as orientações de instalação, solução de problemas e variáveis de ambiente localizáveis por links claros. Reutilizar os documentos existentes; criar referências dedicadas somente se necessário. Nunca registrar valores secretos.
- Registrar a conclusão desta pendência em `PROGRESS.md`, com os arquivos alterados e as verificações realizadas.

## Checklist de documentação antes de preparar um commit

Quando a mudança de código afetar comportamento documentado, atualizar os arquivos correspondentes antes do commit. Avaliar:

- `README.md`;
- `AGENTS.md`;
- `CHANGELOG.md`;
- `DESIGN.md`;
- arquitetura (`ARCHITECTURE.md`, `SDD.md`);
- instalação e configuração;
- API (`docs/api.md`);
- solução de problemas;
- variáveis de ambiente;
- decisões (`ADR.md`, preservando o histórico);
- documentos específicos das funcionalidades afetadas.

Não editar todos os documentos mecanicamente: atualizar apenas os afetados e reconciliar referências. Conferir links locais e correspondência com o comportamento implementado. Alterações exclusivamente documentais não exigem repetir testes de aplicação sem motivo.

Este registro não autoriza novas funcionalidades, merge em `main`, despesas ou publicação além do escopo autorizado pelo usuário. Ideias discutidas, como o modo autônomo, continuam dependendo de uma tarefa de implementação definida.
