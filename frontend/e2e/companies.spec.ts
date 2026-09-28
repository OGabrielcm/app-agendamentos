import { test, expect } from "@playwright/test";
import fs from "node:fs";
import path from "node:path";

const env = JSON.parse(
  fs.readFileSync(
    process.env.QA_ENV_FILE || path.resolve("../work/ui-qa/environment.json"),
    "utf8",
  ),
);

test("empresa em rascunho e espaço aparecem apenas na configuração", async ({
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
  await expect(
    page.getByRole("heading", { name: "Calendário de atendimentos" }),
  ).toBeVisible();

  await page.getByRole("link", { name: "Empresas", exact: true }).click();
  await expect(
    page.getByRole("heading", { name: "Empresas", exact: true }),
  ).toBeVisible();
  const name = `Empresa QA ${Date.now()}`;
  await page.getByLabel("Nova empresa").fill(name);
  await page.getByRole("button", { name: "Criar rascunho" }).click();
  await expect(page.getByRole("heading", { name })).toBeVisible();
  await expect(page.getByText("Rascunho sem assinatura ativa")).toBeVisible();

  await page.getByLabel("Novo espaço").fill("Cadeira 1");
  await page.getByRole("button", { name: "Adicionar espaço" }).click();
  await expect(
    page.getByRole("listitem").filter({ hasText: "Cadeira 1" }),
  ).toBeVisible();
  await expect(page.getByText("1 de 5 espaços ativos")).toBeVisible();
});
