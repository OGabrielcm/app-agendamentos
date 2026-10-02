# G2.1 — revisão durável de clientes semelhantes

Recorte posterior ao contrato G1.2 da [retomada cloud](plano-retomada-cloud-2026-10-02.md). Regras aprovadas §6.1 sustentam pendência persistente e escolha explícita de pessoas diferentes. Coincidência não comprova identidade. Unificação continua fora até contrato de sobrevivência, campos e associações; nenhuma reserva ou registro será apagado ou transferido.

## Comportamento e limites

1. Criar/editar cliente com e-mail ou celular coincidente com outro cliente do mesmo contexto registra um par canônico pendente na mesma transação. E-mail usa minúsculas/trim existentes; celular usa apenas trim exato. Inclui inativos e não compara nomes, não infere país, identidade ou compartilhamento entre contextos. Cadastro urgente continua permitido; duas gravações concorrentes podem exigir repetição integral em 409.
2. O registro preserva IDs dos dois clientes, dono particular ou empresa, quais contatos coincidiram (flags, sem copiar contatos), autor/instante da detecção e estado `Pending`/`Different`. Unicidade do par evita duplicação. Corrigir contato não apaga pendência/histórico; nova coincidência não reabre decisão `Different` automaticamente. Backfill de cadastros anteriores e reabertura explícita continuam recortes futuros.
3. Titular particular e proprietário/`ClientesGerir` empresarial consultam e decidem. Profissional sem essa permissão pode criar um cliente e gerar pendência interna, mas a resposta de cadastro permanece idêntica: não revela outros clientes ocultos, contagem de coincidências ou pendências. Validar ambas as referências/contexto antes de projetar dados.
4. Confirmar pessoas diferentes é decisão explícita sobre o par, sem escolher sobrevivente nem alterar clientes, reservas, propostas, links, preços ou histórico. Prévia/lista contém fingerprint dos dados e estado apresentados; POST reconsulta e compara em transação serializável. Mudança, decisão simultânea ou revogação retorna erro coerente sem decisão duplicada. Auditar autor/contexto/recurso/instante sem copiar contatos.
5. Não excluir pendência nem transformar divergência de contato em confirmação automática. Estado decidido continua consultável no histórico autorizado. A interface informa que unificação ainda não existe; permite revisão sem inventar ação de unificar.
6. Exportação pessoal básica passa a incluir revisões particulares próprias com DTO explícito e referências validadas no snapshot existente. Formato versionado `schemaVersion:2`; conservar os campos anteriores. Limites de coleção/bytes e revalidação da credencial permanecem. Não incluir empresa, dados de outro titular ou entidades/navegações/segredos.

## Contrato HTTP

Bases `/api/v2/particular/clientes/revisoes` e `/api/v2/empresas/{companyId}/clientes/revisoes`.

- `GET ?status=Pending|Different&cursor=...`: página `{items,nextCursor}`, 50 por página, cursor contextual. Item `{id,status,createdAtUtc,decidedAtUtc,emailMatches,mobileMatches,firstCustomer,secondCustomer,fingerprint}`. Clientes são `ContextCustomerDto`; não expor identidade oculta a quem não gerencia o cadastro.
- `POST /{id}/pessoas-diferentes`: `{fingerprint}`; retorna item decidido. 400 para formato inválido, 404 para contexto/acesso/recurso indisponível e 409 para dados/estado alterados ou corrida. No-store. Não fornecer rota de unificação fictícia.
- Exportação acrescenta `customerReviews`, com `{id,firstCustomerId,secondCustomerId,emailMatches,mobileMatches,status,createdAtUtc,decidedAtUtc}`; IDs de autores empresariais ou outros dados de terceiros ficam fora.

## Responsáveis e critério de conclusão

| Responsável                              | Arquivos                                                                                                                                    | Critério                                                                                 |
| ---------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------- |
| Backend G2 Sol/Ultra                     | Nova entidade/configuração CustomerDuplicateReview, novo serviço CustomerDuplicateReviewService, novos testes CustomerDuplicateReviewTests  | Detecção, decisões, autorização e paginação; testes PostgreSQL reais                     |
| Coordenador                              | ContextCustomerService, AppDbContext/DI/controllers, migration/snapshot, exportação/contratos/testes associados e documentos centrais/vault | Composição transacional, schema aditivo revisado, exportação e validação integrada       |
| Frontend Sol/Ultra depois de concluir G1 | Novo CustomerDuplicateReviewPanel e specs dedicados                                                                                         | Lista/paginação/histórico, confirmação explícita, estados tardios/erros, desktop/celular |
| Coordenador                              | Integração ContextWorkspacePage, commits/branch/PR                                                                                          | Sem edição simultânea, diff e evidências finais                                          |

G1 e G2 não compartilham arquivos de implementação atribuídos, mas builds/migrations/testes finais serão coordenados. A migration é aditiva e `Down` não pode apagar decisões. Aplicação apenas em bancos sintéticos desta cloud. Testar par repetido, contextos distintos, cadastro urgente, contato corrigido, inativos, referências contaminadas, cliente oculto, decisões/criações concorrentes, revogação e exportação própria. Confirmar preservação de todas as associações e executar restauração com schema atual. G2 completo, unificação, backfill, política de retenção e publicação não serão declarados concluídos por esta fatia.
