# Rascunho local de PR — continuidade acadêmica e IA de agenda

Este arquivo contém texto revisável. Nenhuma PR foi aberta ou publicada. Branch candidata: `feat/gabriel-rodada-noturna`; base `main 78891ef`.

## Objetivo

Retomar o roadmap aprovado com rastreabilidade acadêmica e duas entregas incrementais: aviso de contatos coincidentes entre clientes visíveis e primeira fase do assistente local da própria agenda. Preservar os estados operacionais históricos e todos os requisitos ainda pendentes.

## Alterações

- Aviso acessível e não bloqueante, sem cruzar contextos ou presumir identidade; mantém cadastro/payload existentes.
- API/UI de resumo e lacunas particulares em janela explícita; modelo local organiza referências verificadas de fatos mínimos. Snapshot e credencial revalidados após inferência; sem escrita ou migration.
- Limites de transporte e feature desabilitada por padrão. Avaliador Node sintético preparado para a futura chamada real.
- Roadmap completo, matriz RF/RNF/F01–F18, roteiro de demo/defesa e documentação/vault reconciliados.

## Evidências locais

Build/pacote Release e formatação aprovados; 30 unitários e 161 integrações com PostgreSQL, oito testes frontend, oito jornadas Chromium mockadas sem retry, três testes do avaliador. Revisão independente identificou e depois confirmou a correção da revogação/expiração durante inferência. [Comandos, artefatos e versões](fechamento-rodada-noturna-2026-10-01.md).

## Limitações para revisão

Não há inferência real: Ollama ausente neste computador. O papel limitado do modelo ainda exige avaliação de utilidade; consulta empresarial e requisitos restantes continuam no roadmap. Backend HTTP e frontend com API simulada foram verificados separadamente; a nova UI não teve jornada combinada com API real. Uso físico e aceite acadêmico/humano não confirmados. Sem nova CI remota, publicação ou envio de e-mail. Preços/provedor/retenção não definidos.

Antes de qualquer publicação, respeitar a autorização vigente, os gates do repositório e o checkpoint de escala/saída. A presença deste rascunho não autoriza push, PR, merge ou deploy.
