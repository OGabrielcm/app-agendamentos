import { test, expect, type Route } from "@playwright/test";

const companyId = "00000000-0000-0000-0000-000000000901";

function respond(route: Route, body: unknown, status = 200) {
  return route.fulfill({
    status,
    contentType: "application/json",
    body: JSON.stringify(body),
  });
}

test("troca do modo de catálogo com resultado incerto avisa e recarrega", async ({
  page,
}) => {
  let mode = "Centralizado";
  let companyReads = 0;
  await page.route("**/api/**", async (route) => {
    const path = new URL(route.request().url()).pathname;
    const method = route.request().method();
    if (path === "/api/auth/session")
      return respond(route, {
        accessToken: "synthetic-catalog-session",
        expiresAt: new Date(Date.now() + 3600000).toISOString(),
        usuario: {
          id: "00000000-0000-0000-0000-000000000902",
          nome: "Conta sintética",
        },
      });
    if (path === "/api/v2/empresas") {
      companyReads++;
      return respond(route, [
        {
          id: companyId,
          nome: "Empresa sintética do catálogo",
          assinaturaAtiva: true,
          pilotoAtivo: false,
          operacaoHabilitada: true,
          modoCatalogo: mode,
          podeGerirClientes: true,
        },
      ]);
    }
    if (path === `/api/v2/empresas/${companyId}/servicos/acesso`)
      return respond(route, {
        mode,
        canCreate: true,
        canManageAny: true,
        canChangeMode: true,
      });
    if (
      path === `/api/v2/empresas/${companyId}/catalogo/configuracao` &&
      method === "PUT"
    ) {
      mode = "PorProfissional";
      return respond(route, { codigo: "FALHA", mensagem: "Falha" }, 503);
    }
    return respond(route, []);
  });
  await page.goto("/#/atuacao");
  await page.getByLabel("Atuação").selectOption(companyId);
  const trocar = page.getByRole("button", { name: "Trocar modelo" });
  await expect(trocar).toBeVisible();
  const before = companyReads;
  await trocar.click();
  await expect(page.getByRole("alert")).toContainText(
    "Não conseguimos confirmar o resultado.",
  );
  await expect.poll(() => companyReads).toBeGreaterThan(before);
  await expect(
    page.getByText("Por profissional", { exact: true }),
  ).toBeVisible();
});
