import { test, expect } from "@playwright/test";
import { readFileSync } from "node:fs";

const manifestPath = process.env.QA_ENV_FILE;
if (!manifestPath)
  throw new Error("A jornada exige manifesto de QA sintético.");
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
    throw new Error("Use somente a API e UI loopback de QA.");
}
if (
  !env.container.startsWith("agendamentos-ui-qa-") ||
  env.agendaAiEnabled !== false
)
  throw new Error("Use o banco descartável de QA com IA desligada.");

for (const width of [1440, 390]) {
  test(`cancelamento de série com API e PostgreSQL reais em ${width}px`, async ({
    page,
    request,
  }, testInfo) => {
    await page.setViewportSize({ width, height: 1000 });
    const run = `${Date.now().toString(36)}-${width}`;
    const date = new Date(
      Date.now() + (150 + (width === 390 ? 1 : 0)) * 86400000,
    )
      .toISOString()
      .slice(0, 10);
    const dates = [0, 7, 14].map((offset) =>
      new Date(Date.parse(date + "T12:00:00Z") + offset * 86400000)
        .toISOString()
        .slice(0, 10),
    );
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
    const customerResponse = await request.post(
      env.apiUrl + "/api/v2/particular/clientes",
      {
        headers,
        data: {
          name: `Cliente sintético série ${run}`,
          email: `serie-${run}@example.test`,
          mobile: `859${String(Date.now()).slice(-8)}`,
        },
      },
    );
    expect(customerResponse.status()).toBe(201);
    const customer = (await customerResponse.json()) as { id: string };
    const serviceResponse = await request.post(
      env.apiUrl + "/api/v2/particular/servicos",
      {
        headers,
        data: {
          name: `Consulta sintética série ${run}`,
          durationMinutes: 30,
          price: 55,
        },
      },
    );
    expect(serviceResponse.status()).toBe(201);
    const service = (await serviceResponse.json()) as { id: string };
    const base = "/api/v2/particular/agendamentos";
    const created = await request.post(env.apiUrl + base + "/serie", {
      headers,
      data: {
        customerId: customer.id,
        serviceId: service.id,
        occurrences: dates.map((date) => ({
          date,
          startTime: width === 1440 ? "19:00" : "20:00",
        })),
      },
    });
    expect(created.status()).toBe(201);
    const series = (await created.json()) as { bookings: { id: string }[] };
    await page.getByLabel("Data de referência").fill(dates[1]);
    await page.getByRole("button", { name: "Dia", exact: true }).click();
    await page.getByRole("button", { name: "Atualizar", exact: true }).click();
    await page
      .getByRole("button", { name: "Cancelar este e os próximos" })
      .click();
    const panel = page.getByRole("region", {
      name: "Prévia do cancelamento da série",
    });
    await expect(panel.getByRole("listitem")).toHaveCount(2);
    await expect(panel).toContainText("R$");
    await page.screenshot({
      path: testInfo.outputPath("series-preview.png"),
      fullPage: true,
    });
    const confirmation = page.waitForResponse(
      (response) =>
        new URL(response.url()).pathname ===
          `${base}/${series.bookings[1].id}/serie/cancelamento` &&
        response.request().method() === "POST",
    );
    await page
      .getByRole("button", { name: "Confirmar cancelamento da série" })
      .click();
    expect((await confirmation).status()).toBe(200);
    await expect(
      page.getByRole("button", { name: "Cancelar este e os próximos" }),
    ).toHaveCount(0);
    const calendar = await request.get(
      `${env.apiUrl}${base}?from=${dates[0]}&to=${dates[2]}`,
      { headers },
    );
    expect(calendar.status()).toBe(200);
    const saved = (await calendar.json()) as { id: string; status: string }[];
    expect(
      series.bookings.map(
        (item) => saved.find((x) => x.id === item.id)?.status,
      ),
    ).toEqual(["Agendado", "Cancelado", "Cancelado"]);
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    ).toBe(true);
    await page.screenshot({
      path: testInfo.outputPath("series-cancelled.png"),
      fullPage: true,
    });
  });
}
