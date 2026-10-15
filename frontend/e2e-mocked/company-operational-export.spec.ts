import { test, expect, type Page, type Route } from "@playwright/test";
import { readFile } from "node:fs/promises";

const account = {
  id: "00000000-0000-0000-0000-000000000901",
  nome: "Proprietário sintético exportação",
};
const companies = ["911", "912", "913"].map((suffix, index) => ({
  id: `00000000-0000-0000-0000-000000000${suffix}`,
  nome: `Empresa sintética exportação ${index + 1}`,
  acesso: index === 2 ? "Profissional" : "Proprietario",
  limiteEspacos: 5,
  assinaturaAtiva: false,
  pilotoAtivo: false,
  operacaoHabilitada: false,
  modoCatalogo: "Centralizado",
  podeGerirEspacos: false,
  podeGerirCatalogo: index === 2,
  podeGerirAgenda: true,
  vinculoProfissional: index === 2,
}));
const endpoint = (companyId: string) =>
  `/api/v2/empresas/${companyId}/exportacao-operacional`;
const panel = (page: Page) =>
  page.getByRole("region", {
    name: "Exportar dados operacionais da empresa",
    exact: true,
  });
const button = (page: Page) =>
  panel(page).getByRole("button", {
    name: "Baixar dados operacionais da empresa",
    exact: true,
  });

function exported(companyId: string) {
  return {
    schemaVersion: 2,
    exportedAtUtc: "2026-10-05T12:00:00Z",
    scope: "company-operational-basic",
    excludedScopes: [
      "financial",
      "personal-account",
      "company-audit",
      "professional-historical-audit",
    ],
    company: {
      id: companyId,
      name: companies.find((company) => company.id === companyId)!.nome,
      currentOwnerId: account.id,
    },
    settings: {
      timeZoneId: "Etc/UTC",
      spaceLimit: 5,
      catalogMode: "Centralizado",
      allowCustomerOverlap: false,
      cancellationNoticeHours: 12,
      pilotActive: false,
      operationEnabled: false,
    },
    people: [{ id: account.id, professionalName: account.nome }],
    spaces: [],
    memberships: [],
    permissions: [],
    invitations: [],
    contractedPeriods: [],
    membershipExits: [],
    customers: [],
    services: [],
    bookings: [],
    series: [],
    proposals: [],
    customerReviews: [],
    communications: [],
    communicationCaptures: [],
  };
}

function respond(route: Route, body: unknown) {
  return route.fulfill({
    status: 200,
    contentType: "application/json",
    body: JSON.stringify(body),
  });
}

function gate() {
  let resolve!: () => void;
  const promise = new Promise<void>((done) => {
    resolve = done;
  });
  return { promise, resolve };
}

type ExportLog = { blobs: string[]; revoked: string[]; delivered: string[] };

async function app(page: Page, onExport: (route: Route) => Promise<void>) {
  await page.addInitScript(() => {
    const log: ExportLog = { blobs: [], revoked: [], delivered: [] };
    Object.assign(window, { companyExportLog: log });
    const create = URL.createObjectURL.bind(URL);
    const revoke = URL.revokeObjectURL.bind(URL);
    URL.createObjectURL = (value) => {
      const url = create(value);
      log.blobs.push(url);
      return url;
    };
    URL.revokeObjectURL = (url) => {
      log.revoked.push(url);
      revoke(url);
    };
    const fetch = window.fetch.bind(window);
    window.fetch = async (input, options) => {
      const url = new URL(
        input instanceof Request ? input.url : String(input),
        location.href,
      );
      if (!url.pathname.endsWith("/exportacao-operacional"))
        return fetch(input, options);
      const response = await fetch(input, { ...options, signal: undefined });
      await response.clone().json();
      log.delivered.push(url.pathname);
      return response;
    };
  });
  await page.route("**/api/**", async (route) => {
    const path = new URL(route.request().url()).pathname;
    if (path === "/api/auth/session")
      return respond(route, {
        accessToken: "synthetic-company-export-session",
        expiresAt: new Date(Date.now() + 3600000).toISOString(),
        usuario: account,
      });
    if (path === "/api/auth/logout") return route.fulfill({ status: 204 });
    if (path === "/api/v2/empresas") return respond(route, companies);
    const company = companies.find(
      (item) => path === `/api/v2/empresas/${item.id}/direitos`,
    );
    if (company)
      return respond(route, {
        context: "Company",
        state: "Inactive",
        evaluatedAtUtc: "2026-10-05T12:00:00Z",
        paidCycle: null,
        monthlyBookingLimit: null,
        spaceLimit: company.limiteEspacos,
        canCreateBookings: false,
        canCreateInvitations: company.acesso === "Proprietario",
        canCreateFinancialEntries: false,
        canReadFinancialHistory: company.acesso === "Proprietario",
        canExportFinancialData: company.acesso === "Proprietario",
        canGeneratePaidFinancialReport: false,
        debtState: "Unknown",
        pendingReasons: ["PAYMENT_INTEGRATION_PENDING", "DEBT_STATUS_UNKNOWN"],
        benefitFromCompanyId: null,
      });
    if (path === "/api/v2/fuso-horario")
      return respond(route, { timeZoneId: "Etc/UTC" });
    if (path.endsWith("/exportacao-operacional")) {
      expect(route.request().method()).toBe("GET");
      expect(new URL(route.request().url()).search).toBe("");
      return onExport(route);
    }
    if (path.endsWith("/agenda/configuracao"))
      return respond(route, {
        cancellationNoticeHours: 12,
        allowCustomerOverlap: false,
      });
    return respond(route, []);
  });
  await page.goto("/#/empresas");
  await page
    .getByRole("combobox", { name: "Empresa", exact: true })
    .selectOption(companies[0].id);
  await expect(button(page)).toBeEnabled();
}

function log(page: Page) {
  return page.evaluate(
    () =>
      (window as unknown as { companyExportLog: ExportLog }).companyExportLog,
  );
}

test("resposta antiga que ignora abort não baixa a empresa anterior após troca", async ({
  page,
}, testInfo) => {
  const started = gate();
  const release = gate();
  const finished = gate();
  const downloads: string[] = [];
  page.on("download", (download) =>
    downloads.push(download.suggestedFilename()),
  );
  await app(page, async (route) => {
    const path = new URL(route.request().url()).pathname;
    if (path === endpoint(companies[0].id)) {
      started.resolve();
      await release.promise;
      try {
        await respond(route, exported(companies[0].id));
      } finally {
        finished.resolve();
      }
    } else await respond(route, exported(companies[1].id));
  });
  await button(page).click();
  await started.promise;
  await expect(button(page)).toBeDisabled();
  await expect(panel(page).getByRole("status")).toContainText(
    "Preparando os dados da empresa",
  );
  await page
    .getByRole("combobox", { name: "Empresa", exact: true })
    .selectOption(companies[1].id);
  await expect(button(page)).toBeEnabled();
  release.resolve();
  await finished.promise;
  await expect
    .poll(async () => (await log(page)).delivered)
    .toEqual([endpoint(companies[0].id)]);
  expect((await log(page)).blobs).toEqual([]);
  expect(downloads).toEqual([]);
  const downloadEvent = page.waitForEvent("download");
  await button(page).click();
  const download = await downloadEvent;
  const filename = testInfo.outputPath("company-b-export.json");
  await download.saveAs(filename);
  expect(JSON.parse(await readFile(filename, "utf8"))).toEqual(
    exported(companies[1].id),
  );
  expect(download.suggestedFilename()).toBe("dados-operacionais-empresa.json");
  const after = await log(page);
  expect(after.blobs).toHaveLength(1);
  expect(after.revoked).toEqual(after.blobs);
  expect(downloads).toEqual(["dados-operacionais-empresa.json"]);
});

test("resposta antiga que ignora abort após logout não cria Blob nem download", async ({
  page,
}) => {
  const started = gate();
  const release = gate();
  const finished = gate();
  const downloads: string[] = [];
  page.on("download", (download) =>
    downloads.push(download.suggestedFilename()),
  );
  await app(page, async (route) => {
    started.resolve();
    await release.promise;
    try {
      await respond(route, exported(companies[0].id));
    } finally {
      finished.resolve();
    }
  });
  await button(page).click();
  await started.promise;
  await expect(button(page)).toBeDisabled();
  await page.getByRole("button", { name: "Sair", exact: true }).click();
  await expect(
    page.getByRole("button", { name: "Entrar na agenda", exact: true }),
  ).toBeVisible();
  release.resolve();
  await finished.promise;
  await expect
    .poll(async () => (await log(page)).delivered)
    .toEqual([endpoint(companies[0].id)]);
  await expect(panel(page)).toHaveCount(0);
  expect((await log(page)).blobs).toEqual([]);
  expect(downloads).toEqual([]);
});

test("resposta de outra empresa é recusada sem download e permite nova tentativa", async ({
  page,
}, testInfo) => {
  let requests = 0;
  await app(page, async (route) => {
    requests++;
    await respond(route, exported(companies[requests === 1 ? 1 : 0].id));
  });
  await button(page).click();
  await expect(panel(page).getByRole("alert")).toContainText(
    "Não foi possível confirmar os dados desta empresa",
  );
  expect((await log(page)).blobs).toEqual([]);
  const downloadEvent = page.waitForEvent("download");
  await panel(page)
    .getByRole("button", { name: "Tentar novamente", exact: true })
    .click();
  const download = await downloadEvent;
  const filename = testInfo.outputPath("company-verified-export.json");
  await download.saveAs(filename);
  expect(JSON.parse(await readFile(filename, "utf8"))).toEqual(
    exported(companies[0].id),
  );
  await expect(panel(page).getByRole("alert")).toHaveCount(0);
});

test("gestão delegada do catálogo não concede exportação empresarial", async ({
  page,
}) => {
  let requests = 0;
  await app(page, async (route) => {
    requests++;
    await respond(route, exported(companies[0].id));
  });
  await page
    .getByRole("combobox", { name: "Empresa", exact: true })
    .selectOption(companies[2].id);
  await expect(
    page.getByRole("heading", {
      name: "Configurações da empresa",
      exact: true,
    }),
  ).toBeVisible();
  await expect(
    page.getByRole("combobox", { name: "Modelo do catálogo", exact: true }),
  ).toBeEnabled();
  await expect(panel(page)).toHaveCount(0);
  expect(requests).toBe(0);
});
