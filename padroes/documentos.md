# padroes/documentos.md

Hierarquia de memória: **contexto da sessão = RAM (volátil); CLAUDE.md = cache (sempre carregado, por isso mínimo); PROGRESS.md = estado de trabalho; KNOWLEDGE.md + ADR.md = HD (append-only).**

| Arquivo | Papel | Regras |
|---|---|---|
| `CLAUDE.md` | Cache | < 200 linhas. Estável. Sem histórico. Nunca duplicar valores de outro arquivo |
| `PRD.md` | Contrato de produto | Critérios verificáveis. Congela após aprovação |
| `ADR.md` | Contrato de decisões | Decisão nova = entrada nova, nunca reescrever antiga |
| `SDD.md` | Contrato técnico | Specs autocontidas: arquivos, interfaces, o que está FORA, verificação end-to-end |
| `ARCHITECTURE.md` | Snapshot vivo | Como o sistema É hoje. Toda mudança estrutural o atualiza junto com o ADR.md |
| `PROGRESS.md` | Estado de trabalho | Atualizar é ação final obrigatória de toda tarefa |
| `KNOWLEDGE.md` | **HD** | Append-only. Glossário, achados técnicos, histórico de tentativas. Índice no topo |
| `DESIGN.md` | Contrato visual | Fonte ÚNICA dos tokens |

**Protocolos:**
- **Conflito entre PRD/ADR/SDD ou doc vs código** → apresentar Opção 1 (seguir A), Opção 2 (seguir B), Opção 3 (híbrida), aguardar decisão, registrar no ADR.md.
- **Mudança de escopo** → ADIÇÃO (avaliar impacto PRD→ADR→SDD→PROGRESS) ou VERSÃO NOVA (novo bootstrap a partir do ADR). Nunca expandir em silêncio.
- **Documento existente nunca é sobrescrito** — é reconciliado.
