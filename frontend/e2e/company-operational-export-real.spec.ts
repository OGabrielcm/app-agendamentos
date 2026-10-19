import { test, expect, type APIResponse, type Page } from "@playwright/test";
import { execFileSync } from "node:child_process";
import { readFileSync } from "node:fs";
import { readFile } from "node:fs/promises";
import { authenticateQaActor, openQaSession } from "./qa-session";

const manifest = process.env.QA_ENV_FILE;
if (!manifest) throw new Error("A jornada exige manifesto sintético QA.");
const env = JSON.parse(readFileSync(manifest, "utf8")) as {
  uiUrl: string;
  apiUrl: string;
  container: string;
  agendaAiEnabled: boolean;
  companyId: string;
  companyBookingId: string;
  personalBookingId: string;
  professionalId: string;
  accounts: {
    staff: { email: string; password: string };
    provider: { email: string; password: string };
  };
};

type ExportDocument = {
  schemaVersion: number;
  exportedAtUtc: string;
  scope: string;
  excludedScopes: string[];
  company: { id: string; name: string; currentOwnerId: string };
  settings: Record<string, unknown>;
  people: { id: string; professionalName: string }[];
  customers: {
    id: string;
    name: string;
    email: string;
    mobile: string;
    active: boolean;
    registeredById: string;
    identityCustomerId: string;
  }[];
  bookings: { id: string; price: number; serviceName: string }[];
  [collection: string]: unknown;
};
const fields: Record<string, string[]> = {
  people: ["id", "professionalName"],
  spaces: ["id", "name", "active"],
  memberships: ["id", "userId", "role", "status", "acceptedInvitationId"],
  permissions: [
    "membershipId",
    "function",
    "allowed",
    "grantedById",
    "grantedAtUtc",
  ],
  invitations: [
    "id",
    "inviteeId",
    "role",
    "status",
    "createdAtUtc",
    "expiresAtUtc",
    "resolvedAtUtc",
    "replacesInvitationId",
  ],
  contractedPeriods: [
    "id",
    "invitationId",
    "spaceId",
    "dayOfWeek",
    "startsAt",
    "endsAt",
  ],
  membershipExits: [
    "id",
    "membershipId",
    "desiredExitDate",
    "status",
    "requestedAtUtc",
    "decidedAtUtc",
    "decidedById",
    "completedAtUtc",
  ],
  customers: [
    "id",
    "name",
    "email",
    "mobile",
    "active",
    "registeredById",
    "identityCustomerId",
  ],
  services: [
    "id",
    "professionalOwnerId",
    "name",
    "durationMinutes",
    "price",
    "active",
  ],
  bookings: [
    "id",
    "professionalId",
    "spaceId",
    "customerId",
    "serviceId",
    "serviceName",
    "durationMinutes",
    "price",
    "date",
    "startTime",
    "endTime",
    "startsAtUtc",
    "endsAtUtc",
    "status",
    "createdAtUtc",
    "cancelledAtUtc",
    "lateCancellation",
    "cancelledByCustomer",
    "allowCustomerOverlap",
    "seriesId",
    "seriesIndex",
  ],
  series: ["id", "bookingIds"],
  proposals: [
    "id",
    "bookingId",
    "customerId",
    "professionalId",
    "spaceId",
    "originalProfessionalId",
    "originalSpaceId",
    "originalDate",
    "originalStartTime",
    "originalEndTime",
    "originalStartsAtUtc",
    "originalEndsAtUtc",
    "date",
    "startTime",
    "endTime",
    "startsAtUtc",
    "endsAtUtc",
    "status",
    "createdAtUtc",
    "expiresAtUtc",
    "decidedAtUtc",
  ],
  customerReviews: [
    "id",
    "firstCustomerId",
    "secondCustomerId",
    "emailMatches",
    "mobileMatches",
    "status",
    "createdAtUtc",
    "initialDetectedById",
    "decidedAtUtc",
    "decidedById",
    "survivorCustomerId",
    "nameSourceCustomerId",
    "emailSourceCustomerId",
    "mobileSourceCustomerId",
    "activeSourceCustomerId",
  ],
  communications: [
    "id",
    "bookingId",
    "seriesId",
    "proposalId",
    "customerId",
    "kind",
    "status",
    "dueAtUtc",
    "nextAttemptAtUtc",
    "bookingStartsAtUtc",
    "attemptCount",
    "manualRetryCount",
    "createdAtUtc",
    "capturedAtUtc",
  ],
  communicationCaptures: ["jobId", "capturedAtUtc"],
};
const headers = (token: string) => ({
  Authorization: `Bearer ${token}`,
  "X-Agenda-Request": "1",
});
const endpoint = (companyId: string) =>
  `/api/v2/empresas/${companyId}/exportacao-operacional`;
const panel = (page: Page) =>
  page.getByRole("region", {
    name: "Exportar dados operacionais da empresa",
    exact: true,
  });

function checkHeaders(response: APIResponse) {
  expect(response.headers()["cache-control"]).toContain("no-store");
  expect(response.headers().pragma).toBe("no-cache");
}

function checkDocument(data: ExportDocument, companyId: string) {
  expect(Object.keys(data).sort()).toEqual(
    [
      "schemaVersion",
      "exportedAtUtc",
      "scope",
      "excludedScopes",
      "company",
      "settings",
      ...Object.keys(fields),
    ].sort(),
  );
  expect(data.schemaVersion).toBe(2);
  expect(data.scope).toBe("company-operational-basic");
  expect(Number.isFinite(Date.parse(data.exportedAtUtc))).toBe(true);
  expect(data.excludedScopes).toEqual([
    "financial",
    "personal-account",
    "company-audit",
    "professional-historical-audit",
  ]);
  expect(data.company.id).toBe(companyId);
  expect(Object.keys(data.company).sort()).toEqual(
    ["id", "name", "currentOwnerId"].sort(),
  );
  expect(Object.keys(data.settings).sort()).toEqual(
    [
      "timeZoneId",
      "spaceLimit",
      "catalogMode",
      "allowCustomerOverlap",
      "cancellationNoticeHours",
      "pilotActive",
      "operationEnabled",
    ].sort(),
  );
  for (const [collection, allowed] of Object.entries(fields)) {
    const items = data[collection] as Record<string, unknown>[];
    expect(Array.isArray(items)).toBe(true);
    for (const item of items)
      expect(Object.keys(item).sort()).toEqual([...allowed].sort());
  }
  for (const customer of data.customers)
    expect(customer.identityCustomerId).toMatch(
      /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i,
    );
  for (const review of data.customerReviews as {
    status: string;
    survivorCustomerId: string | null;
    nameSourceCustomerId: string | null;
    emailSourceCustomerId: string | null;
    mobileSourceCustomerId: string | null;
    activeSourceCustomerId: string | null;
  }[]) {
    const choices = [
      review.survivorCustomerId,
      review.nameSourceCustomerId,
      review.emailSourceCustomerId,
      review.mobileSourceCustomerId,
      review.activeSourceCustomerId,
    ];
    if (review.status === "Merged")
      for (const choice of choices) expect(choice).not.toBeNull();
    else expect(choices).toEqual([null, null, null, null, null]);
  }
  const text = JSON.stringify(data).toLowerCase();
  for (const account of Object.values(env.accounts)) {
    expect(text.includes(account.email.toLowerCase())).toBe(false);
    expect(text.includes(account.password.toLowerCase())).toBe(false);
  }
  expect(text.includes(env.personalBookingId)).toBe(false);
}

function uuid(value: string) {
  if (
    !/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(
      value,
    )
  )
    throw new Error("A alteração sintética exige IDs UUID válidos.");
  return value;
}

function qaSql(sql: string) {
  if (!/^agendamentos-ui-qa-[a-zA-Z0-9_-]+$/.test(env.container))
    throw new Error("A alteração aceita somente o banco descartável de QA.");
  execFileSync(
    "docker",
    [
      "exec",
      env.container,
      "psql",
      "-U",
      "agendamentos",
      "-d",
      "agendamentos",
      "-v",
      "ON_ERROR_STOP=1",
      "-c",
      sql,
    ],
    { stdio: "pipe" },
  );
}

function setCustomerAuthor(
  customerId: string,
  companyId: string,
  authorId: string,
) {
  qaSql(
    `UPDATE "ClientesContextuais" SET "RegisteredById" = '${uuid(authorId)}' WHERE "Id" = '${uuid(customerId)}' AND "CompanyId" = '${uuid(companyId)}';`,
  );
}

function setCompanyPilot(companyId: string, ownerId: string, enabled: boolean) {
  qaSql(
    `UPDATE "Empresas" SET "PilotoAtivo" = ${enabled} WHERE "Id" = '${uuid(companyId)}' AND "ProprietarioId" = '${uuid(ownerId)}';`,
  );
}

for (const width of [1440, 390]) {
  test(`download empresarial por clique explícito com API/PostgreSQL reais em ${width}px`, async ({
    page,
    request,
  }, testInfo) => {
    await page.setViewportSize({ width, height: 1000 });
    const session = await openQaSession(page, env, "/agenda");
    const authorization = headers(session.accessToken);
    const path = endpoint(env.companyId);
    const baselineResponse = await request.get(env.apiUrl + path, {
      headers: authorization,
    });
    expect(baselineResponse.status()).toBe(200);
    checkHeaders(baselineResponse);
    const baseline = (await baselineResponse.json()) as ExportDocument;
    checkDocument(baseline, env.companyId);
    expect(baseline.company.currentOwnerId).toBe(session.usuario.id);
    expect(baseline.bookings).toContainEqual(
      expect.objectContaining({
        id: env.companyBookingId,
        price: 60,
        serviceName: "Consulta empresa QA",
      }),
    );
    expect(baseline.customers).toContainEqual(
      expect.objectContaining({
        name: "Cliente empresa QA",
        email: "cliente-empresa-qa@example.test",
        mobile: "00000000001",
      }),
    );
    expect(baseline.people).toContainEqual(
      expect.objectContaining({ id: env.professionalId }),
    );
    const auditPath = `/api/v2/empresas/${env.companyId}/auditoria?limit=100`;
    const auditResponse = await request.get(env.apiUrl + auditPath, {
      headers: authorization,
    });
    expect(auditResponse.status()).toBe(200);
    const beforeAudit = await auditResponse.json();
    const exportRequests: string[] = [];
    const authenticatedRequests: Promise<boolean>[] = [];
    const writes: string[] = [];
    page.on("request", (pending) => {
      const url = new URL(pending.url());
      if (url.pathname === path) {
        exportRequests.push(pending.method());
        expect(url.search).toBe("");
        authenticatedRequests.push(
          pending
            .allHeaders()
            .then((headers) =>
              Boolean(
                headers.authorization?.startsWith("Bearer ") ||
                  headers.cookie?.includes("AgendaSession="),
              ),
            ),
        );
      }
      if (
        url.pathname.startsWith("/api/") &&
        !["GET", "HEAD", "OPTIONS"].includes(pending.method())
      )
        writes.push(`${pending.method()} ${url.pathname}`);
    });
    await page.getByRole("link", { name: "Empresas", exact: true }).click();
    await page
      .getByRole("combobox", { name: "Empresa", exact: true })
      .selectOption(env.companyId);
    const button = panel(page).getByRole("button", {
      name: "Baixar dados operacionais da empresa",
      exact: true,
    });
    await expect(button).toBeEnabled();
    await expect(panel(page)).toContainText(
      "contatos cadastrados dos clientes da empresa",
    );
    await expect(panel(page)).toContainText(
      "dados financeiros não estão incluídos",
    );
    expect(exportRequests).toEqual([]);
    const downloadEvent = page.waitForEvent("download");
    const responseEvent = page.waitForResponse(
      (response) => new URL(response.url()).pathname === path,
    );
    await button.click();
    const response = await responseEvent;
    expect(response.status()).toBe(200);
    expect(response.headers()["cache-control"]).toContain("no-store");
    expect(response.headers().pragma).toBe("no-cache");
    expect(response.headers()["content-type"]).toContain("application/json");
    expect(response.headers()["content-disposition"]).toContain(
      "dados-operacionais-empresa.json",
    );
    const download = await downloadEvent;
    expect(download.suggestedFilename()).toBe(
      "dados-operacionais-empresa.json",
    );
    const filename = testInfo.outputPath(`company-export-${width}.json`);
    await download.saveAs(filename);
    const downloaded = JSON.parse(
      await readFile(filename, "utf8"),
    ) as ExportDocument;
    checkDocument(downloaded, env.companyId);
    expect(downloaded).toEqual(await response.json());
    const { exportedAtUtc: baselineTime, ...baselineData } = baseline;
    const { exportedAtUtc: downloadedTime, ...downloadedData } = downloaded;
    expect(Number.isFinite(Date.parse(baselineTime))).toBe(true);
    expect(Number.isFinite(Date.parse(downloadedTime))).toBe(true);
    expect(downloadedData).toEqual(baselineData);
    await expect(button).toBeEnabled();
    await expect(panel(page).getByRole("alert")).toHaveCount(0);
    const afterAudit = await request.get(env.apiUrl + auditPath, {
      headers: authorization,
    });
    expect(afterAudit.status()).toBe(200);
    expect((await afterAudit.json()).items).toEqual(beforeAudit.items);
    expect(exportRequests).toEqual(["GET"]);
    expect(await Promise.all(authenticatedRequests)).toEqual([true]);
    expect(writes).toEqual([]);
    const stored = await page.evaluate(() =>
      JSON.stringify({
        local: { ...localStorage },
        session: { ...sessionStorage },
      }),
    );
    expect(stored.includes(session.accessToken)).toBe(false);
    expect(stored.includes("cliente-empresa-qa@example.test")).toBe(false);
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    ).toBe(true);
    await page.screenshot({
      path: testInfo.outputPath(`company-export-${width}.png`),
      fullPage: true,
      animations: "disabled",
    });
  });
}

test("profissional real não recebe botão e a API oculta a exportação empresarial", async ({
  page,
  request,
}) => {
  const provider = await authenticateQaActor(env, "provider");
  const path = endpoint(env.companyId);
  for (const authorization of [undefined, headers(provider.accessToken)]) {
    const response = await request.get(env.apiUrl + path, {
      headers: authorization,
    });
    expect(response.status()).toBe(authorization ? 404 : 401);
    checkHeaders(response);
    expect(response.headers()["content-disposition"]).toBeUndefined();
  }
  const unknown = await request.get(
    env.apiUrl + endpoint("11111111-1111-1111-1111-111111111111"),
    { headers: headers(provider.accessToken) },
  );
  expect(unknown.status()).toBe(404);
  checkHeaders(unknown);
  await page.setViewportSize({ width: 390, height: 1000 });
  await page.context().addCookies(provider.cookies);
  const exportRequests: string[] = [];
  page.on("request", (pending) => {
    if (new URL(pending.url()).pathname === path)
      exportRequests.push(pending.method());
  });
  await page.goto(`${env.uiUrl}/#/empresas`);
  await page
    .getByRole("combobox", { name: "Empresa", exact: true })
    .selectOption(env.companyId);
  await expect(
    page.getByRole("heading", {
      name: "Empresa demonstração QA",
      exact: true,
      level: 2,
    }),
  ).toBeVisible();
  await expect(panel(page)).toHaveCount(0);
  await expect(
    page.getByRole("button", {
      name: "Baixar dados operacionais da empresa",
      exact: true,
    }),
  ).toHaveCount(0);
  expect(exportRequests).toEqual([]);
});

test("409 real não baixa arquivo e retry recupera empresa sem assinatura ou piloto", async ({
  page,
  request,
}, testInfo) => {
  const staff = await authenticateQaActor(env);
  const provider = await authenticateQaActor(env, "provider");
  const authorization = headers(staff.accessToken);
  const run = Date.now().toString(36);
  const created = await request.post(`${env.apiUrl}/api/v2/empresas`, {
    headers: authorization,
    data: { nome: `Empresa sintética exportação ${run}` },
  });
  expect(created.status()).toBe(201);
  const company = (await created.json()) as { id: string };
  let customerResponse: APIResponse;
  try {
    setCompanyPilot(company.id, staff.usuario.id, true);
    customerResponse = await request.post(
      `${env.apiUrl}/api/v2/empresas/${company.id}/clientes`,
      {
        headers: authorization,
        data: {
          name: `Cliente sintético exportação ${run}`,
          email: `exportacao-${run}@example.test`,
          mobile: "00000000002",
        },
      },
    );
  } finally {
    setCompanyPilot(company.id, staff.usuario.id, false);
  }
  expect(customerResponse.status()).toBe(201);
  const customer = (await customerResponse.json()) as { id: string };
  await page.context().addCookies(staff.cookies);
  await page.goto(`${env.uiUrl}/#/empresas`);
  await page
    .getByRole("combobox", { name: "Empresa", exact: true })
    .selectOption(company.id);
  await expect(
    page.getByText("Empresa sem operação habilitada", { exact: true }),
  ).toBeVisible();
  const button = panel(page).getByRole("button", {
    name: "Baixar dados operacionais da empresa",
    exact: true,
  });
  await expect(button).toBeEnabled();
  const downloads: string[] = [];
  page.on("download", (download) =>
    downloads.push(download.suggestedFilename()),
  );
  const path = endpoint(company.id);
  try {
    setCustomerAuthor(customer.id, company.id, provider.usuario.id);
    const responseEvent = page.waitForResponse(
      (response) => new URL(response.url()).pathname === path,
    );
    await button.click();
    const response = await responseEvent;
    expect(response.status()).toBe(409);
    expect((await response.json()).codigo).toBe(
      "EXPORTACAO_DADOS_INCONSISTENTES",
    );
    expect(response.headers()["cache-control"]).toContain("no-store");
    expect(response.headers().pragma).toBe("no-cache");
    expect(response.headers()["content-disposition"]).toBeUndefined();
    await expect(panel(page).getByRole("alert")).toBeVisible();
    await expect(button).toBeEnabled();
    expect(downloads).toEqual([]);
  } finally {
    setCustomerAuthor(customer.id, company.id, staff.usuario.id);
  }
  const downloadEvent = page.waitForEvent("download");
  const recovered = page.waitForResponse(
    (response) => new URL(response.url()).pathname === path,
  );
  await panel(page)
    .getByRole("button", { name: "Tentar novamente", exact: true })
    .click();
  expect((await recovered).status()).toBe(200);
  const download = await downloadEvent;
  const filename = testInfo.outputPath("company-export-recovered.json");
  await download.saveAs(filename);
  const data = JSON.parse(await readFile(filename, "utf8")) as ExportDocument;
  checkDocument(data, company.id);
  expect(data.settings.pilotActive).toBe(false);
  expect(data.settings.operationEnabled).toBe(false);
  expect(data.customers).toContainEqual(
    expect.objectContaining({
      id: customer.id,
      registeredById: staff.usuario.id,
    }),
  );
  await expect(panel(page).getByRole("alert")).toHaveCount(0);
  await expect(button).toBeEnabled();
  expect(downloads).toEqual(["dados-operacionais-empresa.json"]);
});
