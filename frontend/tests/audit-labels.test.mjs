import assert from "node:assert/strict";
import test from "node:test";
import { auditActionLabel } from "../src/auditLabels.ts";

test("rotula a unificação de cadastros de clientes na auditoria", () => {
  assert.equal(
    auditActionLabel("ClienteSemelhante.Unificado"),
    "Cadastros de clientes unificados",
  );
});
