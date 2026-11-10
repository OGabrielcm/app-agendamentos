import { test, expect } from "@playwright/test";
import { mockApi, respond } from "./mockApi";

test("visitante sem sessão vê a landing na raiz e entra pelo login", async ({
  page,
}) => {
  await mockApi(page, (route, url) =>
    url.pathname === "/api/auth/session"
      ? respond(route, { codigo: "NAO_AUTENTICADO" }, 401)
      : url.pathname === "/api/acesso/recursos"
        ? respond(route, { cadastro: true, recuperacaoSenha: true })
        : undefined,
  );
  await page.goto("/");
  await expect(
    page.getByRole("heading", {
      name: "Sua agenda, seus clientes e seu financeiro no mesmo lugar.",
    }),
  ).toBeVisible();
  await page.getByRole("link", { name: "Entrar" }).first().click();
  await expect(page).toHaveURL(/#\/login$/);
  await expect(
    page.getByRole("button", { name: "Entrar na agenda" }),
  ).toBeVisible();
  await expect(page.getByRole("link", { name: "Criar conta" })).toBeVisible();
});

test("com sessão, a raiz abre a agenda e não a landing", async ({ page }) => {
  await mockApi(page);
  await page.goto("/");
  await expect(page.getByRole("heading", { name: "Agenda" })).toBeVisible();
  await expect(
    page.getByRole("heading", {
      name: "Sua agenda, seus clientes e seu financeiro no mesmo lugar.",
    }),
  ).toHaveCount(0);
});
