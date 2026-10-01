import { test, expect } from "@playwright/test";
import { readFileSync } from "node:fs";

const manifestPath = process.env.QA_ENV_FILE;
if (!manifestPath) throw new Error("A jornada exige manifesto sintético QA.");
const env = JSON.parse(readFileSync(manifestPath, "utf8")) as {
  uiUrl: string;
  apiUrl: string;
  container: string;
  agendaAiEnabled: boolean;
  companyId: string;
  professionalId: string;
  seedDate: string;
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

for (const width of [1440, 390]) {
  test(`prévia M4 readonly com API/PostgreSQL reais em ${width}px`, async ({
    page,
    request,
  }, testInfo) => {
    await page.setViewportSize({ width, height: 1000 });
    await page.goto(env.uiUrl + "/#/empresas");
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
    const base = `/api/v2/empresas/${env.companyId}`;
    const run = `${Date.now().toString(36)}-${width}`;
    const customerName = `Cliente sintético prévia ${run}`;
    const customerResponse = await request.post(
      env.apiUrl + base + "/clientes",
      {
        headers,
        data: {
          name: customerName,
          email: `previa-${run}@example.test`,
          mobile: `859${String(Date.now()).slice(-8)}`,
        },
      },
    );
    expect(customerResponse.status()).toBe(201);
    const customer = (await customerResponse.json()) as { id: string };
    const serviceResponse = await request.post(
      env.apiUrl + base + "/servicos",
      {
        headers,
        data: {
          name: `Snapshot da prévia ${run}`,
          durationMinutes: 30,
          price: 55,
        },
      },
    );
    expect(serviceResponse.status()).toBe(201);
    const service = (await serviceResponse.json()) as { id: string };
    const spaceResponse = await request.get(env.apiUrl + base + "/espacos", {
      headers,
    });
    expect(spaceResponse.status()).toBe(200);
    const space = ((await spaceResponse.json()) as { id: string }[])[0];
    const otherDate = new Date(
      Date.parse(env.seedDate + "T12:00:00Z") + 7 * 86400000,
    )
      .toISOString()
      .slice(0, 10);
    const firstHour = width === 1440 ? 12 : 14;
    const bookingIds: string[] = [];
    for (const [date, hour] of [
      [env.seedDate, firstHour],
      [otherDate, firstHour + 1],
    ] as const) {
      const created = await request.post(env.apiUrl + base + "/agendamentos", {
        headers,
        data: {
          customerId: customer.id,
          serviceId: service.id,
          professionalId: env.professionalId,
          spaceId: space.id,
          date,
          startTime: `${hour}:00`,
        },
      });
      expect(created.status()).toBe(201);
      bookingIds.push(((await created.json()) as { id: string }).id);
    }
    for (const [id, date, hour] of [
      [bookingIds[0], otherDate, firstHour],
      [bookingIds[1], env.seedDate, firstHour + 1],
    ] as const) {
      const proposed = await request.post(
        `${env.apiUrl}${base}/agendamentos/${id}/propostas`,
        { headers, data: { date, startTime: `${hour}:00` } },
      );
      expect(proposed.status()).toBe(201);
    }
    const bookingPath = `${env.apiUrl}${base}/agendamentos?from=${env.seedDate}&to=${otherDate}`;
    const before = await (await request.get(bookingPath, { headers })).json();
    await page
      .getByRole("combobox", { name: "Empresa", exact: true })
      .selectOption(env.companyId);
    await page.getByLabel("Data para consultar fechamento").fill(env.seedDate);
    const previewRequest = page.waitForResponse(
      (response) =>
        new URL(response.url()).pathname === base + "/fechamentos/previa",
    );
    await page
      .getByRole("button", { name: "Consultar prévia da data" })
      .click();
    const response = await previewRequest;
    expect(response.status()).toBe(200);
    const inventory = (await response.json()) as {
      bookings: { id: string; price: number }[];
      bookingProposals: { bookingId: string }[];
      incomingProposals: { bookingId: string }[];
    };
    expect(inventory.bookings.find((x) => x.id === bookingIds[0])?.price).toBe(
      55,
    );
    expect(inventory.bookings.some((x) => x.id === bookingIds[1])).toBe(false);
    expect(
      inventory.bookingProposals.some((x) => x.bookingId === bookingIds[0]),
    ).toBe(true);
    expect(
      inventory.incomingProposals.some((x) => x.bookingId === bookingIds[1]),
    ).toBe(true);
    const panel = page.getByRole("region", {
      name: "Impacto da data consultada",
    });
    await expect(panel).toContainText(customerName);
    await expect(panel).toContainText("Propostas entrando nesta data:");
    await expect(
      page.getByRole("button", { name: /Confirmar.*fechamento/ }),
    ).toHaveCount(0);
    expect(await (await request.get(bookingPath, { headers })).json()).toEqual(
      before,
    );
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    ).toBe(true);
    await page.screenshot({
      path: testInfo.outputPath("company-closure-preview.png"),
      fullPage: true,
    });
  });
}
