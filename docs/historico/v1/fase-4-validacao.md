Fonte histórica: [a92f7ff / docs/fase-4-validacao.md](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/docs/fase-4-validacao.md). Texto/evidências pertencem ao contexto de origem; produto e procedimentos atuais estão no [índice](../../README.md). Os endereços locais foram reconciliados sem renovar o aceite da origem.

# Entrega da fase 4 — núcleo de agendamento

Data: 08/09/2026. Branch local: `feat/gabriel-nucleo-agendamento`.

O backend agora executa o fluxo de agendamento: consulta de horários, criação, detalhe, cancelamento, reagendamento e conclusão. Regras de conflito estão no PostgreSQL e nas validações do servidor. Interface, validação com telas e publicação continuam nas fases 5–7. Nenhuma alteração desta rodada foi enviada ao remoto.

## Implementado

- Horários disponíveis por serviço/data/prestador, com grade ancorada na abertura e duração do serviço.
- Validação de início futuro, término no mesmo dia, fechamento e endpoints locais ambíguos/inexistentes. Aritmética sem wrap de meia-noite.
- Criação com cliente/serviço/prestador ativos e término calculado pelo servidor, sem aceitar campos protegidos do cliente.
- Coluna calculada FaixaHorario (tsrange) e exclusões GiST: por prestador e global entre serviços sem profissional. Intervalos adjacentes são permitidos.
- Cancelamento idempotente, reagendamento atômico com novo ID e conclusão manual após o horário final. Estado Concluido não cancela/reagenda.
- Reagendamento pode reutilizar o próprio intervalo: o cancelamento é persistido dentro da transação antes da substituta, ainda sem commit. Falha restaura o original.
- Disputas com disponibilidade e cadastros usam o protocolo Serializable já implementado; exceções das duas constraints conhecidas retornam 409 HORARIO_INDISPONIVEL.
- Endpoints mutáveis e detalhe são exclusivos do atendente. Prestador continua limitado à própria agenda.

## Evidências

| Verificação | Resultado |
|---|---|
| SQL direto antes de ligar o fluxo C# | 8 casos aprovados; incluidos novamente na suíte completa |
| Suíte completa | 127 aprovados: 19 unitários e 108 integração |
| Dois limites complementares de disponibilidade | 2 aprovados, sem alterar o código de aplicação após a suíte completa |
| Total de casos distintos aprovados | 129, nenhum ignorado |
| Build Release | Sem avisos ou erros |
| Restore travado e formatação | Aprovados |
| Modelo versus migration | Sem alterações pendentes |
| PostgreSQL de desenvolvimento | Três migrations aplicadas e as duas constraints confirmadas |
| Consulta NuGet de vulnerabilidades | Nenhum pacote vulnerável apontado pelas fontes consultadas |
| Fluxo HTTP/Kestrel em banco temporário | Aprovado; banco removido ao fim |

Arquivos TRX locais: TestResults/phase4-sql-verified, TestResults/phase4-full e TestResults/phase4-boundary, ignorados pelo Git. Os oito testes SQL iniciais não foram somados em duplicidade ao total de 129.

O fluxo HTTP real cobriu login/cadastros, lista de horários, criação, conflito, reagendamento no próprio intervalo, cancelamento, duas chamadas com resultados 201/409, cascata de disponibilidade e conclusão de um registro histórico de teste. Esse smoke complementa as barreiras determinísticas dos testes de integração; duas chamadas sem barreira, isoladamente, não foram tratadas como prova suficiente da corrida.

## Concorrência e rollback comprovados

- Duas pré-checagens concluídas antes da gravação: exatamente uma criação aceita, para os dois tipos de agenda.
- Criação versus redução/desativação de janela, controlando quem grava primeiro: rejeição da criação incompatível ou cancelamento pela cascata na ordem inversa.
- Criação versus alteração de duração/vínculo, inativação e exclusão de cliente/serviço/prestador, nos dois ordenamentos: nenhuma reserva fica vinculada a estado inválido.
- Dois reagendamentos do mesmo original: apenas uma substituta; cancelar versus concluir: uma transição válida vence.
- Falha após o flush de cancelamento do reagendamento: original restaurado e nenhuma substituta persistida.
- Janela alterada no mesmo dia: atendimento já iniciado preservado; falha repetida no commit restaura a janela e todos os agendamentos.
- Reversão e reaplicação da nova migration, exclusivamente no banco efêmero de teste.

Fixtures passaram a isolar dados por cenário, pois serviços sem prestador compartilham uma agenda global. O limite de classes paralelas é dois; as corridas internas continuam explícitas. O timeout do CI foi ampliado para 30 minutos para comportar a suíte expandida e inicialização dos containers.

Na primeira aplicação local, o PostgreSQL interrompeu a conexão durante recuperação interna. O histórico foi conferido antes de repetir a migration; a aplicação seguinte terminou e as constraints foram verificadas. Não se atribuiu uma causa sem evidência, não se apagaram registros e não se alteraram migrations anteriores.

## Qualidade do código desta fase

**8,7/10 — Bom. Confiança alta no backend exercitado localmente.**

| Critério | Nota | Peso |
|---|---:|---:|
| Correção e requisitos | 9,0 | 25% |
| Clareza e intenção | 8,5 | 20% |
| Coesão e simplicidade | 8,5 | 15% |
| Acoplamento e arquitetura | 8,5 | 15% |
| Testes e testabilidade | 9,0 | 15% |
| Erros, validação e segurança | 8,5 | 10% |

Não foram identificados bloqueadores remanescentes para a fase 4. Isso não declara o produto completo pronto: UI, Windows, CI remoto desta branch e hospedagem não foram validados nesta rodada. O banco impede overlap por conta própria; regras que cruzam configuração/cadastro dependem dos Services e do protocolo transacional para todos os escritores.

## Continuidade

Operação em docs/agendamentos.md; contratos em SDD.md/docs/api.md; decisão em ADR-15. A migration falha diante de sobreposições preexistentes, sem corrigi-las automaticamente. Requisição com resultado desconhecido por falha de rede exige consultar a agenda antes de repetir; não há chave de idempotência no MVP.

**Próxima fase:** interface. Escolher framework/armazenamento do token e preparar a experiência de atendente/prestador antes de implementar as telas, após liberação de Gabriel.
