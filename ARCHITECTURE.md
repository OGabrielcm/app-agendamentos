# ARCHITECTURE.md — Como o sistema É hoje

**Snapshot em:** 2026-08-29 — **nenhuma linha de código foi escrita ainda.** Este arquivo descreve o que o código FAZ; até a Etapa 1 do RoadMap ser concluída, ele fica como placeholder apontando para a arquitetura PRETENDIDA (definida no SDD.md).

**Convenção:** divergências entre este arquivo e SDD.md são reconciliadas no próprio SDD (que reflete intenção); toda mudança estrutural real atualiza este arquivo junto com o ADR.md.

---

## 1. Visão física pretendida (SDD §2, ainda não implementada)

```
+---------------------------------------------------------------+
|                          Vercel                                |
|          Frontend (framework a decidir - Etapa 8)              |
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

*(Preencher a partir da Etapa 0/1 — hoje não há `.csproj` para inspecionar.)*

## 3. Quando atualizar este arquivo

A cada etapa do RoadMap que gerar código de verdade, reconciliar esta seção com o estado real: dependências instaladas, endpoints implementados, migrations aplicadas. Não descrever intenção aqui — isso é papel do SDD.md.
