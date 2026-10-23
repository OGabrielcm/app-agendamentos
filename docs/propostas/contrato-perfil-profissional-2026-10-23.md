# Perfil do profissional em Minha conta — proposta v1.0

23/10/2026. Maturidade: **proposta com implementação na mesma PR**. Base: main `085d867`. Segue o [ADR-79](../../ADR.md#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) (só profissional autônomo) e a decisão de Gabriel de 23/10: Minha conta em 4 abas (Perfil, Horário, Pagamentos, Segurança e dados), com perfil editável e plano visível.

## 1. Perfil

`GET /api/v2/minha-conta/perfil` e `PUT /api/v2/minha-conta/perfil`, autenticados, sempre do próprio usuário, `no-store`.

| Campo | Onde fica | Regra |
| --- | --- | --- |
| `nome` | `AspNetUsers.Nome` | Obrigatório, 1 a 150 caracteres sem espaço nas pontas (mesma regra da criação de conta). |
| `email` | `AspNetUsers.Email` | Só leitura. |
| `whatsApp` | `AspNetUsers.PhoneNumber` | Opcional. Guarda só os dígitos, de 10 a 13. Vazio apaga. |
| `profession` | tabela nova `PerfisProfissionais` | Opcional. 1 a 60 caracteres sem espaço nas pontas. Vazio apaga. |

- `PerfisProfissionais`: `UserId` (PK e FK Restrict), `Profession`, `UpdatedAtUtc`. Separada da entidade de identidade, como a chave Pix.
- O nome novo vale na próxima sessão; a interface atualiza o nome mostrado na hora.
- Sem auditoria global, como a chave Pix.
- Fora da faixa responde 400. Corrida na primeira gravação responde 409 `PERFIL_CONCORRENTE`.
- Privacidade: o WhatsApp já sai na exportação pessoal (`profile.phoneNumber`). A profissão entra na exportação quando o pacote de privacidade incluir esta coleção, como a chave Pix.

## 2. Plano

Sem backend novo. A aba Pagamentos usa `GET /api/v2/particular/direitos` (estado, fim do ciclo pago e limite mensal) e conta os atendimentos do mês pela agenda particular, com a mesma regra do limite (mês do atendimento, sem cancelados).

## 3. Interface (mesma entrega, modo profissional)

Minha conta em 4 abas, com endereço próprio por aba (`#/conta?aba=perfil|horario|pagamentos|seguranca`). O selo do plano fica no topo em todas as abas. O aviso de chave Pix do Financeiro leva à aba Pagamentos. Com a flag desligada, a tela atual não muda.

## 4. Critérios de aceite

1. PostgreSQL real: perfil vazio por padrão; gravação de nome, WhatsApp e profissão; nome vazio ou acima de 150, WhatsApp fora de 10 a 13 dígitos e profissão acima de 60 respondem 400; vazio apaga WhatsApp e profissão; outro usuário não vê nem altera.
2. A migration é aditiva e o `Down` é recusado com profissão gravada.
3. A interface com a flag desligada não muda; as jornadas com mocks continuam passando.
