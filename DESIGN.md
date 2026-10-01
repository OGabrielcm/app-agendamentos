# Design - Agenda

V1.2 local em validação: painel Auditoria da empresa somente para o proprietário, com consulta explícita, autor/data/ação/motivo/referência, fuso/instante, Mostrar mais e Atualizar. Reutiliza audit-list/audit-item de Operação; sem edição/exclusão. Vazio, falhas/retry e resposta antiga/troca de empresa verificados com Chromium simulado em desktop/celular; capturas inspecionadas. Ação sem etiqueta permanece identificável. Jornadas com API/PostgreSQL reais e aceite humano de UX ainda pendentes. [Contrato e evidências](docs/entrega-auditoria-empresa.md).

M4.1 local: Empresas oferece ao proprietário o painel “Consultar impacto de uma data”, com data obrigatória, consulta explícita e listas completas dos atendimentos/propostas, fuso e instante. Indica já iniciado, vazio e falha/reconsulta, descarta resposta ao trocar contexto/data e conserva tokens/componentes existentes. Consulta sem ação de confirmar fechamento; M4.2-4 planejados. Desktop 1440px/celular 390px verificados sem rolagem horizontal. [Contrato](docs/entrega-previa-fechamento-data.md).


Decisão da fase 5: React + Vite + TypeScript, interface SPA para a API separada. JWT em memória, sem localStorage/sessionStorage. Na evolução E2, cookie HttpOnly restaura a sessão após recarga por até quatro horas; Sair encerra a sessão no servidor. A escolha prioriza um cliente pequeno e evita SSR sem necessidade neste sistema interno.

## Direção visual

Agenda editorial, tranquila e utilitária. Navegação verde floresta, área de trabalho creme, cartões brancos e destaques em verde claro. Tipografia Manrope para leitura e controles; DM Serif Display para títulos. Fontes locais, sem dependência de Google Fonts em runtime.

Tokens: floresta #173d35; ação #285e4c; destaque #d6e8a8; fundo #f5f5ef; borda #e2e6dc; texto secundário #6c7c72; erro #a54535. Estado sempre identificado por texto, não somente por cor.

## Comportamento

- Minha conta oferece exportação pessoal por clique explícito, com escopo e cuidado com contatos visíveis. Durante a consulta, só a ação de download fica desabilitada; senha permanece disponível. Erro recuperável não cria arquivo e troca de conta descarta a resposta anterior. [Entrega](docs/entrega-exportacao-pessoal.md).

- Navegação única por Agenda, Atuação, Empresas e Minha conta; Contas da equipe e Operação aparecem somente para quem gerencia contas do sistema. A atuação particular e a empresarial são escolhidas dentro dos seus painéis.
- Formulários em diálogos nativos, com foco, Escape e rótulos associados.
- Os formulários contextuais guiam a escolha de cliente, serviço, profissional/espaço quando empresarial, data e horário. Séries exigem prévia e confirmação explícitas.
- Cancelamento futuro de série lista snapshots, fuso e propostas interrompidas na largura do atendimento. Voltar não grava; confirmar é explícito. 409 exige nova prévia; resultado incerto exige conferir calendário. Navegação/troca de sessão descarta consultas anteriores.
- Fuso vem do servidor. Data inicial e conclusão respeitam o relógio da unidade.
- Se a pessoa escolher uma data enquanto o fuso ainda carrega, a chegada da configuração preserva essa escolha.
- Conflito atualiza horários e pede nova seleção. Resultado de gravação desconhecido orienta conferir os dados antes de repetir.
- Clientes e serviços por contexto mostram status, edição e erros de autorização sem expor outro contexto.
- Layout responsivo com navegação horizontal em telas menores; sem funcionalidades fictícias ou dados de demonstração embutidos na interface.
- No desktop, o menu lateral tem rolagem própria quando os links e o botão Sair ultrapassam a altura da janela. O menu horizontal em telas menores mantém sua rolagem existente.

O protótipo verificável é a própria implementação navegável. As capturas de revisão visual são produzidas a partir dela; nenhuma edição em arquivo Figma externo foi solicitada nesta rodada.
