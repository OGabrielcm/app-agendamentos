# Revisão final das regras v2 e retomada da codificação

> Estado: proposta para revisão em 23/09/2026. As decisões já aprovadas estão em [regras-negocio-v2.md](regras-negocio-v2.md). Nada nesta página transforma uma proposta em decisão aprovada nem autoriza alterar o aplicativo ou a base publicada.

## Decisões que faltam fechar

| ID | Minha recomendação | Exemplo e razão |
| --- | --- | --- |
| D1 — cliente no mesmo horário | Na mesma empresa ou agenda particular, avisar e impedir por padrão dois atendimentos ativos do **mesmo cadastro** em horários sobrepostos. A empresa pode habilitar exceção para serviços simultâneos feitos por profissionais e em espaços diferentes; quem marca confirma a exceção e ela fica registrada. Na atuação particular, o autônomo também pode confirmar a exceção se ela for viável. Nunca permitir conflito do profissional ou do espaço. Não cruzar clientes entre contextos. Suspeitas de cadastro duplicado seguem para revisão sem travar o atendimento. | Maria já está marcada às 10h: o segundo serviço pede revisão. Se salão permitir cabelo e manicure juntos, com pessoas e espaços livres, a equipe confirma; dois cortes com o mesmo barbeiro continuam bloqueados. |
| D2 — exceção fora do acordo | Um atendimento empresarial fora do horário contratado pode ocorrer pontualmente com aceite do profissional e de quem tem autorização para gerir horários da empresa. O espaço e o profissional precisam estar livres. A proposta pendente não confirma a reserva; no aceite final, conferir disponibilidade de novo. O acordo habitual não muda. | João usa a cadeira até 15h, mas aceita atender uma terça às 17h. A exceção só vale naquela data. |
| D3 — mudança de horário do vínculo | Reduzir ou mover horários exige nova proposta e aceite do profissional. Atendimentos futuros atingidos precisam ser resolvidos antes da nova regra vigorar: manter onde couber, transferir/remarcar com aceite do cliente ou cancelar com aviso. O acordo antigo vale até lá. | Se a nova escala tira a sexta, um cliente já marcado para sexta não desaparece nem muda sozinho. |
| D4 — aluguel durante ausência | Na ausência voluntária, o aluguel fixo continua devido enquanto o espaço permanece reservado ao profissional. Desconto ou suspensão requer ajuste explícito entre as partes, válido para frente e registrado. Fechamento decidido pela empresa é outro caso: gerar pendência financeira para acordo manual, sem presumir a regra da ausência. | João tira uma terça livre e mantém a cadeira. O valor continua; se a barbearia fecha, o acerto é registrado à parte. |
| D5 — prazo de cancelamento do cliente | Adotar **12 horas** como valor inicial configurável pela empresa ou pelo autônomo na atuação particular. O prazo apenas classifica regular/tardio; o cliente pode cancelar depois dele, sem multa automática. | Cliente cancela 3h antes: a vaga libera, aparece como tardio e os responsáveis recebem aviso. |

D1–D5 são as cinco sugestões que estavam abertas no documento de regras. Minha recomendação é aprová-las juntas, ou corrigir apenas os IDs com os quais você discorda.

## Regras de execução para tornar a primeira etapa verificável

Estas são interpretações operacionais propostas. Se aprovadas, entram na especificação da primeira etapa; não mudam as decisões anteriores.

1. **Contexto explícito:** cada cliente, serviço, reserva, espaço, permissão, notificação e lançamento pertence a uma empresa ou à atuação particular. O servidor confere a permissão em toda leitura e escrita; ocultar botão na interface não basta.
2. **Conflito sem vazamento:** para impedir que um profissional se comprometa em dois lugares, o sistema consulta todos os contextos dele. Para a empresa que consulta, compromissos externos aparecem apenas como indisponibilidade, sem cliente, valor, local ou motivo.
3. **Gravação de séries:** recorrência mostra todas as datas, conflitos e consumo da cota antes da confirmação. Depois de a pessoa escolher quais ocorrências criar, o servidor valida outra vez. Se surgir conflito, volta para revisão; uma série incompleta nunca é criada em silêncio.
4. **Histórico preservado:** o atendimento retém preço, duração, profissional, espaço, contexto e versão das condições financeiras da marcação. Mudanças posteriores do catálogo, acordo ou plano não reescrevem atendimentos antigos.
5. **Permissão mínima:** funções financeiras e outras delegações empresariais só são liberadas explicitamente pelo empreendedor e ficam auditadas. Transferir a empresa, encerrá-la definitivamente e administrar a assinatura permanecem exclusivas do proprietário.
6. **Dois tipos de pagamento:** pagamento pelo cliente após o serviço e acertos entre empresa/profissional são registrados manualmente. A assinatura da plataforma é outro fluxo, cuja cobrança real será integrada quando preços e provedor forem definidos.
7. **Mudança segura de dados:** a aplicação funcional já possui contas e reservas. Toda migração precisa preservar esses dados, ter verificação e plano de reversão; não se presume reiniciar a base publicada.

## O que já está suficientemente definido

A conversa e [regras-negocio-v2.md](regras-negocio-v2.md) já definiram: conta pessoal com múltiplas empresas; agenda particular e empresarial separadas; visibilidade por papel; 30 atendimentos particulares mensais no gratuito; espaços 5/10/20 nos planos empresariais; convites e transferências com validade de sete dias; aceite para mudanças de vínculo; encerramento sem atendimentos futuros abandonados; cliente sem conta, com e-mail/celular obrigatórios; comunicação por e-mail e WhatsApp manual; recorrência; cancelamento inclusive tardio; financeiro pago, acordos de aluguel/comissão e auditoria. A IA atual não será referência para o novo fluxo.

## Comparação com a aplicação existente

A branch de documentação atual deriva de uma main cujo PROGRESS ainda diz que o código não começou. Isso está desatualizado frente à branch **feat/gabriel-evolucao-ia**, que contém a aplicação funcional. Esta análise leu código e documentos nessa branch, mas **não executou testes nem verificou a publicação agora**. O arquivo fornecido anteriormente como “Documento de Requisitos 1.docx” foi conferido: é um modelo em branco, com instruções de preenchimento e tabelas vazias; não acrescenta requisitos específicos do aplicativo.

| Área | Estado observado na branch funcional | Implicação |
| --- | --- | --- |
| Contas | Usuário tem papel Atendente ou Prestador e vínculo opcional a prestador. | Criar empresa, propriedade, múltiplos vínculos e permissões granulares é mudança de domínio. |
| Cliente | Modelo exige nome e telefone. | Acrescentar e-mail obrigatório, contexto e cadastro central por empresa com migração. |
| Agenda | Agendamento tem cliente, serviço, prestador, data, horas e estados agendado/cancelado/concluído. | Acrescentar espaço, contexto, não compareceu, recorrência, cota, histórico de preço/duração e novos fluxos. |
| Auditoria | Registro básico de autor, ação, recurso e data. | Acrescentar contexto e detalhes suficientes para o histórico empresarial sem expor dados particulares. |
| Interface | Navegação de uma operação interna para equipe. | Criar áreas por contexto, calendário pessoal unificado, permissões e pendências. |
| IA | Assistente local de criação de agendamento. | Redesenhar depois dos fluxos principais, conforme decisão do usuário. |

### Conflitos com os contratos anteriores

Os documentos antigos têm decisões válidas para o produto de treinamento, mas algumas contradizem o produto v2. Para cada conflito há três caminhos: **A** manter o contrato antigo (não atende às regras v2), **B** substituí-lo de uma vez (eleva risco de perda de dados) ou **C** registrar nova decisão, migrar por etapas e manter as garantias úteis do código anterior. **Recomendo C**; aprovação deste pacote aprova a direção de produto, enquanto o desenho da migração será revisado na PR técnica.

| Contrato anterior | Conflito com v2 | Reconciliação recomendada |
| --- | --- | --- |
| [ADR-07](../ADR.md) e [SDD](../SDD.md): um usuário Prestador aponta opcionalmente para um único cadastro de prestador. | A mesma pessoa precisa atuar por conta própria, possuir empresa e aceitar vínculos com várias empresas. | Criar identidade pessoal e vínculos por contexto, preservando referências antigas durante migração. Não transformar cada empresa em uma nova conta da pessoa. |
| [ADR-04](../ADR.md) e SDD: bloqueio por prestador e bloqueio global para serviços sem prestador. | O produto v2 permite atendimentos simultâneos em espaços diferentes e exige proteção de espaço e profissional em todos os contextos. | Preservar a garantia de concorrência no banco, mas redesenhar as chaves de exclusão para profissional e espaço. Resolver o tratamento de reservas antigas sem prestador no plano de migração; não simplesmente remover a proteção atual. |
| SDD §6.3: reduzir/desativar disponibilidade cancela reservas futuras automaticamente. | Mudança do vínculo exige aceite e resolução explícita dos clientes; fechamento empresarial confirmado tem cancelamento e e-mail próprios. | Separar alteração de acordo de fechamento excepcional. No primeiro caso, impedir vigência até resolver afetados; no segundo, aplicar o fluxo de fechamento aprovado. |
| SDD §8.1: prestador apenas consulta a própria agenda; atendente cria e gerencia reservas. | O profissional v2 pode agendar seus próprios clientes na empresa e atender no particular. | Criar permissões por ação e contexto. Preservar a leitura restrita de colegas e particulares. |
| [REQUISITOS.md](../REQUISITOS.md) RF03: cliente tem nome e telefone. | Nome, e-mail e celular foram definidos como obrigatórios para novos cadastros. | Exigir os três para novos clientes e planejar tratamento dos registros antigos sem e-mail, sem inventar endereço e sem apagar histórico. |

## Ordem recomendada para voltar ao código após aprovação

1. **Reconciliação e base:** confrontar as regras aprovadas com REQUISITOS/PRD, ADR, SDD, RoadMap e PROGRESS. Criar uma branch de implementação a partir de feat/gabriel-evolucao-ia e incorporar nela os documentos aprovados; enviar PR revisável sem fazer merge automático em main. O arquivo ARCHITECTURE descreve o que existe; atualizá-lo junto da mudança estrutural real. Cumprir a pendência documental do AGENTS da branch funcional na primeira mudança de código.
2. **Fundação:** contas, empresa, propriedade, vínculos, espaços, contextos e permissões. Critério mínimo: a empresa não lê dados particulares; atendente sem delegação não vê finanças; dono delega/revoga com auditoria.
3. **Disponibilidade:** convite, períodos contratados, cadeira e conflitos entre todos os contextos do profissional. Critério mínimo: quatro cadeiras aceitam quatro profissionais às 10h; a mesma cadeira ou o mesmo profissional não aceita sobreposição, mesmo com duas requisições simultâneas.
4. **Clientes e reservas:** cadastro por contexto, estados, cota de 30/mês, recorrência, troca e calendário. Critério mínimo: remarcação muda a cota de mês corretamente; cancelamento libera e falta conta; conflitos de série exigem escolha.
5. **Comunicação:** página por atendimento, confirmação, lembretes, falha/reenvio, avisos internos e atalho manual para contato. Critério mínimo: cancelar interrompe lembretes; falha no e-mail não apaga reserva e vira pendência.
6. **Financeiro e planos:** recebimento integral após serviço, despesas, acertos, dashboard, capacidade, upgrade e downgrade. Pagamentos reais de assinatura dependem de preços e provedor escolhidos.
7. **IA:** desenhar e validar nova utilidade com o usuário; não copiar o assistente atual.

Cada etapa deve ter critérios de aceite e PR revisável. Os cenários da primeira etapa estão no [rascunho de critérios de aceite](criterios-aceite-v2-fundacao.md). Aprovação deste pacote permite iniciar a **primeira etapa de codificação** após a reconciliação dos contratos. Ela não equivale a autorizar migração/publicação em produção.

## O que fica para uma decisão posterior, sem travar a fundação

- Preços dos planos e fornecedor de cobrança: necessários antes de lançar assinatura paga, não antes de modelar empresa e capacidade.
- Prazos de retenção e textos legais: necessários antes de lançamento, após revisão especializada; não fixar prazo arbitrário no código.
- Fórmula automática para desconto por fechamento empresarial: nesta versão, ajuste manual documentado e auditado.
- Nova experiência de IA: depende de fluxos principais estáveis e validação de utilidade.
- Revisão da integração das branches e dos contratos reconciliados: etapa técnica imediatamente após esta aprovação, sem exigir outra rodada de decisões de produto para iniciar a fundação.

## Resultado esperado da sua revisão

Você pode aprovar o pacote inteiro ou apontar os IDs/premissas a mudar. Com a aprovação, eu registro as decisões definitivas, preparo os contratos da primeira etapa e começo a implementação na base funcional, em mudanças pequenas e verificáveis.
