import assert from "node:assert/strict";
import test from "node:test";
import { duration, whatsappLink } from "../src/features/agenda/agendaModel.ts";
import { centsInput, centsLabel, plural, reais } from "../src/shared/format.ts";
import { clock, instantLabel, shortDay } from "../src/shared/time.ts";

const NBSP = " ";

test("reais com NBSP após o símbolo", () => {
  const cases = [
    [0, `R$${NBSP}0,00`],
    [-1.5, `-R$${NBSP}1,50`],
    [1, `R$${NBSP}1,00`],
    [35.9, `R$${NBSP}35,90`],
    [0.005, `R$${NBSP}0,01`],
    [1234.5, `R$${NBSP}1.234,50`],
    [1234567.891, `R$${NBSP}1.234.567,89`],
    [1e9, `R$${NBSP}1.000.000.000,00`],
  ];
  for (const [value, expected] of cases) assert.equal(reais(value), expected);
  assert.ok(reais(1).includes(NBSP));
});

test("centavos viram reais com o mesmo formato", () => {
  const cases = [
    [0, `R$${NBSP}0,00`],
    [-150, `-R$${NBSP}1,50`],
    [1, `R$${NBSP}0,01`],
    [99, `R$${NBSP}0,99`],
    [100, `R$${NBSP}1,00`],
    [123456, `R$${NBSP}1.234,56`],
    [123456789012, `R$${NBSP}1.234.567.890,12`],
  ];
  for (const [cents, expected] of cases)
    assert.equal(centsLabel(cents), expected);
});

test("HH:MM a partir de HH:MM:SS", () => {
  assert.equal(clock("09:30:00"), "09:30");
  assert.equal(clock("23:59:59"), "23:59");
  assert.equal(clock("00:00"), "00:00");
  assert.equal(clock("9:30"), "9:30");
  assert.equal(clock(""), "");
});

test("data e hora curtas no fuso informado", () => {
  assert.equal(
    instantLabel("2026-03-05T15:04:00Z", "America/Fortaleza"),
    "05/03/2026, 12:04",
  );
  assert.equal(
    instantLabel("2026-03-05T15:04:00Z", "UTC"),
    "05/03/2026, 15:04",
  );
  assert.equal(
    instantLabel("2026-01-01T02:30:00Z", "America/Sao_Paulo"),
    "31/12/2025, 23:30",
  );
  assert.equal(
    instantLabel("2026-07-15T00:00:00Z", "Asia/Tokyo"),
    "15/07/2026, 09:00",
  );
});

test("plural escolhe singular apenas para 1", () => {
  assert.equal(plural(0, "falta", "faltas"), "0 faltas");
  assert.equal(plural(1, "falta", "faltas"), "1 falta");
  assert.equal(plural(2, "falta", "faltas"), "2 faltas");
  assert.equal(plural(-1, "dia", "dias"), "-1 dias");
});

test("duração em minutos e horas", () => {
  const cases = [
    [0, "0 min"],
    [15, "15 min"],
    [45, "45 min"],
    [60, "1h"],
    [90, "1h 30min"],
    [120, "2h"],
    [135, "2h 15min"],
  ];
  for (const [minutes, expected] of cases)
    assert.equal(duration(minutes), expected);
});

test("link de WhatsApp acrescenta 55 só a 10 ou 11 dígitos", () => {
  assert.equal(
    whatsappLink("(85) 99999-0000", "Olá"),
    "https://wa.me/5585999990000?text=Ol%C3%A1",
  );
  assert.equal(
    whatsappLink("8533330000", "x"),
    "https://wa.me/558533330000?text=x",
  );
  assert.equal(
    whatsappLink("5585999990000", "x"),
    "https://wa.me/5585999990000?text=x",
  );
  assert.equal(
    whatsappLink("123", "a&b=c d?"),
    "https://wa.me/123?text=a%26b%3Dc%20d%3F",
  );
  assert.equal(whatsappLink("85999990000", ""), "https://wa.me/5585999990000");
  assert.equal(whatsappLink("85999990000"), "https://wa.me/5585999990000");
});

test("centsInput formata em pt-BR e vazio para zero", () => {
  assert.equal(centsInput(0), "");
  assert.equal(centsInput(1), "0,01");
  assert.equal(centsInput(150), "1,50");
  assert.equal(centsInput(123456), "1.234,56");
});

test("shortDay abrevia sem pontos", () => {
  assert.equal(shortDay("2026-11-30"), "seg, 30 de nov");
  assert.equal(shortDay("2026-09-05"), "sáb, 5 de set");
});
