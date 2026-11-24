import { test, expect } from "@playwright/test";
import { mockApi, respond } from "./mockApi";

const adminSession = {
  accessToken: "synthetic-interface-session",
  expiresAt: new Date(Date.now() + 3600000).toISOString(),
  usuario: {
    id: "00000000-0000-0000-0000-000000000001",
    nome: "Admin sintético",
    gerenciaContas: true,
  },
};

test.use({ viewport: { width: 390, height: 844 }, isMobile: true });

test("no celular, administração fica dentro de Conta e o menu tem 5 itens", async ({
  page,
}) => {
  await mockApi(page, (route, url) => {
    if (url.pathname === "/api/auth/session")
      return respond(route, adminSession);
    if (url.pathname === "/api/contas")
      return respond(route, {
        contas: [
          {
            id: adminSession.usuario.id,
            nome: "Admin sintético",
            email: "admin@synthetic.invalid",
            habilitada: true,
            gerenciaContas: true,
            convitePendente: false,
            cadastroPendente: false,
          },
        ],
        total: 1,
        pagina: 1,
      });
    return undefined;
  });
  await page.goto("/#/conta");
  const menu = page.getByRole("navigation", { name: "Navegação no celular" });
  await expect(menu.getByRole("link")).toHaveText([
    "Agenda",
    "Clientes",
    "Serviços",
    "Financeiro",
    "Conta",
  ]);
  const admin = page.getByRole("navigation", { name: "Administração" });
  await expect(admin).toBeVisible();
  if (process.env.SHOT_DIR)
    await page.screenshot({ path: `${process.env.SHOT_DIR}/conta.png` });

  await admin.getByRole("link", { name: /Contas do Atendaly/ }).click();
  await expect(page).toHaveURL(/#\/contas$/);
  await expect(
    page.getByRole("heading", { name: "Contas do Atendaly" }),
  ).toBeVisible();
  await expect(menu.getByRole("link", { name: "Conta" })).toHaveClass(
    "selected",
  );
  if (process.env.SHOT_DIR) {
    await page.waitForTimeout(800);
    await page.screenshot({ path: `${process.env.SHOT_DIR}/contas.png` });
  }

  await page.getByRole("link", { name: "Conta", exact: true }).first().click();
  await expect(page).toHaveURL(/#\/conta$/);
});

test("conta comum não vê o bloco de administração", async ({ page }) => {
  await mockApi(page);
  await page.goto("/#/conta");
  await expect(
    page.getByRole("heading", { name: "Minha conta" }),
  ).toBeVisible();
  await expect(
    page.getByRole("navigation", { name: "Administração" }),
  ).toHaveCount(0);
});
