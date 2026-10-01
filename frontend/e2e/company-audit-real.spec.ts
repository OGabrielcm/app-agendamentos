import { test, expect } from "@playwright/test";
import { readFileSync } from "node:fs";

const manifestPath = process.env.QA_ENV_FILE;
if (!manifestPath) throw new Error("A jornada exige manifesto sintético QA.");
const env = JSON.parse(readFileSync(manifestPath, "utf8")) as {
  uiUrl: string;
  apiUrl: string;
  container: string;
  agendaAiEnabled: boolean;
  accounts: { staff: { email: string; password: string } };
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

type AuditEntry = {
  id: string;
  autorId: string | null;
  autor: string;
  acao: string;
  motivo: string | null;
  recursoId: string | null;
  ocorridoEm: string;
};
type AuditPage = {
  companyId: string;
  companyName: string;
  timeZoneId: string;
  queriedAtUtc: string;
  items: AuditEntry[];
  nextCursor: string | null;
};

for (const width of [1440, 390]) {
  test(`auditoria readonly com API/PostgreSQL reais em ${width}px`, async ({
    page,
    request,
  }) => {
    await page.setViewportSize({ width, height: 1000 });
    await page.goto(env.uiUrl + "/#/agenda");
    await page
      .getByLabel("E-mail", { exact: true })
      .fill(env.accounts.staff.email);
    await page
      .getByLabel("Senha", { exact: true })
      .fill(env.accounts.staff.password);
    const login = page.waitForResponse(
      (response) => new URL(response.url()).pathname === "/api/auth/login",
    );
    await page
      .getByRole("button", { name: "Entrar na agenda", exact: true })
      .click();
    const session = (await (await login).json()) as { accessToken: string };
    const headers = {
      Authorization: `Bearer ${session.accessToken}`,
      "X-Agenda-Request": "1",
    };
    await expect(
      page.getByRole("heading", { name: "Calendário de atendimentos" }),
    ).toBeVisible();

    const run = `${Date.now().toString(36)}-${width}`;
    const companyName = `Empresa sintética auditoria ${run}`;
    const created = await request.post(env.apiUrl + "/api/v2/empresas", {
      headers,
      data: { nome: companyName },
    });
    expect(created.status()).toBe(201);
    const company = (await created.json()) as { id: string };
    const base = `/api/v2/empresas/${company.id}`;
    const spaceResponse = await request.post(env.apiUrl + base + "/espacos", {
      headers,
      data: { nome: `Espaço sintético auditoria ${run}` },
    });
    expect(spaceResponse.status()).toBe(201);
    const space = (await spaceResponse.json()) as { id: string };
    const auditPath = base + "/auditoria";
    async function inventory() {
      const response = await request.get(
        `${env.apiUrl}${auditPath}?limit=100`,
        { headers },
      );
      expect(response.status()).toBe(200);
      const result = (await response.json()) as AuditPage;
      expect(result.companyId).toBe(company.id);
      expect(result.nextCursor).toBeNull();
      return result;
    }
    const before = await inventory();
    expect(before.items).toHaveLength(2);
    expect(new Set(before.items.map((item) => item.id)).size).toBe(2);
    expect(before.items).toEqual(
      expect.arrayContaining([
        expect.objectContaining({
          acao: "Empresa.Criada",
          recursoId: company.id,
        }),
        expect.objectContaining({
          acao: "Espaco.Criado",
          recursoId: space.id,
        }),
      ]),
    );

    await page.getByRole("link", { name: "Empresas", exact: true }).click();
    await page
      .getByRole("combobox", { name: "Empresa", exact: true })
      .selectOption(company.id);
    const panel = page.getByRole("region", { name: "Auditoria da empresa" });
    await expect(panel).toBeVisible();
    await expect(panel.locator("article")).toHaveCount(0);
    const writes: string[] = [];
    const auditRequests: string[] = [];
    page.on("request", (pending) => {
      const url = new URL(pending.url());
      if (
        url.pathname.startsWith("/api/") &&
        !["GET", "HEAD", "OPTIONS"].includes(pending.method())
      )
        writes.push(`${pending.method()} ${url.pathname}`);
      if (url.pathname === auditPath) auditRequests.push(pending.method());
    });

    for (const button of ["Consultar auditoria", "Atualizar auditoria"]) {
      const queried = page.waitForResponse(
        (response) => new URL(response.url()).pathname === auditPath,
      );
      await panel.getByRole("button", { name: button, exact: true }).click();
      const response = await queried;
      expect(response.request().method()).toBe("GET");
      expect(response.status()).toBe(200);
      expect(response.headers()["cache-control"]).toContain("no-store");
      const result = (await response.json()) as AuditPage;
      expect(result.companyName).toBe(companyName);
      expect(result.items).toEqual(before.items);
      expect(result.nextCursor).toBeNull();
      expect(Number.isFinite(Date.parse(result.queriedAtUtc))).toBe(true);
      await expect(panel.locator("article")).toHaveCount(before.items.length);
      await expect(
        panel.getByRole("heading", { name: "Empresa criada", exact: true }),
      ).toBeVisible();
      await expect(
        panel.getByRole("heading", { name: "Espaço criado", exact: true }),
      ).toBeVisible();
      await expect(panel).toContainText(companyName);
      await expect(panel).toContainText(result.timeZoneId);
      for (const event of before.items) {
        await expect(panel).toContainText(event.autor);
        await expect(panel).toContainText(event.recursoId!.slice(0, 8));
      }
      await expect(panel).toContainText(
        "Todos os registros disponíveis foram consultados.",
      );
      const after = await inventory();
      expect(after.items).toHaveLength(before.items.length);
      expect(after.items.map((item) => item.id)).toEqual(
        before.items.map((item) => item.id),
      );
      expect(after.items).toEqual(before.items);
      expect(writes).toEqual([]);
    }
    expect(auditRequests).toEqual(["GET", "GET"]);
    await expect(
      panel.getByRole("button", { name: /Editar|Excluir/ }),
    ).toHaveCount(0);
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    ).toBe(true);
    await page.screenshot({
      path: `../work/evidence/company-audit-real-${width}.png`,
      fullPage: true,
      animations: "disabled",
    });
  });
}
