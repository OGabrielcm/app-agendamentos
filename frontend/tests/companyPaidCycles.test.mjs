import assert from "node:assert/strict";
import test from "node:test";
import {
  annullable,
  durationDays,
  localToUtc,
  reasonValue,
  registrationPayload,
  utcToLocalInput,
  validCycleList,
  validEvidence,
} from "../src/features/admin/companyPaidCycles.ts";

const commandId = "00000000-0000-4000-8000-000000000901";
const companyId = "00000000-0000-4000-8000-000000000902";
const cycle = {
  id: "00000000-0000-4000-8000-000000000903",
  companyId,
  startsAtUtc: "2026-10-17T12:00:00.123456Z",
  endsAtUtc: "2026-11-16T12:00:00.123456Z",
  spaceLimit: 10,
  origin: "ApprovedPayment",
  recordedAtUtc: "2026-10-17T12:00:00.123456Z",
  annulment: null,
};

test("ciclo converte horário da agenda para UTC exato, inclusive fora de UTC", () => {
  assert.equal(
    localToUtc("2026-10-17T09:30", "America/Sao_Paulo"),
    "2026-10-17T12:30:00.000000Z",
  );
  assert.equal(
    localToUtc("2026-10-17T09:30", "Etc/UTC"),
    "2026-10-17T09:30:00.000000Z",
  );
  assert.equal(localToUtc("2026-10-17 09:30", "Etc/UTC"), null);
  assert.equal(
    utcToLocalInput("2026-10-17T12:30:00.000000Z", "America/Sao_Paulo"),
    "2026-10-17T09:30",
  );
});

test("ciclo aceita somente referências opacas e motivos aparados sem controle", () => {
  assert.ok(validEvidence("SINT-PAGO_1.2"));
  for (const value of [
    "",
    " SINT",
    "SINT 1",
    "a@b",
    "https://x",
    "-SINT",
    "x".repeat(151),
  ])
    assert.equal(validEvidence(value), false, value);
  assert.equal(
    reasonValue("  Período informado com erro  "),
    "Período informado com erro",
  );
  assert.equal(reasonValue("123456789"), null);
  assert.equal(reasonValue("Motivo com\nquebra"), null);
  assert.equal(reasonValue("x".repeat(501)), null);
  assert.equal(reasonValue("Motivo com\u2028separador"), null);
});

test("payload de registro exige duração de 1 a 366 dias e capacidade aprovada", () => {
  const start = "2026-10-17T12:00:00.123456Z";
  assert.deepEqual(
    registrationPayload(
      commandId,
      start,
      "2026-10-18T12:00:00.123456Z",
      10,
      "SINT-1",
    ),
    {
      commandId,
      startsAtUtc: start,
      endsAtUtc: "2026-10-18T12:00:00.123456Z",
      spaceLimit: 10,
      evidenceReference: "SINT-1",
    },
  );
  assert.equal(
    registrationPayload(
      commandId,
      start,
      "2026-10-18T12:00:00.123455Z",
      10,
      "SINT-1",
    ),
    null,
  );
  assert.equal(
    registrationPayload(
      commandId,
      start,
      "2026-10-18T11:59:00.000000Z",
      10,
      "SINT-1",
    ),
    null,
  );
  assert.equal(
    registrationPayload(
      commandId,
      start,
      "2027-10-18T12:00:00.123456Z",
      10,
      "SINT-1",
    )?.endsAtUtc,
    "2027-10-18T12:00:00.123456Z",
  );
  assert.equal(
    registrationPayload(
      commandId,
      start,
      "2027-10-18T12:00:00.123457Z",
      10,
      "SINT-1",
    ),
    null,
  );
  assert.equal(
    registrationPayload(
      commandId,
      start,
      "2026-10-20T12:00:00.000000Z",
      7,
      "SINT-1",
    ),
    null,
  );
  assert.equal(registrationPayload(commandId, start, null, 10, "SINT-1"), null);
  assert.equal(durationDays(start, "2026-10-18T12:00:00.123456Z"), 1);
});

test("lista confere empresa, ciclo vigente e anulação", () => {
  const list = {
    companyId,
    companyName: "Empresa sintética",
    evaluatedAtUtc: "2026-10-17T12:00:01.000000Z",
    activeCycleId: cycle.id,
    items: [cycle],
    hasMore: false,
  };
  assert.ok(validCycleList(list, companyId));
  assert.equal(
    validCycleList(list, "00000000-0000-4000-8000-000000000999"),
    false,
  );
  assert.equal(
    validCycleList({ ...list, activeCycleId: commandId }, companyId),
    false,
  );
  assert.ok(annullable(cycle));
  assert.equal(
    annullable({
      ...cycle,
      annulment: { annulledAtUtc: cycle.endsAtUtc, reason: "Motivo sintético" },
    }),
    false,
  );
  assert.equal(annullable({ ...cycle, origin: "SyntheticTest" }), false);
});
