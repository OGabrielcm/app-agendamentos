import { test, expect } from "@playwright/test";

test("cadastro pendente não parece ativo nem permite gerar link", async ({
  page,
}) => {
  const generatedLinks: string[] = [];
  await page.route("**/api/**", async (route) => {
    const request = route.request();
    const path = new URL(request.url()).pathname;
    if (path === "/api/auth/session")
      return route.fulfill({
        status: 401,
        contentType: "application/json",
        body: JSON.stringify({ codigo: "NAO_AUTENTICADO" }),
      });
    if (path === "/api/auth/login")
      return route.fulfill({
        status: 200,
        contentType: "application/json",
        body: JSON.stringify({
          accessToken: "synthetic-session-token",
          expiresAt: "2099-01-01T00:00:00.000Z",
          usuario: {
            id: "synthetic-admin",
            nome: "Admin sintético",
            gerenciaContas: true,
          },
        }),
      });
    if (path === "/api/contas" && request.method() === "GET")
      return route.fulfill({
        status: 200,
        contentType: "application/json",
        body: JSON.stringify({
          total: 1,
          contas: [
            {
              id: "synthetic-pending-signup",
              nome: "Pessoa em cadastro",
              email: "pending@synthetic.invalid",
              habilitada: true,
              gerenciaContas: false,
              convitePendente: false,
              cadastroPendente: true,
            },
          ],
        }),
      });
    if (path.endsWith("/link")) generatedLinks.push(path);
    return route.fulfill({
      status: 404,
      contentType: "application/json",
      body: JSON.stringify({ codigo: "RECURSO_NAO_ENCONTRADO" }),
    });
  });

  await page.goto("/#/login");
  await page.getByLabel("E-mail").fill("admin@synthetic.invalid");
  await page.getByLabel("Senha").fill("SenhaSintetica123!");
  await page.getByRole("button", { name: "Entrar na agenda" }).click();
  await page.getByRole("link", { name: "Contas do Atendaly" }).click();

  const account = page.locator(".catalog-row", {
    hasText: "Pessoa em cadastro",
  });
  await expect(account.getByText("Cadastro pendente")).toBeVisible();
  await expect(
    account.getByRole("button", { name: "Gerar link para Pessoa em cadastro" }),
  ).toHaveCount(0);
  expect(generatedLinks).toEqual([]);
});
