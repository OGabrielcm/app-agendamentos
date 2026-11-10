import {
  test,
  expect,
  type APIRequestContext,
  type Page,
} from "@playwright/test";
import { readFileSync } from "node:fs";
import { authenticateQaActor, openQaSession } from "./qa-session";
import type { PrivacyPreview } from "../src/features/privacidade/PrivacyInventoryPreview";

const manifestPath = process.env.QA_ENV_FILE;
if (!manifestPath)
  throw new Error("Esta jornada exige um manifesto sintético QA_ENV_FILE.");
const env = JSON.parse(readFileSync(manifestPath, "utf8")) as {
  uiUrl: string;
  apiUrl: string;
  container: string;
  agendaAiEnabled: boolean;
  companyId: string;
  seedDate: string;
  personalBookingId: string;
  companyBookingId: string;
  accounts: {
    staff: { email: string; password: string };
    provider: { email: string; password: string };
  };
};

function headers(accessToken: string) {
  return { Authorization: `Bearer ${accessToken}`, "X-Agenda-Request": "1" };
}

async function read(
  request: APIRequestContext,
  path: string,
  authorization: Record<string, string>,
) {
  const response = await request.get(env.apiUrl + path, {
    headers: authorization,
  });
  expect(response.status()).toBe(200);
  return response.json();
}

function checkPreview(
  result: PrivacyPreview,
  scope: "conta" | "empresa",
  subjectId: string,
) {
  expect(Object.keys(result).sort()).toEqual(
    [
      "schemaVersion",
      "scope",
      "subjectId",
      "generatedAtUtc",
      "readonly",
      "canExecute",
      "eligibility",
      "counts",
      "blockers",
      "dependencies",
      "references",
    ].sort(),
  );
  expect(result).toMatchObject({
    schemaVersion: 1,
    scope,
    subjectId,
    readonly: true,
    canExecute: false,
    eligibility: "indeterminada",
  });
  expect(Number.isFinite(Date.parse(result.generatedAtUtc))).toBe(true);
  for (const code of [
    "FINANCEIRO_NAO_INTEGRADO",
    "POLITICA_RETENCAO_INDEFINIDA",
    "RESOLUCAO_AGENDA_NAO_INTEGRADA",
  ])
    expect(result.blockers.some((item) => item.code === code)).toBe(true);
  expect(result.dependencies.length).toBeGreaterThanOrEqual(4);
  expect(
    result.blockers.find((item) => item.code === "FINANCEIRO_NAO_INTEGRADO")
      ?.message,
  ).toContain("Ausência desses fatos não significa dívida zero.");
  for (const item of result.counts) {
    expect(Number.isInteger(item.count)).toBe(true);
    expect(item.count).toBeGreaterThanOrEqual(0);
    expect(
      item.scheduledCount === null || Number.isInteger(item.scheduledCount),
    ).toBe(true);
  }
  const body = JSON.stringify(result);
  const receipts = result.counts.find(
    (item) => item.category === "recebimentos_manuais_f1",
  );
  expect(receipts).toBeDefined();
  expect(receipts!.scheduledCount).toBeNull();
  for (const field of [
    "priceCents",
    "currency",
    "receiverKind",
    "receiverName",
    "customerName",
    "serviceName",
    "bookingId",
  ])
    expect(body.toLowerCase()).not.toContain(field.toLowerCase());
  expect(body).not.toContain(env.accounts.staff.email);
  expect(body).not.toContain(env.accounts.provider.email);
  expect(body).not.toContain("Cliente particular QA");
  expect(body).not.toContain("Cliente empresa QA");
}

function readonlyRequests(page: Page) {
  const writes: string[] = [];
  page.on("request", (pending) => {
    const pathname = new URL(pending.url()).pathname;
    if (
      pathname.startsWith("/api/") &&
      !["GET", "HEAD", "OPTIONS"].includes(pending.method())
    )
      writes.push(`${pending.method()} ${pathname}`);
  });
  return writes;
}

for (const width of [1440, 390]) {
  test(`prévia de exclusão readonly conserva exportação pessoal e referências em ${width}px`, async ({
    page,
    request,
  }, testInfo) => {
    await page.setViewportSize({ width, height: 1000 });
    const session = await openQaSession(page, env, "/atuacao");
    await expect(
      page.getByRole("heading", { name: "Atuação", exact: true }),
    ).toBeVisible();
    const authorization = headers(session.accessToken);
    const exportPath = "/api/v2/minha-conta/exportacao";
    const before = await read(request, exportPath, authorization);
    expect(before.schemaVersion).toBe(4);
    expect(
      before.bookings.some(
        (item: { id: string }) => item.id === env.personalBookingId,
      ),
    ).toBe(true);
    const { exportedAtUtc: beforeTime, ...beforeData } = before;
    expect(Number.isFinite(Date.parse(beforeTime))).toBe(true);
    const path = "/api/v2/minha-conta/previa-exclusao";
    const writes = readonlyRequests(page);
    await page.getByRole("link", { name: "Minha conta", exact: true }).click();
    const panel = page.getByRole("region", {
      name: "Prévia de exclusão da conta",
      exact: true,
    });
    await expect(panel).toBeVisible();
    await expect(panel.getByRole("region")).toHaveCount(0);
    let first: PrivacyPreview | null = null;
    for (const name of ["Consultar prévia de exclusão", "Atualizar prévia"]) {
      const queried = page.waitForResponse(
        (response) => new URL(response.url()).pathname === path,
      );
      await panel.getByRole("button", { name, exact: true }).click();
      const response = await queried;
      expect(response.request().method()).toBe("GET");
      expect(response.status()).toBe(200);
      expect(response.headers()["cache-control"]).toContain("no-store");
      const result = (await response.json()) as PrivacyPreview;
      checkPreview(result, "conta", session.usuario.id);
      const receipts = result.counts.find(
        (item) => item.category === "recebimentos_manuais_f1",
      );
      expect(receipts).toBeDefined();
      await expect(
        panel.getByRole("heading", {
          name: "Confirmações manuais de recebimento F1",
          exact: true,
        }),
      ).toBeVisible();
      await expect(
        panel
          .getByRole("heading", {
            name: "Confirmações manuais de recebimento F1",
            exact: true,
          })
          .locator(".."),
      ).toContainText(`Registros: ${receipts!.count}.`);
      await expect(panel).toContainText(
        "Ausência desses fatos não significa dívida zero.",
      );
      await expect(panel).toContainText(
        "F1 inclui somente a contagem de recebimentos manuais;",
      );
      await expect(panel).toContainText(
        "A coleção parcial F1 é contada sem avaliar saldo;",
      );
      expect(
        result.counts.find((item) => item.category === "reservas_particulares")
          ?.count,
      ).toBe(before.bookings.length);
      expect(result.references).toContainEqual(
        expect.objectContaining({ kind: "empresa_propria", id: env.companyId }),
      );
      if (first) {
        expect(result.counts).toEqual(first.counts);
        expect(result.references).toEqual(first.references);
      }
      first = result;
      await expect(
        panel
          .getByRole("heading", {
            name: "Atendimentos particulares",
            exact: true,
          })
          .locator(".."),
      ).toContainText(`Registros: ${before.bookings.length}.`);
      await expect(
        panel
          .getByRole("group", { name: "Categorias do inventário" })
          .locator("article"),
      ).toHaveCount(result.counts.length);
      await expect(panel).toContainText(
        "Elegibilidade indeterminada. Execução indisponível.",
      );
      await expect(panel).toContainText(
        "Nenhum dado foi alterado. A prévia não autoriza exclusão/encerramento.",
      );
      await expect(panel).toContainText("UTC");
      for (const item of result.blockers)
        await expect(panel).toContainText(item.message);
    }
    await page.route(env.apiUrl + path, (route) =>
      route.abort("connectionrefused"),
    );
    await panel
      .getByRole("button", { name: "Atualizar prévia", exact: true })
      .click();
    await expect(panel.getByRole("alert")).toBeVisible();
    await expect(panel.getByRole("region")).toHaveCount(0);
    await page.unroute(env.apiUrl + path);
    const recovered = page.waitForResponse(
      (response) => new URL(response.url()).pathname === path,
    );
    await panel
      .getByRole("button", { name: "Tentar novamente", exact: true })
      .click();
    expect((await recovered).status()).toBe(200);
    await expect(panel.getByRole("alert")).toHaveCount(0);
    await expect(panel.getByRole("region")).toBeVisible();
    const downloadEvent = page.waitForEvent("download");
    const exportEvent = page.waitForResponse(
      (response) => new URL(response.url()).pathname === exportPath,
    );
    await page
      .getByRole("button", { name: "Baixar meus dados pessoais", exact: true })
      .click();
    expect((await exportEvent).status()).toBe(200);
    expect((await downloadEvent).suggestedFilename()).toBe(
      "dados-pessoais-agenda.json",
    );
    const after = await read(request, exportPath, authorization);
    const { exportedAtUtc: afterTime, ...afterData } = after;
    expect(Number.isFinite(Date.parse(afterTime))).toBe(true);
    expect(afterData).toEqual(beforeData);
    await expect(
      page.getByRole("button", { name: "Alterar senha" }),
    ).toBeEnabled();
    await expect(
      panel.getByRole("button", { name: /Confirmar|Excluir conta|Executar/ }),
    ).toHaveCount(0);
    expect(writes).toEqual([]);
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    ).toBe(true);
    await page.screenshot({
      path: testInfo.outputPath(`privacy-account-${width}.png`),
      fullPage: true,
      animations: "disabled",
    });
  });

  test(`prévia de encerramento definitivo conserva agenda e auditoria em ${width}px`, async ({
    page,
    request,
  }, testInfo) => {
    await page.setViewportSize({ width, height: 1000 });
    const session = await openQaSession(page, env, "/agenda");
    await expect(
      page.getByRole("heading", { name: "Calendário de atendimentos" }),
    ).toBeVisible();
    const authorization = headers(session.accessToken);
    const base = `/api/v2/empresas/${env.companyId}`;
    const bookingPath = `${base}/agendamentos?from=${env.seedDate}&to=${env.seedDate}`;
    const auditPath = `${base}/auditoria?limit=100`;
    const beforeBookings = await read(request, bookingPath, authorization);
    const beforeAudit = await read(request, auditPath, authorization);
    expect(
      beforeBookings.some(
        (item: { id: string }) => item.id === env.companyBookingId,
      ),
    ).toBe(true);
    const path = `${base}/previa-encerramento-definitivo`;
    const writes = readonlyRequests(page);
    await page.getByRole("link", { name: "Empresas", exact: true }).click();
    await page
      .getByRole("combobox", { name: "Empresa", exact: true })
      .selectOption(env.companyId);
    const panel = page.getByRole("region", {
      name: "Prévia de encerramento definitivo da empresa",
      exact: true,
    });
    await expect(panel).toBeVisible();
    await expect(panel.getByRole("region")).toHaveCount(0);
    let first: PrivacyPreview | null = null;
    for (const name of [
      "Consultar prévia de encerramento definitivo",
      "Atualizar prévia",
    ]) {
      const queried = page.waitForResponse(
        (response) => new URL(response.url()).pathname === path,
      );
      await panel.getByRole("button", { name, exact: true }).click();
      const response = await queried;
      expect(response.request().method()).toBe("GET");
      expect(response.status()).toBe(200);
      expect(response.headers()["cache-control"]).toContain("no-store");
      const result = (await response.json()) as PrivacyPreview;
      checkPreview(result, "empresa", env.companyId);
      await expect(
        panel.getByRole("heading", {
          name: "Confirmações manuais de recebimento F1",
          exact: true,
        }),
      ).toBeVisible();
      const receipts = result.counts.find(
        (item) => item.category === "recebimentos_manuais_f1",
      );
      expect(receipts).toBeDefined();
      await expect(
        panel
          .getByRole("heading", {
            name: "Confirmações manuais de recebimento F1",
            exact: true,
          })
          .locator(".."),
      ).toContainText(`Registros: ${receipts!.count}.`);
      await expect(panel).toContainText(
        "Ausência desses fatos não significa dívida zero.",
      );
      await expect(panel).toContainText(
        "F1 inclui somente a contagem de recebimentos manuais;",
      );
      await expect(panel).toContainText(
        "A coleção parcial F1 é contada sem avaliar saldo;",
      );
      expect(
        result.counts.find((item) => item.category === "reservas")?.count,
      ).toBeGreaterThanOrEqual(1);
      expect(
        result.counts.find((item) => item.category === "vinculos")?.count,
      ).toBeGreaterThanOrEqual(1);
      expect(result.references).toEqual([
        expect.objectContaining({ kind: "empresa", id: env.companyId }),
      ]);
      if (first) expect(result.counts).toEqual(first.counts);
      first = result;
      await expect(
        panel
          .getByRole("heading", {
            name: "Atendimentos da empresa",
            exact: true,
          })
          .locator(".."),
      ).toContainText(
        `Registros: ${result.counts.find((item) => item.category === "reservas")!.count}.`,
      );
      await expect(
        panel
          .getByRole("group", { name: "Categorias do inventário" })
          .locator("article"),
      ).toHaveCount(result.counts.length);
      await expect(panel).toContainText(
        "Elegibilidade indeterminada. Execução indisponível.",
      );
      await expect(panel).toContainText(
        "distinto do fechamento de uma data da agenda",
      );
      for (const item of result.blockers)
        await expect(panel).toContainText(item.message);
    }
    const auditPanel = page.getByRole("region", {
      name: "Auditoria da empresa",
      exact: true,
    });
    const audited = page.waitForResponse(
      (response) => new URL(response.url()).pathname === `${base}/auditoria`,
    );
    await auditPanel
      .getByRole("button", { name: "Consultar auditoria", exact: true })
      .click();
    expect((await audited).status()).toBe(200);
    await expect(auditPanel.locator("article")).toHaveCount(
      Math.min(50, beforeAudit.items.length),
    );
    expect(await read(request, bookingPath, authorization)).toEqual(
      beforeBookings,
    );
    expect((await read(request, auditPath, authorization)).items).toEqual(
      beforeAudit.items,
    );
    await expect(
      panel.getByRole("button", {
        name: /Confirmar|Encerrar empresa|Executar/,
      }),
    ).toHaveCount(0);
    expect(writes).toEqual([]);
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    ).toBe(true);
    await page.screenshot({
      path: testInfo.outputPath(`privacy-company-${width}.png`),
      fullPage: true,
      animations: "disabled",
    });
  });
}

test("permissões reais limitam prévia ao dono, isolam contas e conservam impedimentos com inventário vazio", async ({
  page,
  request,
}) => {
  const staff = await authenticateQaActor(env);
  const provider = await authenticateQaActor(env, "provider");
  const created = await request.post(env.apiUrl + "/api/v2/empresas", {
    headers: headers(provider.accessToken),
    data: { nome: `Empresa sintética privacidade ${Date.now().toString(36)}` },
  });
  expect(created.status()).toBe(201);
  const company = (await created.json()) as { id: string };
  const path = `/api/v2/empresas/${company.id}/previa-encerramento-definitivo`;
  const ownedPath = `/api/v2/empresas/${env.companyId}/previa-encerramento-definitivo`;
  for (const target of ["/api/v2/minha-conta/previa-exclusao", path]) {
    const denied = await request.get(env.apiUrl + target);
    expect(denied.status()).toBe(401);
    expect(denied.headers()["cache-control"]).toContain("no-store");
  }
  expect(
    (
      await request.get(env.apiUrl + ownedPath, {
        headers: headers(provider.accessToken),
      })
    ).status(),
  ).toBe(404);
  expect(
    (
      await request.get(env.apiUrl + path, {
        headers: headers(staff.accessToken),
      })
    ).status(),
  ).toBe(404);
  expect(
    (
      await request.get(
        `${env.apiUrl}/api/v2/empresas/11111111-1111-1111-1111-111111111111/previa-encerramento-definitivo`,
        { headers: headers(staff.accessToken) },
      )
    ).status(),
  ).toBe(404);
  const providerAccount = (await read(
    request,
    "/api/v2/minha-conta/previa-exclusao",
    headers(provider.accessToken),
  )) as PrivacyPreview;
  checkPreview(providerAccount, "conta", provider.usuario.id);
  expect(
    providerAccount.references
      .filter((item) => item.kind === "empresa_propria")
      .map((item) => item.id),
  ).toContain(company.id);
  expect(
    providerAccount.references
      .filter((item) => item.kind === "empresa_propria")
      .map((item) => item.id),
  ).not.toContain(env.companyId);
  await page.context().addCookies(provider.cookies);
  const writes = readonlyRequests(page);
  await page.goto(`${env.uiUrl}/#/empresas`);
  await expect(
    page.getByRole("heading", { name: "Empresas", exact: true }),
  ).toBeVisible();
  await page
    .getByRole("combobox", { name: "Empresa", exact: true })
    .selectOption(company.id);
  const panel = page.getByRole("region", {
    name: "Prévia de encerramento definitivo da empresa",
    exact: true,
  });
  const queried = page.waitForResponse(
    (response) => new URL(response.url()).pathname === path,
  );
  await panel
    .getByRole("button", {
      name: "Consultar prévia de encerramento definitivo",
      exact: true,
    })
    .click();
  const result = (await (await queried).json()) as PrivacyPreview;
  checkPreview(result, "empresa", company.id);
  expect(
    result.counts.find((item) => item.category === "reservas")?.count,
  ).toBe(0);
  await expect(panel).toContainText(
    "Contagens zero não significam elegibilidade.",
  );
  await expect(panel).toContainText(
    "Elegibilidade indeterminada. Execução indisponível.",
  );
  let received!: () => void;
  let release!: () => void;
  const receivedResponse = new Promise<void>((resolve) => {
    received = resolve;
  });
  const releaseResponse = new Promise<void>((resolve) => {
    release = resolve;
  });
  let delivered!: () => void;
  const deliveredResponse = new Promise<void>((resolve) => {
    delivered = resolve;
  });
  await page.route(env.apiUrl + path, async (route) => {
    const response = await route.fetch();
    received();
    await releaseResponse;
    try {
      await route.fulfill({ response });
    } finally {
      delivered();
    }
  });
  await panel
    .getByRole("button", { name: "Atualizar prévia", exact: true })
    .click();
  await receivedResponse;
  await page
    .getByRole("combobox", { name: "Empresa", exact: true })
    .selectOption(env.companyId);
  await expect(panel).toHaveCount(0);
  release();
  await deliveredResponse;
  await page.unroute(env.apiUrl + path);
  await expect(panel).toHaveCount(0);
  expect(writes).toEqual([]);
});
