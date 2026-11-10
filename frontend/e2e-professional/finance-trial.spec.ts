import { test, expect, type Route } from "@playwright/test";

function respond(route: Route, body: unknown, status = 200) {
  return route.fulfill({
    status,
    contentType: "application/json",
    body: JSON.stringify(body),
  });
}

for (const [state, heading] of [
  ["Free", "O teste grátis do Financeiro terminou"],
  ["Expired", "Seu plano pago venceu"],
] as const)
  test(`Financeiro bloqueado (${state}) aponta a exportação`, async ({
    page,
  }) => {
    await page.route("**/api/**", async (route) => {
      const path = new URL(route.request().url()).pathname;
      if (path === "/api/auth/session")
        await respond(route, {
          accessToken: "synthetic-interface-session",
          expiresAt: new Date(Date.now() + 3600000).toISOString(),
          usuario: {
            id: "00000000-0000-0000-0000-000000000001",
            nome: "Conta sintética",
          },
        });
      else if (path === "/api/v2/fuso-horario")
        await respond(route, { timeZoneId: "Etc/UTC" });
      else if (path === "/api/v2/particular/direitos")
        await respond(route, {
          state,
          canCreateFinancialEntries: false,
          canReadFinancialHistory: false,
          financeTrialEndsAtUtc: null,
        });
      else if (path.startsWith("/api/v2/financeiro"))
        await respond(
          route,
          { codigo: "FINANCEIRO_BLOQUEADO", mensagem: "Bloqueado" },
          403,
        );
      else await respond(route, []);
    });
    await page.goto("/#/financeiro");
    await expect(page.getByRole("heading", { name: heading })).toBeVisible();
    await expect(
      page.locator(".fin-offer").getByRole("link", { name: "Minha conta" }),
    ).toHaveAttribute("href", "#/conta");
  });
