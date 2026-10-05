# Correção da entrada monetária — PR #44

Base local `9dd91f6aa47213653855b106c902bcdecaca172b`, branch `feat/orchestrator-money-composition-2026-10-05`; clone compartilhado separado do checkout original. Preparação inicialmente sem composição da fundação #42, push ou merge remoto. A [composição local e seus gates](composicao-termos-monetarios-fundacao-2026-10-05.md) registram a integração posterior, preservando schema, dependências e regras financeiras.

O P2 foi reproduzido com `keyboard.insertText` no Chromium: `maxLength` cortava `0000000000001,239` para `0000000000001,23` e `00000,12345` para `00000,1234`; o formulário habilitado enviava `rentCents:123` e `commissionPercent:0.1234`. A correção remove somente os dois limites de caracteres, preservando o texto completo para os parsers exatos existentes. Precisão excedente bloqueia a proposta; valores válidos e limites continuam preservados.

O mesmo teste Playwright dos componentes teve seis falhas esperadas e dois limites aprovados no baseline, depois **8/8 aprovados** em 1440/390 px. Casos completos verificam os dois pares não zero, texto mantido, JSON exato, precisão inválida e zero POST mesmo com submissão programática. API simulada por callbacks em memória, sem servidor ou API real. `npm run test:mock` descobre os oito casos novos; override local do Chromium fica ignorado. **25/25 Node individuais**, `npm test`, build e Prettier aprovados. Suite completa de mocks e backend não foram repetidos nesta correção.

## Limite de acesso e descoberta histórica

O profissional original da captura persistida mantém a consulta mínima própria por ID conhecido em `GET /api/v2/financeiro/atendimentos/{bookingId}/snapshot`, inclusive após saída, com credencial e autorização revalidadas. Legado sem captura segue os guards do profissional atual; não infere origem histórica nem conserva acesso após transferência por suposição.

A interface abre a captura pela linha da agenda atualmente autorizada com `canReadFinancialSnapshot`. Esta fatia não entrega uma lista própria de atendimentos ou capturas históricas para vínculos encerrados. Histórico de acordos e consulta de captura por ID são recursos distintos; acesso mínimo ao endpoint não comprova descoberta pela agenda após saída.

Artefatos da correção em `/tmp/orchestrator-money-precision-correction/frontend/test-results/`, somente dados sintéticos e ignorados pelo Git. Patch revisado dos três arquivos de aplicação/testes: SHA256 `9e11b80e9ea4946c47d4eb69bd6647b40c5c582093254e9833561bc10972fd81`. Composição, revisão final, CI e publicação são etapas posteriores do coordenador; MERGE HOLD de produção permanece independente dessas verificações locais.
