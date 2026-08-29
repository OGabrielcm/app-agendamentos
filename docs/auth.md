# Notas de Autenticação (JWT)

**Status:** placeholder — a preencher na Etapa 2 do RoadMap.

Este arquivo vai documentar, para o time (que nunca trabalhou com JWT):
- O que é um JWT e o que são claims
- Quais claims este projeto usa (`sub`, `papel`, `prestadorId`) e por quê
- Tempo de expiração escolhido e a razão de não haver refresh token no MVP (SDD §8)
- Onde a chave de assinatura fica armazenada (variável de ambiente, nunca no código)
- Como o frontend guarda e envia o token
- Erros comuns (token expirado, claim ausente, assinatura inválida) e como diagnosticá-los

Ver SDD.md §8 para as decisões já fechadas; este arquivo é a versão didática/expandida para quem está aprendendo o conceito pela primeira vez.
