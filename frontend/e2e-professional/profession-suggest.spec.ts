import { test, expect } from "@playwright/test";
import { mockApi } from "./mockApi";

test("sugere profissões no campo e aceita texto livre", async ({ page }) => {
  await mockApi(page);
  await page.goto("/#/conta");
  const field = page.getByLabel("O que você faz");
  await expect(field).toHaveValue("Esteticista");
  await expect(field).toHaveAttribute("list", "acc-professions");
  await expect(page.locator("#acc-professions option")).toHaveCount(14);
  await expect(page.locator(".acc-suggestions")).toHaveCount(0);
  await field.fill("Tatuadora");
  await page.getByRole("button", { name: "Salvar perfil" }).click();
  await expect(page.getByRole("dialog")).toContainText("Tatuadora");
});
