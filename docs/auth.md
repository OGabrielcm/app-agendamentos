# Notas de Autenticação (JWT)

**Status:** implementação não iniciada. Contrato revisado em SDD §8 e docs/api.md; preencher o procedimento executável na fase 3 do RoadMap.

Este arquivo vai documentar, para o time (que nunca trabalhou com JWT):
- O que é um JWT e o que são claims
- Quais claims este projeto usa (`sub`, `papel`, `prestadorId`) e por quê
- Tempo de expiração escolhido e a razão de não haver refresh token no MVP (SDD §8)
- Onde a chave de assinatura fica armazenada (variável de ambiente, nunca no código)
- Como o frontend guarda e envia o token
- Erros comuns (token expirado, claim ausente, assinatura inválida) e como diagnosticá-los

Ver SDD.md §8 para as decisões já fechadas; este arquivo é a versão didática/expandida para quem está aprendendo o conceito pela primeira vez.

## Obrigações da implementação

Seguir ADR-10/11: contas pelo procedimento administrativo com Identity, sem cadastro público, tela de usuários ou senha fixa. O procedimento deve orientar entrada segura de senha, criação idempotente e recuperação de acesso pelo operador do ambiente. Não documentar comandos como executados antes de existir o backend.

Autorização por papel e escopo de prestador é obrigatória, além de validar JWT. A matriz por rota e os códigos de erro estão em [api.md](api.md); AC01–AC03 em [criterios-aceite.md](criterios-aceite.md) são a evidência esperada.
