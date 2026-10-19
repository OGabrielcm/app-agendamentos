import assert from "node:assert/strict";
import test from "node:test";
import { visibleCustomerDuplicates } from "../src/features/clientes/customerDuplicates.ts";

const ana = {
  id: "ana-particular",
  name: "Ana Exemplo",
  email: "ana@example.test",
  mobile: "85999990000",
  active: true,
};
const ready = (data) => ({ data, loading: false });

test("e-mail coincide com caixa e espaços diferentes, sem alterar o cadastro", () => {
  const original = structuredClone(ana);
  const matches = visibleCustomerDuplicates(ready([ana]), {
    email: "  ANA@EXAMPLE.TEST  ",
    mobile: "outro",
  });
  assert.deepEqual(matches, [
    { customer: ana, emailMatches: true, mobileMatches: false },
  ]);
  assert.deepEqual(ana, original);
});

test("celular usa trim exato, sem inferir país nem retirar pontuação", () => {
  assert.equal(
    visibleCustomerDuplicates(ready([ana]), {
      email: "",
      mobile: " 85999990000 ",
    })[0].mobileMatches,
    true,
  );
  for (const mobile of ["+5585999990000", "(85) 99999-0000", "8599999000"]) {
    assert.deepEqual(
      visibleCustomerDuplicates(ready([ana]), { email: "", mobile }),
      [],
    );
  }
});

test("contatos vazios e coincidência somente de nome não sugerem duplicidade", () => {
  const noContacts = { ...ana, email: "", mobile: "" };
  assert.deepEqual(
    visibleCustomerDuplicates(ready([ana, noContacts]), {
      email: "   ",
      mobile: " ",
    }),
    [],
  );
  assert.deepEqual(
    visibleCustomerDuplicates(ready([ana]), {
      name: ana.name,
      email: "outra@example.test",
      mobile: "outro",
    }),
    [],
  );
});

test("apresenta todos os candidatos visíveis e mantém cadastros inativos", () => {
  const inactive = {
    ...ana,
    id: "bia-particular",
    name: "Bia Exemplo",
    email: "bia@example.test",
    active: false,
  };
  const matches = visibleCustomerDuplicates(ready([ana, inactive, ana]), {
    email: ana.email,
    mobile: ana.mobile,
  });
  assert.deepEqual(matches, [
    { customer: ana, emailMatches: true, mobileMatches: true },
    { customer: inactive, emailMatches: false, mobileMatches: true },
  ]);
});

test("normaliza espaços dos dois lados do contato já cadastrado", () => {
  const stored = {
    ...ana,
    email: "  ANA@EXAMPLE.TEST ",
    mobile: " 85999990000 ",
  };
  assert.deepEqual(visibleCustomerDuplicates(ready([stored]), ana), [
    { customer: stored, emailMatches: true, mobileMatches: true },
  ]);
});

test("troca de contexto retira sugestões durante carga e usa só a lista atual", () => {
  const contact = { email: ana.email, mobile: "" };
  assert.equal(visibleCustomerDuplicates(ready([ana]), contact).length, 1);
  assert.deepEqual(
    visibleCustomerDuplicates({ data: [ana], loading: true }, contact),
    [],
  );
  assert.deepEqual(visibleCustomerDuplicates(ready([]), contact), []);
  const companyCustomer = { ...ana, id: "ana-empresa" };
  assert.deepEqual(
    visibleCustomerDuplicates(ready([companyCustomer]), contact).map(
      ({ customer }) => customer.id,
    ),
    ["ana-empresa"],
  );
});

test("erro ou consulta sem dados descarta sugestões antigas e permite recuperação", () => {
  const contact = { email: ana.email, mobile: ana.mobile };
  assert.deepEqual(
    visibleCustomerDuplicates(
      { data: [ana], loading: false, error: "Sem permissão" },
      contact,
    ),
    [],
  );
  assert.deepEqual(visibleCustomerDuplicates({ loading: false }, contact), []);
  assert.equal(visibleCustomerDuplicates(ready([ana]), contact).length, 1);
});

test("alterar contatos remove imediatamente candidatos que deixaram de coincidir", () => {
  const query = ready([ana]);
  assert.equal(visibleCustomerDuplicates(query, ana).length, 1);
  assert.deepEqual(
    visibleCustomerDuplicates(query, {
      email: "outra@example.test",
      mobile: "outro",
    }),
    [],
  );
});
