import { test, expect } from "@playwright/test";
import { mockApi } from "./mockApi";

test("abre o cartão de senha, marca requisitos e cancela", async ({ page }) => {
  await mockApi(page);
  await page.goto("/#/conta?aba=seguranca");
  await expect(page.getByRole("heading", { name: "Senha" })).toBeVisible();
  await expect(page.getByLabel("Senha atual", { exact: true })).toHaveCount(0);
  await page.getByRole("button", { name: "Alterar senha" }).click();

  const fresh = page.getByLabel("Nova senha", { exact: true });
  await expect(fresh).toHaveAttribute("type", "password");
  await page.getByRole("button", { name: "Mostrar nova senha" }).click();
  await expect(fresh).toHaveAttribute("type", "text");
  await page.getByRole("button", { name: "Ocultar nova senha" }).click();
  await expect(fresh).toHaveAttribute("type", "password");

  const rules = page.getByRole("list", { name: "Requisitos da nova senha" });
  await expect(rules.locator("li.ok")).toHaveCount(0);
  await fresh.fill("abcdefghijk");
  await expect(rules.locator("li.ok")).toHaveCount(1);
  await fresh.fill("Abcdefghij1!");
  await expect(rules.locator("li.ok")).toHaveCount(5);
  await expect(
    page.getByText("todas as sessões são encerradas, inclusive esta"),
  ).toBeVisible();

  await page.getByRole("button", { name: "Cancelar" }).click();
  await expect(page.getByLabel("Senha atual", { exact: true })).toHaveCount(0);
});

test("não envia senha fora dos requisitos", async ({ page }) => {
  let sent = false;
  await mockApi(page, (route, url) =>
    url.pathname === "/api/acesso/senha"
      ? ((sent = true), route.fulfill({ status: 204 }))
      : undefined,
  );
  await page.goto("/#/conta?aba=seguranca");
  await page.getByRole("button", { name: "Alterar senha" }).click();
  await page.getByLabel("Senha atual", { exact: true }).fill("Antiga-senha-1");
  await page.getByLabel("Nova senha", { exact: true }).fill("curta");
  await page.getByLabel("Repita a nova senha", { exact: true }).fill("curta");
  await page.getByRole("button", { name: "Salvar nova senha" }).click();
  await expect(
    page.getByText("A nova senha ainda não cumpre todos os requisitos."),
  ).toBeVisible();
  expect(sent).toBe(false);
});
