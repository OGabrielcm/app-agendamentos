# ARCHITECTURE.md — Como o sistema É hoje

**Snapshot em:** 2026-09-08 — base executável da fase 2. API ASP.NET Core com health checks, DbContext/Identity e schema inicial; ainda sem operações de negócio. A visão de hospedagem abaixo continua pretendida, não publicada.

**Convenção:** divergências entre este arquivo e SDD.md são reconciliadas no próprio SDD (que reflete intenção); toda mudança estrutural real atualiza este arquivo junto com o ADR.md.

---

## 1. Visão física pretendida (SDD §2, ainda não implementada)

```
+---------------------------------------------------------------+
|                          Vercel                                |
|          Frontend (framework a decidir - fase 5)                |
+---------------------------------------------------------------+
                          |
                          |  HTTPS + JWT (Authorization: Bearer)
                          v
+---------------------------------------------------------------+
|                          Railway                                |
|   ASP.NET Core Web API . Controller -> Service -> Repository   |
|   EF Core (Npgsql) . ASP.NET Core Identity (JWT)                |
+---------------------------------------------------------------+
                          |
                          |  EF Core (LINQ + SQL bruto na constraint)
                          v
+---------------------------------------------------------------+
|                    PostgreSQL (Railway)                         |
|   Extensao btree_gist . EXCLUDE USING gist (SDD §6)             |
+---------------------------------------------------------------+
```

## 2. Stack real

- Solution Agendamentos.slnx: uma Web API, testes unitários e testes de integração.
- SDK 10.0.400 em global.json; EF Core/Identity 10.0.11, provider Npgsql 10.0.3; versões transitivas em packages.lock.json.
- PostgreSQL 18.6 no Compose e Testcontainers 4.15.0. btree_gist instalado de forma idempotente pelo init local e migration via provider.
- Schema InitialCreate: entidades do SDD, Identity, FKs restritivas de domínio, CHECKs e janela única. Status persistido como texto; preço numeric(12,2). Exclusões de overlap ainda ausentes, conforme fase 4.
- Program configura DbContext, valida fuso obrigatório e expõe somente /health/live e /health/ready. Não migra banco ao iniciar e não expõe Controllers de negócio.
- CI localmente reproduzível em GitHub Actions, sem deploy. Hospedagem externa não configurada por esta entrega.

## 3. Quando atualizar este arquivo

A cada etapa do RoadMap que gerar código de verdade, reconciliar esta seção com o estado real: dependências instaladas, endpoints implementados, migrations aplicadas. Não descrever intenção aqui — isso é papel do SDD.md.
