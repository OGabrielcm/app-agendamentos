import { test, expect } from "@playwright/test";
import type { Page } from "@playwright/test";
import { mockApi, respond } from "./mockApi";
import type { Handler } from "./mockApi";

const session = {
  accessToken: "synthetic-login-url-session",
  expiresAt: new Date(Date.now() + 3600000).toISOString(),
  usuario: {
    id: "00000000-0000-0000-0000-000000000002",
    nome: "Bia Profissional",
  },
};

const handler: Handler = (route, url) => {
  if (url.pathname === "/api/auth/session")
    return respond(route, { codigo: "NAO_AUTENTICADO" }, 401);
  if (url.pathname === "/api/auth/login") return respond(route, session);
  return undefined;
};

async function login(page: Page) {
  await page.getByLabel("E-mail").fill("bia@synthetic.invalid");
  await page.getByLabel("Senha").fill("Senha-Secreta-1!");
  await page.getByRole("button", { name: "Entrar na agenda" }).click();
}

function navLink(page: Page, name: string) {
  return page
    .getByRole("navigation", { name: "Navegação principal" })
    .getByRole("link", { name });
}

test("login feito em #/login troca a URL para a agenda sem nova entrada no histórico", async ({
  page,
}) => {
  await mockApi(page, handler);
  await page.goto("/#/login");
  const before = await page.evaluate(() => window.history.length);
  await login(page);

  await expect(navLink(page, "Agenda")).toHaveAttribute("aria-current", "page");
  await expect(page).toHaveURL(/#\/agenda$/);
  expect(await page.evaluate(() => window.history.length)).toBe(before);
});

test("login após sessão ausente em #/financeiro mantém a rota", async ({
  page,
}) => {
  await mockApi(page, handler);
  await page.goto("/#/financeiro");
  await login(page);

  await expect(navLink(page, "Financeiro")).toHaveAttribute(
    "aria-current",
    "page",
  );
  await expect(page).toHaveURL(/#\/financeiro$/);
});

test("sessão restaurada em #/login troca a URL para a agenda", async ({
  page,
}) => {
  await mockApi(page);
  await page.goto("/#/login");

  await expect(navLink(page, "Agenda")).toHaveAttribute("aria-current", "page");
  await expect(page).toHaveURL(/#\/agenda$/);
});
