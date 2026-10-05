import assert from "node:assert/strict";
import test from "node:test";
import { recurrenceDates } from "../src/recurrence.ts";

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
