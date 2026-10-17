import assert from "node:assert/strict";
import test from "node:test";
import {
  emptyMonetaryTermsForm,
  formatBrlCents,
  formatCommissionPercent,
  parseBrlCents,
  parseCommissionPercent,
  readMonetaryTermsForm,
} from "../src/features/financeiro/financialTerms.ts";

test("BRL captura centavos exatos sem arredondar a entrada", () => {
  for (const [value, cents] of [
    ["0", 0],
    ["0,01", 1],
    ["1.10", 110],
    ["123,45", 12345],
    ["9999999999.99", 999999999999],
  ]) {
    assert.equal(parseBrlCents(value), cents);
  }
  for (const value of [
    "",
    " ",
    "-0.01",
    "1.005",
    "1,001",
    "1e3",
    "1.234,56",
    "Infinity",
    "10000000000.00",
  ]) {
    assert.equal(parseBrlCents(value), null);
  }
});

test("comissão conserva as quatro casas no JSON e rejeita precisão excedente", () => {
  for (const [value, percent] of [
    ["0", 0],
    ["0,0001", 0.0001],
    ["12,3456", 12.3456],
    ["100,0000", 100],
  ]) {
    assert.equal(parseCommissionPercent(value), percent);
    assert.equal(
      JSON.stringify({ percent: parseCommissionPercent(value) }),
      JSON.stringify({ percent }),
    );
  }
  for (const value of [
    "",
    "-1",
    "100.0001",
    "12.34567",
    "0.00001",
    "1e2",
    "12,34.56",
  ]) {
    assert.equal(parseCommissionPercent(value), null);
  }
});

test("proposta precisa de ao menos um par completo e da periodicidade do acerto", () => {
  const empty = emptyMonetaryTermsForm();
  assert.equal(readMonetaryTermsForm(empty), null);
  assert.equal(
    readMonetaryTermsForm({
      ...empty,
      included: true,
      settlementPeriod: "Monthly",
    }),
    null,
  );
  assert.equal(
    readMonetaryTermsForm({
      ...empty,
      rentIncluded: true,
      rentAmount: "10",
      settlementPeriod: "Monthly",
    }),
    null,
  );
  assert.equal(
    readMonetaryTermsForm({
      ...empty,
      commissionIncluded: true,
      commissionPercent: "1",
      settlementPeriod: "Monthly",
    }),
    null,
  );
  assert.equal(
    readMonetaryTermsForm({
      ...empty,
      rentIncluded: true,
      rentAmount: "10",
      rentPeriod: "Weekly",
    }),
    null,
  );
});

test("zero explícito aceito é diferente de aluguel ou comissão não informado", () => {
  const rentOnly = readMonetaryTermsForm({
    ...emptyMonetaryTermsForm(),
    included: true,
    rentIncluded: true,
    rentAmount: "0,00",
    rentPeriod: "Monthly",
    settlementPeriod: "Weekly",
  });
  assert.deepEqual(rentOnly, {
    rentCents: 0,
    rentPeriod: "Monthly",
    commissionPercent: null,
    commissionBasis: null,
    settlementPeriod: "Weekly",
  });
  const commissionOnly = readMonetaryTermsForm({
    ...emptyMonetaryTermsForm(),
    included: true,
    commissionIncluded: true,
    commissionPercent: "0",
    commissionBasis: "Received",
    settlementPeriod: "Fortnightly",
  });
  assert.deepEqual(commissionOnly, {
    rentCents: null,
    rentPeriod: null,
    commissionPercent: 0,
    commissionBasis: "Received",
    settlementPeriod: "Fortnightly",
  });
});

test("conjunto completo mantém aluguel e comissão não zero no payload JSON", () => {
  for (const [rentAmount, commissionPercent, rentCents, percent] of [
    ["00000000000123,45", "000012,3456", 12345, 12.3456],
    ["9999999999,99", "100,0000", 999999999999, 100],
  ]) {
    const monetaryTerms = readMonetaryTermsForm({
      ...emptyMonetaryTermsForm(),
      included: true,
      rentIncluded: true,
      rentAmount,
      rentPeriod: "Monthly",
      commissionIncluded: true,
      commissionPercent,
      commissionBasis: "Concluded",
      settlementPeriod: "Fortnightly",
    });
    assert.deepEqual(JSON.parse(JSON.stringify({ monetaryTerms })), {
      monetaryTerms: {
        rentCents,
        rentPeriod: "Monthly",
        commissionPercent: percent,
        commissionBasis: "Concluded",
        settlementPeriod: "Fortnightly",
      },
    });
  }
});

test("precisão ou limite excedente em qualquer par bloqueia o conjunto completo", () => {
  for (const [rentAmount, commissionPercent] of [
    ["0000000000001,239", "12,3456"],
    ["123,45", "00000,12345"],
    ["10000000000,00", "12,3456"],
    ["123,45", "100,0001"],
  ]) {
    assert.equal(
      readMonetaryTermsForm({
        ...emptyMonetaryTermsForm(),
        included: true,
        rentIncluded: true,
        rentAmount,
        rentPeriod: "Monthly",
        commissionIncluded: true,
        commissionPercent,
        commissionBasis: "Concluded",
        settlementPeriod: "Fortnightly",
      }),
      null,
    );
  }
});

test("resumo exibe o valor e o percentual exatos revisados no aceite", () => {
  assert.equal(formatBrlCents(12345), "R$ 123,45");
  assert.equal(formatBrlCents(999999999999), "R$ 9.999.999.999,99");
  assert.equal(formatBrlCents(1), "R$ 0,01");
  assert.equal(formatCommissionPercent(12.3456), "12,3456%");
  assert.equal(formatCommissionPercent(0.0001), "0,0001%");
});
