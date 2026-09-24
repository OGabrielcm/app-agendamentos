import { test, expect } from "@playwright/test";
import fs from "node:fs";
import path from "node:path";

const env = JSON.parse(
  fs.readFileSync(
    process.env.QA_ENV_FILE || path.resolve("../work/ui-qa/environment.json"),
    "utf8",
  ),
);

test("menu e saída continuam acessíveis em notebook com pouca altura", async ({
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  await page.goto(env.uiUrl);
  await page
    .getByLabel("E-mail", { exact: true })
    .fill(env.accounts.staff.email);
  await page
    .getByLabel("Senha", { exact: true })
    .fill(env.accounts.staff.password);
  await page.getByRole("button", { name: "Entrar na agenda" }).click();
  await expect(
    page.getByRole("heading", { name: "Agenda do dia" }),
  ).toBeVisible();
  await page.getByRole("link", { name: "Calendário v2", exact: true }).click();
  await expect(page).toHaveURL(/#\/agenda-v2$/);
  const logout = page.getByRole("button", { name: "Sair", exact: true });
  await logout.scrollIntoViewIfNeeded();
  await expect(logout).toBeInViewport();
  await logout.click();
  await expect(
    page.getByRole("button", { name: "Entrar na agenda" }),
  ).toBeVisible();
});
