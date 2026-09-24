# Recorte v2: link individual do atendimento

Estado: implementação em branch empilhada para revisão. Não publicado. Este é o primeiro recorte da fase 4; o envio automático de e-mail, a central de avisos e as propostas de troca ainda dependem de recortes próprios.

## Revisão de arquitetura da fase 3

As agendas particular e empresarial continuam na mesma tabela contextual, com dono explícito, proteção de sobreposição no PostgreSQL e autorização por contexto. As séries da fase 3 usam os mesmos atendimentos e validam cada ocorrência antes da gravação integral. A interface não oferece remarcação direta da equipe porque ainda não há confirmação do cliente. Não foram introduzidas dependências externas pela fase 3. O risco aberto é comunicação: criar ou alterar um atendimento no banco não envia aviso. Este recorte começa a resolver a página do cliente, sem declarar essa lacuna encerrada.

## Fluxo e segurança

Um profissional pode gerar o link de seu atendimento particular; em empresa, somente o profissional daquele atendimento com vínculo ativo ou quem possui `AgendaGerir` pode fazê-lo. O botão fica no Calendário v2. Cada emissão cria segredo aleatório de 256 bits e guarda somente SHA-256 no banco. Gerar outro link invalida o anterior; a interface avisa disso. Uma remarcação efetiva pela API também invalida o link anterior: a equipe precisa gerar e compartilhar outro para o novo horário. Reenviar o mesmo horário não invalida o link. A resposta privada inclui o token e o celular do cliente para copiar o link ou abrir uma mensagem editável no WhatsApp. Abrir o WhatsApp não comprova envio.

O navegador guarda o segredo no fragmento `#/atendimento/{token}`; as chamadas públicas enviam o token no corpo do POST, sem autenticação. `POST /api/v2/cliente/atendimento/consultar` mostra apenas cliente, serviço, profissional, empresa quando houver, data, horário e situação. `POST /api/v2/cliente/atendimento/cancelar` aceita mensagem opcional de até 500 caracteres e exige uma confirmação visível na página. Ambas as rotas têm limitação por IP e resposta sem cache. Token incorreto, substituído ou após o fim do atendimento retorna 404.

O cliente pode cancelar até o início do atendimento, inclusive depois do prazo configurado. O prazo apenas classifica o cancelamento como tardio. Cancelar registra a mensagem opcional, libera a vaga e a cota particular, cria evento de auditoria sem fingir que o cliente possui conta e mostra o cancelamento na agenda pessoal e empresarial autorizada. Status, hash do link e início/fim UTC são tokens de concorrência do EF: uma transição validada antes de uma remarcação não pode sobrescrever o novo horário. A disputa retorna 409; um link já invalidado retorna 404. A migration `TrackBookingScheduleConcurrency` registra somente esses metadados, sem DDL. O link permanece consultável até o fim para mostrar que o atendimento já foi cancelado, mas não permite cancelar novamente.

## Limites e verificação

Ainda não há envio automático por e-mail, lembretes, aviso imediato fora da agenda, proposta de remarcação, confirmação de entrega nem WhatsApp automático. A tela da equipe gera um link para compartilhamento manual; não deve ser confundida com a confirmação automática prevista para a fase 4. Os dados da agenda antiga continuam fora deste fluxo.

Testes HTTP/PostgreSQL devem verificar escopo pessoal/empresarial, segredo em hash, rotação, cancelamento regular e tardio, auditoria e visibilidade restrita da mensagem. A navegação deve verificar a página sem login e a confirmação explícita antes do cancelamento. Build, formatação, migração e modelo EF são gates da PR.
