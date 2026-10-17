import { test, expect, type Page } from "@playwright/test";
import { readFileSync } from "node:fs";
import { authenticateQaActor } from "./qa-session";

const manifestPath = process.env.QA_ENV_FILE;
if (!manifestPath) throw new Error("A jornada exige manifesto sintético QA.");
const env = JSON.parse(readFileSync(manifestPath, "utf8")) as {
  uiUrl: string;
  apiUrl: string;
  container: string;
  agendaAiEnabled: boolean;
  accounts: {
    staff: { email: string; password: string };
    provider: { email: string; password: string };
  };
};

async function register(page: Page, evidence: string) {
  await page.getByLabel("Referência do pagamento aprovado").fill(evidence);
  await page
    .getByRole("button", { name: "Revisar registro", exact: true })
    .click();
  const dialog = page.getByRole("dialog", { name: "Confirmar ciclo pago" });
  await expect(dialog).toContainText(evidence);
  await dialog.getByRole("checkbox").check();
  await dialog.getByRole("button", { name: "Registrar ciclo" }).click();
  return dialog;
}

async function consult(page: Page, company: string) {
  await page.getByLabel("ID da empresa", { exact: true }).fill(company);
  await page.getByRole("button", { name: "Consultar", exact: true }).click();
}

for (const width of [1440, 390]) {
  test(`ciclo pago A2 com API/PostgreSQL reais em ${width}px`, async ({
    page,
    browser,
    request,
  }) => {
    await page.setViewportSize({ width, height: 1000 });
    const admin = await authenticateQaActor(env);
    const owner = await authenticateQaActor(env, "provider");
    const ownerHeaders = {
      Authorization: `Bearer ${owner.accessToken}`,
      "X-Agenda-Request": "1",
    };
    const name = `Empresa A2 QA ${width} ${Date.now()}`;
    const created = await request.post(env.apiUrl + "/api/v2/empresas", {
      headers: ownerHeaders,
      data: { nome: name },
    });
    expect(created.status()).toBe(201);
    const company = ((await created.json()) as { id: string }).id;
    const evidence = `SINT-A2-${width}-${Date.now()}`;

    await page.context().addCookies(admin.cookies);
    await page.goto(env.uiUrl + "/#/ciclos-pagos");
    await expect(
      page.getByRole("heading", { name: "Ciclos pagos", exact: true }),
    ).toBeVisible();
    await consult(page, company);
    await expect(page.getByRole("heading", { name })).toBeVisible();
    await expect(page.getByText("Sem ciclo pago vigente.")).toBeVisible();
    await page
      .getByRole("button", { name: "Começar agora", exact: true })
      .click();
    await register(page, evidence);
    await expect(page.getByText(/^Ciclo registrado:/)).toBeVisible();

    await page.reload();
    await consult(page, company);
    const rows = page.locator("article.catalog-row");
    await expect(rows).toHaveCount(1);
    await expect(rows.first()).toContainText("vigente");
    await page.getByRole("button", { name: "Renovar", exact: true }).click();
    await expect(page.getByLabel("Início")).toHaveAttribute("readonly", "");
    await register(page, `${evidence}-R`);
    await expect(page.getByText(/^Ciclo registrado:/)).toBeVisible();
    await expect(rows).toHaveCount(2);

    await page
      .getByRole("button", { name: "Começar agora", exact: true })
      .click();
    const overlap = await register(page, `${evidence}-X`);
    await expect(overlap).toContainText(
      "O período coincide com outro ciclo válido da empresa.",
    );
    await overlap.getByRole("button", { name: "Voltar" }).click();
    await page.getByRole("button", { name: "Cancelar", exact: true }).click();

    await rows.first().getByRole("button", { name: "Anular" }).click();
    const annul = page.getByRole("dialog", { name: "Anular ciclo pago" });
    await annul
      .getByLabel("Motivo")
      .fill("Renovação registrada com capacidade errada");
    await annul.getByRole("checkbox").check();
    await annul.getByRole("button", { name: "Anular ciclo" }).click();
    await expect(rows.first()).toContainText(
      "Renovação registrada com capacidade errada",
    );
    await expect(rows.first()).toContainText("Anulado");
    await page.getByRole("button", { name: "Renovar", exact: true }).click();
    await register(page, `${evidence}-R`);
    await expect(page.getByText(/^Ciclo registrado:/)).toBeVisible();
    await expect(rows).toHaveCount(3);
    await expect(
      page.locator("article.catalog-row", { hasText: "Anulado" }),
    ).toHaveCount(1);

    const adminApi = await request.get(
      `${env.apiUrl}/api/v2/administracao/empresas/${company}/ciclos-pagos`,
      { headers: ownerHeaders },
    );
    expect(adminApi.status()).toBe(403);
    expect(adminApi.headers()["cache-control"]).toContain("no-store");
    const audit = await request.get(
      `${env.apiUrl}/api/v2/empresas/${company}/auditoria?limit=100`,
      { headers: ownerHeaders },
    );
    expect(audit.status()).toBe(200);
    expect(await audit.text()).not.toContain("AssinaturaEmpresa.");
    const rights = await request.get(
      `${env.apiUrl}/api/v2/empresas/${company}/direitos`,
      { headers: ownerHeaders },
    );
    expect(((await rights.json()) as { state: string }).state).toBe("Paid");

    const ownerContext = await browser.newContext({
      viewport: { width, height: 1000 },
      locale: "pt-BR",
    });
    try {
      await ownerContext.addCookies(owner.cookies);
      const ownerPage = await ownerContext.newPage();
      await ownerPage.goto(env.uiUrl + "/#/ciclos-pagos");
      await expect(
        ownerPage.getByRole("link", { name: "Agenda", exact: true }),
      ).toBeVisible();
      await expect(
        ownerPage.getByRole("link", { name: "Ciclos pagos" }),
      ).toHaveCount(0);
      await expect(
        ownerPage.getByRole("heading", { name: "Ciclos pagos", exact: true }),
      ).toHaveCount(0);
    } finally {
      await ownerContext.close();
    }
  });
}
