import assert from "node:assert/strict";
import test from "node:test";
import {
  parseRecurrenceCount,
  recurrenceDates,
} from "../src/features/agenda/recurrence.ts";

test("texto fracionário não vira quantidade inteira por perda de precisão", () => {
  for (const value of [
    "2.0000000000000001",
    "1.9999999999999999",
    "120.00000000000000001",
    "119.99999999999999999",
    "20000000000000001e-16",
    "12000000000000000001e-17",
  ]) {
    assert.ok(Number.isInteger(Number(value)), value);
    assert.ok(Number.isNaN(parseRecurrenceCount(value)), value);
    assert.deepEqual(
      recurrenceDates(
        "2027-01-31",
        parseRecurrenceCount(value),
        "weekly",
        [],
        "last",
      ),
      [],
      value,
    );
  }
});

test("texto inteiro decimal ou científico preserva a quantidade exata", () => {
  for (const [value, expected] of [
    ["2", 2],
    ["120", 120],
    ["2.0000000000000000", 2],
    ["120.00000000000000000", 120],
    ["0002.00", 2],
    ["2e0", 2],
    ["0.2e1", 2],
    [".2e1", 2],
    ["2000e-3", 2],
    ["2e0000000000000000000", 2],
    ["1.2e+2", 120],
    ["120e0", 120],
  ]) {
    assert.equal(parseRecurrenceCount(value), expected, value);
    assert.equal(
      recurrenceDates(
        "2027-01-31",
        parseRecurrenceCount(value),
        "weekly",
        [],
        "last",
      ).length,
      expected,
      value,
    );
  }
});

test("texto vazio, inválido, fracionário ou fora do intervalo não monta datas", () => {
  for (const value of [
    "",
    " ",
    ".",
    "e2",
    "2e",
    "NaN",
    "Infinity",
    "0x2",
    "-2",
    "0",
    "1",
    "121",
    "2.5",
    "120.5",
    "2e-1",
    "2e3",
    "2e999999999999999999",
    "2e-999999999999999999",
    "0e999999999999999999",
  ]) {
    assert.ok(Number.isNaN(parseRecurrenceCount(value)), value);
  }
});

test("quantidades inválidas não montam nem arredondam nenhuma variante", () => {
  for (const frequency of [
    "weekly",
    "weekdays",
    "twoWeeks",
    "fifteenDays",
    "monthly",
  ]) {
    for (const count of [0, 1, 1.5, 2.5, 119.5, 120.5, 121, NaN, Infinity]) {
      assert.deepEqual(
        recurrenceDates("2027-01-31", count, frequency, [0, 3], "last"),
        [],
        `${frequency}: ${count}`,
      );
    }
  }
});

test("as quantidades inteiras mínimas e máximas são preservadas", () => {
  for (const frequency of [
    "weekly",
    "weekdays",
    "twoWeeks",
    "fifteenDays",
    "monthly",
  ]) {
    for (const count of [2, 120]) {
      const dates = recurrenceDates(
        "2027-01-31",
        count,
        frequency,
        [0, 3],
        "last",
      );
      assert.equal(dates.length, count);
      assert.equal(new Set(dates).size, count);
      assert.deepEqual(dates, [...dates].sort());
    }
  }
});

test("série semanal mantém o dia da semana", () => {
  assert.deepEqual(recurrenceDates("2027-01-31", 3, "weekly", [], "last"), [
    "2027-01-31",
    "2027-02-07",
    "2027-02-14",
  ]);
});

test("vários dias por semana usam somente os dias escolhidos", () => {
  assert.deepEqual(
    recurrenceDates("2027-02-01", 4, "weekdays", [1, 4], "last"),
    ["2027-02-01", "2027-02-04", "2027-02-08", "2027-02-11"],
  );
  assert.deepEqual(
    recurrenceDates("2027-02-01", 3, "weekdays", [], "last"),
    [],
  );
});

test("duas semanas preservam o dia e quinze dias usam dias corridos", () => {
  assert.deepEqual(recurrenceDates("2027-02-01", 3, "twoWeeks", [], "last"), [
    "2027-02-01",
    "2027-02-15",
    "2027-03-01",
  ]);
  assert.deepEqual(
    recurrenceDates("2027-02-01", 3, "fifteenDays", [], "last"),
    ["2027-02-01", "2027-02-16", "2027-03-03"],
  );
});

test("último dia mensal volta ao dia escolhido no mês seguinte", () => {
  assert.deepEqual(recurrenceDates("2027-01-31", 3, "monthly", [], "last"), [
    "2027-01-31",
    "2027-02-28",
    "2027-03-31",
  ]);
  assert.deepEqual(recurrenceDates("2028-01-31", 3, "monthly", [], "last"), [
    "2028-01-31",
    "2028-02-29",
    "2028-03-31",
  ]);
});

test("pular o mês mantém a quantidade pedida e não muda o dia", () => {
  assert.deepEqual(recurrenceDates("2027-01-31", 4, "monthly", [], "skip"), [
    "2027-01-31",
    "2027-03-31",
    "2027-05-31",
    "2027-07-31",
  ]);
});
