import { test, expect } from "@playwright/test";
import { mockApi } from "./mockApi";

test("resume o horário dia a dia com intervalos", async ({ page }) => {
  await mockApi(page);
  await page.goto("/#/conta?aba=horario");
  const rows = page.locator(".acc-hours > div");
  await expect(rows).toHaveCount(7);
  await expect(rows.nth(0)).toHaveText(/Segunda\s*09:00 – 19:00/);
  await expect(rows.nth(1)).toHaveText(/Terça\s*08:00 – 12:00 · 13:00 – 18:00/);
  await expect(rows.nth(2)).toHaveText(/Quarta\s*Fechado/);
  await expect(rows.nth(5)).toHaveText(/Sábado\s*09:00 – 13:00/);
  await expect(rows.nth(6)).toHaveText(/Domingo\s*Fechado/);
});

test("leva da conta ao bloqueio de horário na agenda", async ({ page }) => {
  await mockApi(page);
  await page.goto("/#/conta?aba=horario");
  await page.getByRole("link", { name: "Bloquear data específica" }).click();
  await expect(
    page.getByRole("dialog", { name: "Bloquear horário" }),
  ).toBeVisible();
  await expect(page).toHaveURL(/#\/agenda$/);
});

test("não deixa salvar fim antes do início nem intervalos sobrepostos", async ({
  page,
}) => {
  let saved = false;
  await mockApi(page, (route, url) =>
    url.pathname === "/api/v2/particular/horario-atendimento" &&
    route.request().method() === "PUT"
      ? ((saved = true), route.fulfill({ status: 204 }))
      : undefined,
  );
  await page.goto("/#/conta?aba=horario");
  await page.getByRole("button", { name: "Editar" }).click();
  const monday = page.getByRole("group", { name: "Segunda" });
  await monday.getByLabel("Fim").selectOption("08:00");
  await page.getByRole("button", { name: "Salvar horário" }).click();
  await expect(
    page.getByText("Segunda: o fim precisa ser depois do início."),
  ).toBeVisible();

  const tuesday = page.getByRole("group", { name: "Terça" });
  await monday.getByLabel("Fim").selectOption("19:00");
  await tuesday.getByLabel("Volta").selectOption("11:00");
  await page.getByRole("button", { name: "Salvar horário" }).click();
  await expect(
    page.getByText(
      "Terça: o segundo intervalo precisa começar depois do fim do primeiro.",
    ),
  ).toBeVisible();
  expect(saved).toBe(false);
});
