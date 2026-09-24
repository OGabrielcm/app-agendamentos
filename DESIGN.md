# Design — Agenda

Decisão da fase 5: React + Vite + TypeScript, interface SPA para a API separada. JWT em memória, sem localStorage/sessionStorage. Na evolução E2, cookie HttpOnly restaura a sessão após recarga por até quatro horas; Sair encerra a sessão no servidor. A escolha prioriza um cliente pequeno e evita SSR sem necessidade neste sistema interno.

## Direção visual

Agenda editorial, tranquila e utilitária. Navegação verde floresta, área de trabalho creme, cartões brancos e destaques em verde claro. Tipografia Manrope para leitura e controles; DM Serif Display para títulos. Fontes locais, sem dependência de Google Fonts em runtime.

Tokens: floresta #173d35; ação #285e4c; destaque #d6e8a8; fundo #f5f5ef; borda #e2e6dc; texto secundário #6c7c72; erro #a54535. Estado sempre identificado por texto, não somente por cor.

## Comportamento

- Navegação por agenda, clientes, prestadores, serviços e disponibilidade; prestador vê somente Minha agenda.
- Formulários em diálogos nativos, com foco, Escape e rótulos associados.
- Agendamento em três etapas visuais que preservam a ordem: cliente → serviço → prestador quando exigido → data → horário → confirmação.
- Fuso vem do servidor. Data inicial e conclusão respeitam o relógio da unidade.
- Conflito atualiza horários e pede nova seleção. Resultado de gravação desconhecido orienta conferir os dados antes de repetir.
- Cadastros têm busca, status, edição e exclusão com mensagens de negócio.
- Mudança de disponibilidade pede confirmação se puder cancelar reservas e mantém lista de contato/exportação até revisão ou logout.
- Layout responsivo com navegação horizontal em telas menores; sem funcionalidades fictícias ou dados de demonstração embutidos na interface.
- No desktop, o menu lateral tem rolagem própria quando os links e o botão Sair ultrapassam a altura da janela. O menu horizontal em telas menores mantém sua rolagem existente.

O protótipo verificável é a própria implementação navegável. As capturas de revisão visual são produzidas a partir dela; nenhuma edição em arquivo Figma externo foi solicitada nesta rodada.
