---
tags: [agenda, fluxos]
atualizado_em: 2026-09-28
---
# Fluxos implementados

| Fluxo | Estado | Caminho básico |
| --- | --- | --- |
| Conta e sessão | Publicado | Gestor convida, pessoa define senha, entra e recupera acesso por link emitido pelo gestor. Sessão pode ser revogada. |
| Particular | Publicado | Atuação cadastra cliente/serviço; Agenda mostra compromissos, cria, remarca, cancela, conclui ou registra falta. |
| Série | Publicado | Prévia mostra datas/conflitos; confirmação revalida e grava todas as ocorrências escolhidas. Edição futura em lote ainda falta. |
| Cliente sem conta | Publicado | Link exclusivo consulta e cancela um atendimento. Compartilhamento por WhatsApp é manual. |
| Empresa | Publicado para teste interno | Criar empresa/espaço; convites para contas existentes, aceite/recusa/revogação e funções por vínculo. Dono pode propor e aceitar atuação profissional; espaços e políticas são mantidos pela interface. Operação exige assinatura ou piloto ativado pela CLI. |

Exemplo de demonstração: entrar, cadastrar um cliente e serviço particulares, escolher data futura, criar atendimento, conferir conflito em tentativa simultânea, gerar link e cancelar como cliente em janela isolada. Para empresa, usar **somente uma empresa de demonstração autorizada**, ativar piloto pela operação e seguir convite → aceite → cadastro → atendimento. Não habilitar assinatura fictícia.

**Não afirmar como publicado:** e-mail automático, conta criada pelo convite, propostas de mudança com aceite do cliente, financeiro, assinatura real ou nova IA. Cada um aparece em [[08 Roadmap]].

**Gestão publicada:** a tela Empresas permite ao dono propor seus próprios períodos e aceitá-los em Convites recebidos, manter espaços e alterar catálogo/política da agenda conforme sua permissão. O serviço protege conflitos e compromissos. Uma conta sintética concluiu reserva do próprio dono no domínio público; depois a reserva foi cancelada e o piloto desativado. O cadastro por convite ainda não foi publicado.

**Em revisão local:** para pessoa sem conta, o dono informa nome/e-mail/papel/períodos e copia link manual. A página pública mostra acordo e validade; a pessoa define senha, entra e aceita ou recusa em Convites recebidos. A suíte local percorreu essa jornada; ela **não está publicada** e não envia e-mail.

Fontes: [guia de demonstração da v2](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-v2-interna.md), [gestão empresarial](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-gestao-empresarial.md), [fluxos de tela](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/fluxo-telas.md).
