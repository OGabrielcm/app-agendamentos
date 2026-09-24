import { test, expect } from "@playwright/test";
import fs from "node:fs";
import path from "node:path";

const env = JSON.parse(
  fs.readFileSync(
    process.env.QA_ENV_FILE || path.resolve("../work/ui-qa/environment.json"),
    "utf8",
  ),
);

test("cliente particular fica separado do rascunho empresarial", async ({
  page,
}) => {
  await page.goto(env.uiUrl);
  await page
    .getByLabel("E-mail", { exact: true })
    .fill(env.accounts.staff.email);
  await page
    .getByLabel("Senha", { exact: true })
    .fill(env.accounts.staff.password);
  await page.getByRole("button", { name: "Entrar na agenda" }).click();

  await page.getByRole("link", { name: "Atuação v2" }).click();
  await expect(page.getByRole("heading", { name: "Atuação v2" })).toBeVisible();
  const customerName = `Cliente particular ${Date.now()}`;
  await page.getByLabel("Nome do cliente").fill(customerName);
  await page.getByLabel("E-mail do cliente").fill("particular@example.test");
  await page.getByLabel("Celular do cliente").fill("85999999999");
  await page.getByRole("button", { name: "Cadastrar cliente" }).click();
  await expect(
    page.getByRole("listitem").filter({ hasText: customerName }),
  ).toBeVisible();
  const serviceName = `Serviço particular ${Date.now()}`;
  await page.getByLabel("Nome do serviço").fill(serviceName);
  await page.getByLabel("Duração em minutos").fill("40");
  await page.getByLabel("Preço em reais").fill("55");
  await page.getByRole("button", { name: "Cadastrar serviço" }).click();
  await expect(
    page.getByRole("listitem").filter({ hasText: serviceName }),
  ).toBeVisible();

  await page.getByRole("link", { name: "Empresas", exact: true }).click();
  const companyName = `Empresa contexto ${Date.now()}`;
  await page.getByLabel("Nova empresa").fill(companyName);
  await page.getByRole("button", { name: "Criar rascunho" }).click();
  await expect(page.getByRole("heading", { name: companyName })).toBeVisible();

  await page.getByRole("link", { name: "Atuação v2" }).click();
  await page
    .getByRole("combobox", { name: "Atuação", exact: true })
    .selectOption({ label: companyName });
  await expect(
    page.getByText("Nenhum cliente cadastrado neste contexto."),
  ).toBeVisible();
  await expect(
    page.getByText("Nenhum serviço cadastrado neste contexto."),
  ).toBeVisible();
  await expect(page.getByText("Esta empresa está em rascunho.")).toBeVisible();
  await expect(
    page.getByRole("button", { name: "Cadastrar cliente" }),
  ).toHaveCount(0);
  await expect(
    page.getByRole("button", { name: "Cadastrar serviço" }),
  ).toHaveCount(0);
  await page
    .getByRole("combobox", { name: "Atuação", exact: true })
    .selectOption("personal");
  await expect(
    page.getByRole("listitem").filter({ hasText: customerName }),
  ).toBeVisible();
  await expect(
    page.getByRole("listitem").filter({ hasText: serviceName }),
  ).toBeVisible();
});

test("calendário v2 abre sem depender da agenda legada", async ({ page }) => {
  await page.route("**/api/agendamentos?**", (route) =>
    route.fulfill({ status: 403, body: "{}" }),
  );
  await page.goto(`${env.uiUrl}/#/agenda-v2`);
  await page
    .getByLabel("E-mail", { exact: true })
    .fill(env.accounts.staff.email);
  await page
    .getByLabel("Senha", { exact: true })
    .fill(env.accounts.staff.password);
  await page.getByRole("button", { name: "Entrar na agenda" }).click();
  await expect(
    page.getByRole("heading", { name: "Calendário de atendimentos" }),
  ).toBeVisible();
  await expect(
    page.getByRole("combobox", { name: "Agenda", exact: true }),
  ).toHaveValue("mine");
});
