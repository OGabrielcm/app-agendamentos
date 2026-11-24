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

test("landing mostra como funciona, prints reais, planos e perguntas frequentes", async ({
  page,
}) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await mockApi(page, (route, url) =>
    url.pathname === "/api/auth/session"
      ? respond(route, { codigo: "NAO_AUTENTICADO" }, 401)
      : undefined,
  );
  await page.goto("/");
  await expect(
    page.getByRole("link", { name: "Começar grátis" }).first(),
  ).toHaveAttribute("href", "#/cadastro");
  await page.getByRole("button", { name: "Ver como funciona" }).click();
  await expect(
    page.getByRole("heading", {
      name: "Do primeiro horário ao fechamento do mês",
    }),
  ).toBeInViewport();
  for (const alt of [/Tela da agenda/, /Tela do financeiro/]) {
    const image = page.getByRole("img", { name: alt });
    await image.scrollIntoViewIfNeeded();
    await expect
      .poll(() => image.evaluate((node: HTMLImageElement) => node.naturalWidth))
      .toBeGreaterThan(0);
  }
  await expect(
    page.getByRole("table", { name: "O que cada plano inclui" }),
  ).toBeVisible();
  await page.getByText("As mensagens de WhatsApp saem sozinhas?").click();
  await expect(
    page.getByText(/você envia pelo seu próprio WhatsApp/),
  ).toBeVisible();
  expect(
    await page.evaluate(() => document.documentElement.scrollWidth),
  ).toBeLessThanOrEqual(390);
});
