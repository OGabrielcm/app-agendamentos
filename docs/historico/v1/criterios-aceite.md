Fonte histórica: [a92f7ff / docs/criterios-aceite.md](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/docs/criterios-aceite.md). Texto/evidências pertencem ao contexto de origem; produto e procedimentos atuais estão no [índice](../../README.md). Os endereços locais foram reconciliados sem renovar o aceite da origem.

# Critérios de aceite — plano de verificação

Estado em 08/09/2026: AC01–AC27 cobertos no escopo do MVP. A fase 4 registrou a base de backend em [fase-4-validacao.md](fase-4-validacao.md); a suíte final passou com 135 testes. UI01–UI10 complementam os aspectos de interface de AC02, AC04–AC07, AC15–AC19 e AC26. PUB01/PUB02 e CI01 completam a publicação de AC27; PUB03 verifica recuperação. Resultados, ambientes e limites em [entrega-final.md](entrega-final.md). Testes de concorrência continuam pertencendo ao backend/PostgreSQL, não são inferidos de capturas de tela.

## Matriz de comportamento

| ID | Requisito | Cenário e resultado obrigatório | Verificação prevista |
|---|---|---|---|
| AC01 | RF09, RNF02 | Login válido emite token; senha incorreta tem mensagem genérica; token ausente, expirado, alterado, com emissor/audiência inválidos retorna 401 | Integração HTTP |
| AC02 | RF10 | Prestador recebe 403 em cadastros e comandos; agenda sem filtro usa seu vínculo; filtro de outro e vínculo ausente recebem 403 | Integração HTTP + UI |
| AC03 | RF14 | Provisionamento cria primeira conta, vincula prestador existente e não redefine senha nem duplica conta ao repetir; não há cadastro público | Integração + procedimento local |
| AC04 | RF01–RF03, RF11 | Cadastros válidos são persistidos; nome/telefone inválidos são rejeitados; inativos não entram em nova reserva | Unitário + integração |
| AC05 | RF11 | Exclusão sem vínculos funciona; histórico cancelado/concluído também bloqueia exclusão; vínculo a usuário protege prestador | Integração com FKs reais |
| AC06 | RF11 | Inativação com reserva futura Agendado é rejeitada; sem ela, funciona; histórico permanece consultável; reativação permite nova reserva | Integração + UI |
| AC07 | RF12 | Alterar duração/RequerPrestador com reserva futura retorna 409; nome/preço continuam editáveis; sem futuras, alteração não recalcula reservas antigas | Integração |
| AC08 | RF02, RF08, RF13 | Duração zero/negativa/fracionada, janela invertida/igual, segundos não zero e virada de dia são rejeitados; janela única por serviço/dia | Unitário + integração de CHECK/unique |
| AC09 | RF04, RF08 | Janela 08:00–09:00 com duração 30 gera 08:00 e 08:30; nenhum slot ultrapassa fechamento; início fora da grade é rejeitado na escrita | Unitário + integração |
| AC10 | RF04 | Prestador obrigatório ausente e vínculo enviado para serviço sem profissional são rejeitados; profissionais diferentes produzem suas próprias listas | Integração HTTP |
| AC11 | RF05 | Barba 08:20–08:40 bloqueia Corte 08:30 do mesmo prestador; intervalos adjacentes sem sobreposição são permitidos | Unitário + PostgreSQL |
| AC12 | RF05 | Exame/Retorno sem prestador se bloqueiam mesmo sendo serviços diferentes; profissionais diferentes podem coincidir; grupo global não bloqueia grupo com prestador | Integração PostgreSQL |
| AC13 | RF04, RF13 | Serviço inativo ou dia sem funcionamento retorna lista vazia; relógio fixo remove início passado/igual e preserva futuro; fuso do navegador não altera resultado | Unitário + integração |
| AC14 | RF13 | Horário local ambíguo/inexistente não é oferecido nem salvo; consultas históricas continuam possíveis | Unitário com fuso/relógio controlados |
| AC15 | RF06 | Cancelamento libera intervalo; repetição é inofensiva; reserva cancelada não é reagendada nem concluída | Integração |
| AC16 | RF06 | Reagendamento gera substituta e cancela original; falha forçada após cancelar e antes do commit deixa original Agendado e nenhuma substituta | Integração PostgreSQL |
| AC17 | RF06 | Consulta de reagendamento desconsidera somente o original Agendado do mesmo serviço; reagendar aceita sobreposição apenas com o próprio original; POST de criação nunca ignora a reserva consultada | Integração |
| AC18 | RF13 | Conclusão antes/no fim é rejeitada, após fim é aceita; concluído não cancela/reagenda; concluir novamente mantém estado | Unitário + integração |
| AC19 | RF12 | Redução/desativação cancela todos os futuros afetados e retorna lista para contato; preserva reservas que cabem e atendimentos iniciados; rollback desfaz tudo | Integração + UI |
| AC20 | RF05, RNF01, RNF07 | Duas requisições simultâneas para intervalo conflitante: uma aceita e outra recebe 409; banco termina com uma única reserva não cancelada | HTTP + PostgreSQL concorrente |
| AC21 | RF12, RNF10 | Criar versus reduzir/desativar disponibilidade em ambos os ordenamentos: nenhuma reserva futura ativa fica fora da janela confirmada | Integração concorrente |
| AC22 | RF11–RF12, RNF10 | Criar versus mudar duração/vínculo, inativar ou excluir cliente/serviço/prestador: estado final respeita todas as regras e FKs | Integração concorrente |
| AC23 | RF06, RF13, RNF10 | Dois reagendamentos da mesma reserva criam no máximo uma substituta; cancelar versus concluir respeita uma transição válida | Integração concorrente |
| AC24 | RNF04, RNF10 | Falha 40001/40P01 em escrita ou commit repete a operação completa em novo contexto; esgotamento retorna 409, sem gravação parcial | Integração + teste controlado de falha |
| AC25 | RNF01, RNF08 | Inserção SQL direta prova as duas exclusões; duração/intervalo inválidos e status não reconhecido falham nas constraints correspondentes | PostgreSQL real |
| AC26 | RF04–RF07, RNF03 | Login → cadastros → serviço/prestador → data/horário → agendar → conflito → cancelar → horário livre funciona pela UI | Ponta a ponta |
| AC27 | RNF05 | Clone limpo inicia com README; migrations funcionam; CI compila/testa; ambiente publicado repete fluxo essencial | Setup + pipeline + smoke |

## Protocolo dos testes concorrentes

Usar PostgreSQL real em Testcontainers, conexões e DbContexts independentes. `Task.WhenAll` sozinho não comprova disputa: sincronizar pontos de leitura/escrita com barreiras controladas e timeout, sem sleeps como garantia. Não compartilhar a mesma transação de fixture entre os participantes. Reconsultar o estado com um contexto novo após os commits.

Testar ambos os ordenamentos nas disputas de configuração, uma falha de serialização reproduzível, repetição bem-sucedida e esgotamento controlado. A sincronização só se aplica à tentativa alvo e não pode bloquear para sempre uma tentativa repetida. A prova da constraint por SQL direto é separada da prova do protocolo de Services.

## Evidência de conclusão

Registrar por cenário: commit, comando/ambiente, resultado esperado/obtido e evidência de estado persistido quando aplicável. Para UI, incluir evidência da tela e da resposta relevante, sem tokens/senhas/dados reais. Nenhuma fase fica concluída apenas por estar documentada; atualizar PROGRESS.md com resultados efetivamente executados.
