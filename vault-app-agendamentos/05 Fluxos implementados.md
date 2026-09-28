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
| Empresa | Publicado para teste interno | Criar empresa/espaço; convites para contas existentes, aceite/recusa/revogação e funções por vínculo. Operação exige assinatura ou piloto ativado pela CLI. |

Exemplo de demonstração: entrar, cadastrar um cliente e serviço particulares, escolher data futura, criar atendimento, conferir conflito em tentativa simultânea, gerar link e cancelar como cliente em janela isolada. Para empresa, usar **somente uma empresa de demonstração autorizada**, ativar piloto pela operação e seguir convite → aceite → cadastro → atendimento. Não habilitar assinatura fictícia.

**Não afirmar como publicado:** e-mail automático, conta criada pelo convite, dono atendendo como profissional da própria empresa, propostas de mudança com aceite do cliente, financeiro, assinatura real ou nova IA. Cada um aparece em [[08 Roadmap]].

**Em revisão local:** a tela Empresas já permite ao dono propor seus próprios períodos e aceitá-los em Convites recebidos, manter espaços e alterar catálogo/política da agenda conforme sua permissão. O serviço protege conflitos e compromissos; esses fluxos ainda não foram integrados/publicados. O cadastro por convite segue pendente.

Fontes: [guia de demonstração da v2](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-v2-interna.md), [fluxos de tela](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/fluxo-telas.md), [piloto](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/sdd-v2-piloto-empresarial.md).
