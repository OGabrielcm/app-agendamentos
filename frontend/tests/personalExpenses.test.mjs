import assert from "node:assert/strict";
import test from "node:test";
import {
  expenseCommandHash,
  expensePayload,
  readPendingExpenseCommand,
  sameCreatedExpense,
  validPersonalExpense,
} from "../src/features/financeiro/personalExpenses.ts";

const commandId = "00000000-0000-4000-8000-000000000801";
const form = {
  amount: "123,45",
  occurrenceDate: "2026-10-10",
  category: "  Alimentação ",
  description: "Mercado do mês ",
};

test("despesa converte BRL em centavos inteiros e envia textos aparados", () => {
  assert.deepEqual(expensePayload(form, commandId), {
    commandId,
    amountCents: 12345,
    occurrenceDate: "2026-10-10",
    category: "Alimentação",
    description: "Mercado do mês",
  });
  assert.equal(
    expensePayload({ ...form, amount: "9999999999.99" }, commandId)
      ?.amountCents,
    999_999_999_999,
  );
  for (const change of [
    { amount: "0" },
    { amount: "0,00" },
    { amount: "1,001" },
    { amount: "-1" },
    { amount: "10000000000,00" },
    { occurrenceDate: "2026-02-30" },
    { occurrenceDate: "1999-12-31" },
    { occurrenceDate: "2100-01-01" },
    { occurrenceDate: "" },
    { category: "   " },
    { category: "a".repeat(61) },
    { category: "Ali\u0007mento" },
    { description: "linha\nquebrada" },
    { description: "d".repeat(501) },
  ])
    assert.equal(expensePayload({ ...form, ...change }, commandId), null);
});

test("registro pendente guarda somente identificadores, tipo e hash opaco", async () => {
  const payload = expensePayload(form, commandId);
  const hash = await expenseCommandHash("Create", null, payload);
  assert.match(hash, /^[0-9a-f]{64}$/);
  assert.equal(hash, await expenseCommandHash("Create", null, { ...payload }));
  assert.notEqual(
    hash,
    await expenseCommandHash("Create", null, { ...payload, amountCents: 1 }),
  );
  assert.notEqual(
    await expenseCommandHash("MarkPaid", commandId, { commandId }),
    await expenseCommandHash("MarkPaid", payload.commandId.replace("1", "2"), {
      commandId,
    }),
  );
  const saved = {
    commandId,
    kind: "Create",
    expenseId: null,
    payloadHash: hash,
  };
  assert.deepEqual(readPendingExpenseCommand(JSON.stringify(saved)), saved);
  assert.equal(readPendingExpenseCommand(null), null);
  for (const invalid of [
    { ...saved, category: "Alimentação" },
    { ...saved, kind: "MarkPaid" },
    { ...saved, kind: "Delete" },
    { ...saved, payloadHash: "abc" },
    { ...saved, commandId: "not-a-uuid" },
  ])
    assert.throws(() => readPendingExpenseCommand(JSON.stringify(invalid)));
});

test("despesa recebida precisa de estado coerente com o pagamento", () => {
  const expense = {
    id: "00000000-0000-4000-8000-000000000802",
    amountCents: 12345,
    currency: "BRL",
    occurrenceDate: "2026-10-10",
    category: "Alimentação",
    description: "Mercado do mês",
    status: "Planned",
    createdAtUtc: "2026-10-15T12:00:00.123456Z",
    paidAtUtc: null,
  };
  assert.equal(validPersonalExpense(expense), true);
  assert.equal(
    validPersonalExpense({
      ...expense,
      status: "Paid",
      paidAtUtc: "2026-10-15T13:00:00Z",
    }),
    true,
  );
  assert.equal(validPersonalExpense({ ...expense, status: "Paid" }), false);
  assert.equal(validPersonalExpense({ ...expense, currency: "USD" }), false);
  assert.equal(validPersonalExpense({ ...expense, amountCents: 0 }), false);
  assert.equal(
    sameCreatedExpense(expense, expensePayload(form, commandId)),
    true,
  );
  assert.equal(
    sameCreatedExpense(
      { ...expense, description: "Outro" },
      expensePayload(form, commandId),
    ),
    false,
  );
});
