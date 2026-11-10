import {
  test,
  expect,
  type APIRequestContext,
  type Route,
} from "@playwright/test";
import { readFileSync } from "node:fs";
import { authenticateQaActor } from "./qa-session";

const manifestPath = process.env.QA_ENV_FILE;
if (!manifestPath) throw new Error("A jornada exige manifesto sintético QA.");
const env = JSON.parse(readFileSync(manifestPath, "utf8")) as {
  uiUrl: string;
  apiUrl: string;
  container: string;
  agendaAiEnabled: boolean;
  companyId: string;
  accounts: {
    staff: { email: string; password: string };
    provider: { email: string; password: string };
  };
};
for (const address of [env.uiUrl, env.apiUrl]) {
  const url = new URL(address);
  if (
    !["127.0.0.1", "localhost", "[::1]"].includes(url.hostname) ||
    !["http:", "https:"].includes(url.protocol) ||
    url.username ||
    url.password
  )
    throw new Error("Use somente API e UI loopback de QA.");
}
if (
  !env.container.startsWith("agendamentos-ui-qa-") ||
  env.agendaAiEnabled !== false
)
  throw new Error("Use banco descartável sintético com IA desligada.");

const auditPath = "/api/v2/particular/auditoria";
type AuditEntry = {
  id: string;
  autorId: string | null;
  autor: string;
  acao: string;
  recursoTipo: string;
  recursoId: string;
  ocorridoEm: string;
};
type AuditPage = {
  scope: "personal-operational";
  timeZoneId: string;
  queriedAtUtc: string;
  items: AuditEntry[];
  nextCursor: string | null;
};

function gate() {
  let resolve!: () => void;
  const promise = new Promise<void>((done) => {
    resolve = done;
  });
  return { promise, resolve };
}

async function inventory(
  request: APIRequestContext,
  headers: Record<string, string>,
) {
  const items: AuditEntry[] = [];
  let cursor: string | null = null;
  let pages = 0;
  do {
    const params = new URLSearchParams({ limit: "100" });
    if (cursor) params.set("cursor", cursor);
    const response = await request.get(`${env.apiUrl}${auditPath}?${params}`, {
      headers,
    });
    expect(response.status()).toBe(200);
    expect(response.headers()["cache-control"]).toContain("no-store");
    const result = (await response.json()) as AuditPage;
    expect(result.scope).toBe("personal-operational");
    expect(Number.isFinite(Date.parse(result.queriedAtUtc))).toBe(true);
    items.push(...result.items);
    cursor = result.nextCursor;
    pages += 1;
    expect(pages).toBeLessThan(20);
  } while (cursor);
  expect(new Set(items.map((item) => item.id)).size).toBe(items.length);
  return { items, pages };
}

for (const width of [1440, 390]) {
  test(`auditoria particular real: paginação, erro recuperável e isolamento em ${width}px`, async ({
    page,
    request,
  }, testInfo) => {
    await page.setViewportSize({ width, height: 1000 });
    await page.goto(env.uiUrl + "/#/agenda");
    await page
      .getByLabel("E-mail", { exact: true })
      .fill(env.accounts.staff.email);
    await page
      .getByLabel("Senha", { exact: true })
      .fill(env.accounts.staff.password);
    const loginQuery = page.waitForResponse(
      (response) => new URL(response.url()).pathname === "/api/auth/login",
    );
    await page
      .getByRole("button", { name: "Entrar na agenda", exact: true })
      .click();
    const session = (await (await loginQuery).json()) as {
      accessToken: string;
      usuario: { id: string; nome: string };
    };
    await expect(
      page.getByRole("heading", { name: "Calendário de atendimentos" }),
    ).toBeVisible();
    const provider = await authenticateQaActor(env, "provider");
    const headers = {
      Authorization: `Bearer ${session.accessToken}`,
      "X-Agenda-Request": "1",
    };
    const providerHeaders = {
      Authorization: `Bearer ${provider.accessToken}`,
      "X-Agenda-Request": "1",
    };
    const run = `${Date.now().toString(36)}-${width}`;
    const customerName = `Cliente sintético auditoria ${run}`;
    const customerEmail = `auditoria-${run}@example.test`;
    const customerResponse = await request.post(
      env.apiUrl + "/api/v2/particular/clientes",
      {
        headers,
        data: {
          name: customerName,
          email: customerEmail,
          mobile: "00000000002",
        },
      },
    );
    expect(customerResponse.status()).toBe(201);
    const customer = (await customerResponse.json()) as { id: string };
    const serviceName = `Serviço sintético auditoria ${run}`;
    const serviceResponse = await request.post(
      env.apiUrl + "/api/v2/particular/servicos",
      { headers, data: { name: serviceName, durationMinutes: 30, price: 50 } },
    );
    expect(serviceResponse.status()).toBe(201);
    const service = (await serviceResponse.json()) as { id: string };
    for (let index = 1; index <= 101; index += 1) {
      const response = await request.put(
        `${env.apiUrl}/api/v2/particular/servicos/${service.id}`,
        {
          headers,
          data: {
            name: `${serviceName} ${index}`,
            durationMinutes: 30,
            price: 50 + index,
            active: index !== 101,
          },
        },
      );
      expect(response.status()).toBe(200);
    }
    const otherServiceResponse = await request.post(
      env.apiUrl + "/api/v2/particular/servicos",
      {
        headers: providerHeaders,
        data: { name: `Serviço alheio ${run}`, durationMinutes: 30, price: 50 },
      },
    );
    expect(otherServiceResponse.status()).toBe(201);
    const otherService = (await otherServiceResponse.json()) as { id: string };
    const companyServiceResponse = await request.post(
      `${env.apiUrl}/api/v2/empresas/${env.companyId}/servicos`,
      {
        headers,
        data: {
          name: `Serviço empresarial ${run}`,
          durationMinutes: 30,
          price: 50,
        },
      },
    );
    expect(companyServiceResponse.status()).toBe(201);
    const companyService = (await companyServiceResponse.json()) as {
      id: string;
    };

    const before = await inventory(request, headers);
    expect(before.items.length).toBeGreaterThan(100);
    expect(before.pages).toBeGreaterThan(1);
    expect(
      before.items.filter((item) => item.recursoId === service.id),
    ).toHaveLength(102);
    expect(before.items).toEqual(
      expect.arrayContaining([
        expect.objectContaining({
          acao: "ClienteContextual.Criado",
          recursoId: customer.id,
        }),
      ]),
    );
    for (const item of before.items) {
      expect(Object.keys(item).sort()).toEqual([
        "acao",
        "autor",
        "autorId",
        "id",
        "ocorridoEm",
        "recursoId",
        "recursoTipo",
      ]);
      expect(item.autorId === null || item.autorId === session.usuario.id).toBe(
        true,
      );
      expect(item.recursoId).not.toBe(otherService.id);
      expect(item.recursoId).not.toBe(companyService.id);
      expect(item.acao).not.toMatch(/^(Conta|Empresa|Espaco|ConviteEmpresa)/);
    }
    const providerBefore = await inventory(request, providerHeaders);
    expect(providerBefore.items).toEqual(
      expect.arrayContaining([
        expect.objectContaining({ recursoId: otherService.id }),
      ]),
    );
    expect(
      providerBefore.items.some((item) => item.recursoId === service.id),
    ).toBe(false);

    const writes: string[] = [];
    const auditRequests: string[] = [];
    const observe = (pending: import("@playwright/test").Request) => {
      const url = new URL(pending.url());
      if (
        url.pathname.startsWith("/api/") &&
        !["GET", "HEAD", "OPTIONS"].includes(pending.method())
      )
        writes.push(`${pending.method()} ${url.pathname}`);
      if (url.pathname === auditPath) auditRequests.push(pending.method());
    };
    page.on("request", observe);
    await page.getByRole("link", { name: "Minha conta", exact: true }).click();
    const panel = page.getByRole("region", { name: "Auditoria particular" });
    await expect(panel).toBeVisible();
    await expect(panel.locator("article")).toHaveCount(0);
    expect(auditRequests).toEqual([]);
    await expect(panel).toContainText(
      "Auditoria empresarial, gestão de contas",
    );
    const firstQuery = page.waitForResponse(
      (response) => new URL(response.url()).pathname === auditPath,
    );
    await panel.getByRole("button", { name: "Consultar auditoria" }).click();
    const firstResponse = await firstQuery;
    expect(firstResponse.status()).toBe(200);
    expect(firstResponse.headers()["cache-control"]).toContain("no-store");
    const first = (await firstResponse.json()) as AuditPage;
    expect(first.items).toEqual(before.items.slice(0, 50));
    expect(first.nextCursor).not.toBeNull();
    await expect(panel.locator("article")).toHaveCount(50);
    await expect(panel).toContainText(first.timeZoneId);
    await expect(panel).toContainText(session.usuario.nome);
    await expect(
      panel.getByRole("heading", { name: "Serviço atualizado", exact: true }),
    ).toHaveCount(50);

    await page.route(`**${auditPath}?**`, async (route) => {
      const url = new URL(route.request().url());
      url.searchParams.set("cursor", "cursor-invalido-qa");
      await route.continue({ url: url.toString() });
    });
    const failedQuery = page.waitForResponse(
      (response) => new URL(response.url()).pathname === auditPath,
    );
    await panel.getByRole("button", { name: "Mostrar mais" }).click();
    const failedResponse = await failedQuery;
    expect(failedResponse.status()).toBe(400);
    const failure = (await failedResponse.json()) as { mensagem: string };
    await expect(panel.getByRole("alert")).toContainText(failure.mensagem);
    await expect(panel.locator("article")).toHaveCount(50);
    await expect(
      page.getByRole("button", { name: "Alterar senha" }),
    ).toBeEnabled();
    await page.unroute(`**${auditPath}?**`);
    const retryQuery = page.waitForResponse(
      (response) => new URL(response.url()).pathname === auditPath,
    );
    await panel.getByRole("button", { name: "Tentar novamente" }).click();
    const retryResponse = await retryQuery;
    expect(retryResponse.status()).toBe(200);
    const second = (await retryResponse.json()) as AuditPage;
    await expect(panel.getByRole("alert")).toHaveCount(0);
    let shown = 50 + second.items.length;
    let cursor = second.nextCursor;
    await expect(panel.locator("article")).toHaveCount(shown);
    while (cursor) {
      const moreQuery = page.waitForResponse(
        (response) => new URL(response.url()).pathname === auditPath,
      );
      await panel.getByRole("button", { name: "Mostrar mais" }).click();
      const response = await moreQuery;
      expect(response.status()).toBe(200);
      const result = (await response.json()) as AuditPage;
      shown += result.items.length;
      cursor = result.nextCursor;
      await expect(panel.locator("article")).toHaveCount(shown);
    }
    expect(shown).toBe(before.items.length);
    await expect(panel).toContainText(
      "Todos os registros disponíveis foram consultados.",
    );
    await expect(panel).toContainText(customer.id.slice(0, 8));
    await expect(panel).not.toContainText(customerName);
    await expect(panel).not.toContainText(customerEmail);
    await expect(panel).not.toContainText(serviceName);
    await expect(panel).not.toContainText(env.accounts.staff.email);
    await expect(panel).not.toContainText(otherService.id.slice(0, 8));
    await expect(panel).not.toContainText(companyService.id.slice(0, 8));
    await expect(
      panel.getByRole("button", { name: /Editar|Excluir|Cancelar/ }),
    ).toHaveCount(0);
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    ).toBe(true);
    expect(
      await page.evaluate(() => ({
        local: Object.keys(localStorage),
        session: Object.keys(sessionStorage),
      })),
    ).toEqual({ local: [], session: [] });
    await page.evaluate(() => {
      if (document.activeElement instanceof HTMLElement)
        document.activeElement.blur();
      window.scrollTo(0, 0);
    });
    await page.screenshot({
      path: testInfo.outputPath(`personal-audit-real-${width}.png`),
      fullPage: true,
      animations: "disabled",
    });

    const reloadQuery = page.waitForResponse(
      (response) => new URL(response.url()).pathname === auditPath,
    );
    await panel.getByRole("button", { name: "Atualizar auditoria" }).click();
    const reload = await reloadQuery;
    expect(reload.status()).toBe(200);
    expect(((await reload.json()) as AuditPage).items).toEqual(first.items);
    await expect(panel.locator("article")).toHaveCount(50);
    const after = await inventory(request, headers);
    expect(after.items).toEqual(before.items);
    expect(writes).toEqual([]);
    expect(auditRequests.every((method) => method === "GET")).toBe(true);
    page.off("request", observe);

    const started = gate();
    const release = gate();
    const completed = gate();
    const delayed = async (route: Route) => {
      const response = await route.fetch();
      expect(response.status()).toBe(200);
      expect(((await response.json()) as AuditPage).items).toEqual(first.items);
      started.resolve();
      await release.promise;
      try {
        await route.fulfill({ response });
      } finally {
        completed.resolve();
      }
    };
    await page.route(`**${auditPath}?**`, delayed);
    await panel.getByRole("button", { name: "Atualizar auditoria" }).click();
    await started.promise;
    await expect(panel.getByRole("status")).toContainText(
      "Consultando registros",
    );
    await expect(panel.locator("article")).toHaveCount(0);
    await page.getByRole("button", { name: "Sair", exact: true }).click();
    await expect(
      page.getByRole("button", { name: "Entrar na agenda", exact: true }),
    ).toBeVisible();
    await expect(panel).toHaveCount(0);
    await page
      .getByLabel("E-mail", { exact: true })
      .fill(env.accounts.provider.email);
    await page
      .getByLabel("Senha", { exact: true })
      .fill(env.accounts.provider.password);
    await page
      .getByRole("button", { name: "Entrar na agenda", exact: true })
      .click();
    await expect(
      page.getByRole("heading", { name: "Minha conta", exact: true }),
    ).toBeVisible();
    await expect(panel.locator("article")).toHaveCount(0);
    release.resolve();
    await completed.promise;
    await page.unroute(`**${auditPath}?**`, delayed);
    await expect(panel.locator("article")).toHaveCount(0);
    await expect(panel.getByRole("status")).toHaveCount(0);
    const otherQuery = page.waitForResponse(
      (response) => new URL(response.url()).pathname === auditPath,
    );
    await panel.getByRole("button", { name: "Consultar auditoria" }).click();
    const otherResponse = await otherQuery;
    expect(otherResponse.status()).toBe(200);
    const other = (await otherResponse.json()) as AuditPage;
    expect(other.items.some((item) => item.recursoId === service.id)).toBe(
      false,
    );
    expect(other.items.some((item) => item.recursoId === otherService.id)).toBe(
      true,
    );
    await expect(panel).toContainText(provider.usuario.nome);
    await expect(panel).not.toContainText(service.id.slice(0, 8));
    await expect(panel).not.toContainText(session.usuario.nome);
    await testInfo.attach("personal-audit-real-evidence", {
      contentType: "application/json",
      body: JSON.stringify({
        width,
        records: shown,
        inventoryPages: before.pages,
        errorStatus: 400,
        readonly: writes.length === 0,
        accountIsolation: true,
        staleResponseIgnored: true,
      }),
    });
  });
}
