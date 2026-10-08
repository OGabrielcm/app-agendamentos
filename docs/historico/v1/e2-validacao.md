Fonte histórica: [a92f7ff / docs/e2-validacao.md](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/docs/e2-validacao.md). Texto/evidências pertencem ao contexto de origem; produto e procedimentos atuais estão no [índice](../../README.md). Os endereços locais foram reconciliados sem renovar o aceite da origem.

# E2 — validação local de contas e sessão

Resultado local: aprovado. Publicação e comprovação do encaminhamento Vercel/Railway entram no fechamento E5.

- 176 testes backend aprovados: 37 unitários e 139 integração PostgreSQL. Evidências em TestResults/evolution/e2-full-verified.
- Convites, expiração/reemissão, definição única, perfil restrito, bloqueio/unblock e preservação de contas na migration verificados.
- Sessão restaurada sem ampliar validade; cookie HttpOnly/Secure/Strict testado; logout e senha revogam cookie/JWT; tentativas de mutação com origem indevida ou sem cabeçalho foram recusadas com zero gravações, seguidas de controle positivo.
- Duas corridas sincronizadas após leituras reais: link consumido uma vez e preservação de um gestor ativo.
- Duas passagens UI finais sem retries em e2-ui-final1.json/e2-ui-final2.json: convite e recuperação por link, senha escolhida pela pessoa, recarga, bloqueio, troca própria, logout, último gestor e SQL de estados/auditoria.
- Desktop e 390x844 revisados; axe sem violações na página de contas executada. Dispositivo físico, usabilidade humana e domínio publicado ainda não medidos.

Correções encontradas: consulta de profissionais precisava variar com o perfil selecionado; hierarquia de títulos de contas e texto de sessão foram atualizados. O fixture passou a limpar auditoria apenas em seu banco efêmero. Testes anteriores de CORS e rollback foram reconciliados com a evolução, sem remover verificações de autorização ou constraints.

Um conflito real de COMMIT revelou rollback inválido em transação já encerrada. A falha foi reproduzida também no UnitOfWork compartilhado antes da correção; CommitRetryTests preserva a regressão nativa. Correção registrada separadamente em 005ca92.

Contas sintéticas e auditoria da execução UI foram preservadas. Links e senhas não foram incluídos nas evidências. O ambiente anterior não foi apagado.
