# Gestão empresarial e atuação do proprietário

**Estado:** implementado na PR #21 e publicado para teste interno em `main a705e08`. Versão, evidências e limitações em [entrega da gestão empresarial](../../evidencias/entrega-gestao-empresarial.md).

Recorte do roadmap aprovado em 23/09, continuidade e merges autônomos autorizados em 28/09/2026. Base: main37aa115. Problema: o dono ainda não consegue atender na própria empresa e a interface só permite criar espaços, sem manutenção/configuração. Público: proprietário e membros com permissões delegadas. Este recorte reaproveita contratos existentes; não inclui financeiro nem cadastro pelo convite, que terá revisão de segurança separada.

## Comportamento e aceite

- Proprietário pode propor sua própria atuação profissional informando períodos e espaços. Um endpoint específico fixa identidade e papel no servidor; não recebe e-mail/ID de outra pessoa. A proposta entra em Convites recebidos e exige aceite explícito, com as mesmas verificações de conflito. Convite comum continua recusando autoatribuição acidental.
- Aceito o próprio vínculo, o dono aparece como profissional nas opções de agendamento e seus períodos bloqueiam a atuação particular, sem duplicar sua empresa na lista.
- Quem possui EspacosGerir pode renomear ou ativar/desativar espaços. Reativação respeita a capacidade existente. Desativação é recusada se houver atendimento futuro agendado, convite pendente válido ou acordo aceito com vínculo ativo. Nunca apagar espaço ou cancelar compromissos por essa manutenção.
- Configuração de catálogo reutiliza a API existente e sua permissão CatalogoGerir; o bloqueio de mudança quando há serviços permanece. Prazo de cancelamento e exceção de simultaneidade permanecem exclusivos do proprietário e dentro dos limites já definidos.
- Interface mostra ações conforme permissões devolvidas pelo servidor; toda escrita revalida autorização e contexto. Erros mantêm dados digitados e não alegam sucesso.

## Contratos

POST /api/v2/convites-empresa/empresa/{companyId}/proprio-profissional, corpo periods; retorna o mesmo convite, ainda pendente.
PUT /api/v2/empresas/{companyId}/espacos/{spaceId}, corpo nome/ativo; retorna espaço atualizado. 404 para recurso/permissão alheios, 409 para capacidade ou compromissos que impedem desativar.
DTO de empresa passa a informar podeGerirCatalogo, sem permitir atribuição dessas permissões no payload de criação.

## Verificação

Teste dono propondo/aceitando própria atuação e agendando; não dono e papel/identidade forjados recusados; reserva particular conflitante impede aceite. Testar renomeação, desativação sem dependências, bloqueio por convite/acordo/atendimento, reativação no limite e corrida com criação de espaço. Interface deve exercitar as configurações já existentes e mostrar o motivo das recusas. Sem migração de banco neste recorte.
