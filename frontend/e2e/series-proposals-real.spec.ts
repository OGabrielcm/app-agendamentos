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

type Booking = {
  id: string;
  date: string;
  startTime: string;
  endTime: string;
  status: string;
  customerId: string;
  serviceId: string;
  serviceName: string;
  durationMinutes: number;
  price: number;
  seriesId: string;
  seriesIndex: number;
};
type Proposal = {
  id: string;
  bookingId: string;
  status: string;
  proposedDate: string;
  proposedStartTime: string;
};

for (const width of [1440, 390]) {
  test(`propostas futuras mantêm originais e cada aceite individual em ${width}px`, async ({
    page,
    request,
  }, testInfo) => {
    await page.setViewportSize({ width, height: 1000 });
    const run = `${Date.now().toString(36)}-${width}`;
    const date = new Date(
      Date.now() + (250 + (width === 390 ? 1 : 0)) * 86400000,
    )
      .toISOString()
      .slice(0, 10);
    const dates = [0, 7, 14].map((offset) =>
      new Date(Date.parse(date + "T12:00:00Z") + offset * 86400000)
        .toISOString()
        .slice(0, 10),
    );
    const startTime = width === 1440 ? "21:00" : "21:30";
    const proposedStartTime = width === 1440 ? "22:00" : "22:30";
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
    const loginResponse = await login;
    expect(loginResponse.status()).toBe(200);
    const session = (await loginResponse.json()) as { accessToken: string };
    const headers = {
      Authorization: `Bearer ${session.accessToken}`,
      "X-Agenda-Request": "1",
    };
    await expect(
      page.getByRole("heading", { name: "Calendário de atendimentos" }),
    ).toBeVisible();
    const customerName = `Cliente sintético propostas ${run}`;
    const customerResponse = await request.post(
      env.apiUrl + "/api/v2/particular/clientes",
      {
        headers,
        data: {
          name: customerName,
          email: `serie-propostas-${run}@example.test`,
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
          name: `Consulta sintética propostas ${run}`,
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
        occurrences: dates.map((date) => ({ date, startTime })),
      },
    });
    expect(created.status()).toBe(201);
    const series = (await created.json()) as { bookings: Booking[] };
    expect(series.bookings).toHaveLength(3);
    const readBookings = async () =>
      Promise.all(
        series.bookings.map(async (booking) => {
          const response = await request.get(
            `${env.apiUrl}${base}/${booking.id}`,
            { headers },
          );
          expect(response.status()).toBe(200);
          return response.json() as Promise<Booking>;
        }),
      );
    const originals = await readBookings();
    await page.getByLabel("Data de referência").fill(dates[0]);
    await page.getByRole("button", { name: "Dia", exact: true }).click();
    await page.getByRole("button", { name: "Atualizar", exact: true }).click();
    const card = page.getByRole("article").filter({ hasText: customerName });
    await expect(card).toBeVisible();
    await card
      .getByRole("button", {
        name: "Propor mudanças neste e nos próximos",
        exact: true,
      })
      .click();
    const editor = card.getByRole("region", {
      name: "Ocorrências futuras da série",
      exact: true,
    });
    await expect(editor.getByRole("group")).toHaveCount(3);
    await expect(
      editor.getByRole("button", {
        name: "Consultar prévia das propostas",
        exact: true,
      }),
    ).toBeDisabled();
    for (const index of [0, 2]) {
      await editor
        .getByLabel(`Decisão da ocorrência ${index + 1}`, { exact: true })
        .selectOption("propose");
      await editor
        .getByLabel(`Nova data da ocorrência ${index + 1}`, { exact: true })
        .fill(dates[index]);
      await editor
        .getByLabel(`Novo início da ocorrência ${index + 1}`, { exact: true })
        .fill(proposedStartTime);
    }
    await editor
      .getByLabel("Decisão da ocorrência 2", { exact: true })
      .selectOption("keep");
    await editor
      .getByRole("button", {
        name: "Consultar prévia das propostas",
        exact: true,
      })
      .click();
    const preview = editor.getByRole("region", {
      name: "Prévia das propostas da série",
      exact: true,
    });
    await expect(preview.getByRole("listitem")).toHaveCount(3);
    await expect(preview).toContainText("55,00");
    await expect(preview).toContainText("30 min");
    await expect(preview).toContainText("Prazo para este cliente decidir:");
    expect(await readBookings()).toEqual(originals);
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    ).toBe(true);
    await page.screenshot({
      path: testInfo.outputPath("series-proposals-preview.png"),
      fullPage: true,
    });
    const endpoint = `${base}/${series.bookings[0].id}/serie/propostas`;
    const confirmation = page.waitForResponse(
      (response) =>
        new URL(response.url()).pathname === endpoint &&
        response.request().method() === "POST",
    );
    await editor
      .getByRole("button", { name: "Criar propostas da série", exact: true })
      .click();
    const confirmationResponse = await confirmation;
    expect(confirmationResponse.status()).toBe(201);
    const batch = (await confirmationResponse.json()) as {
      proposals: Proposal[];
      keptIds: string[];
    };
    expect(batch.proposals.map((item) => item.bookingId).sort()).toEqual(
      [series.bookings[0].id, series.bookings[2].id].sort(),
    );
    expect(batch.keptIds).toEqual([series.bookings[1].id]);
    await expect(editor.getByRole("status")).toContainText(
      "Cada cliente decide cada atendimento separadamente",
    );
    expect(await readBookings()).toEqual(originals);
    const lookups = await Promise.all(
      series.bookings.map(async (booking) => {
        const response = await request.get(
          `${env.apiUrl}${base}/${booking.id}/propostas`,
          { headers },
        );
        expect(response.status()).toBe(200);
        return response.json() as Promise<{ proposal: Proposal | null }>;
      }),
    );
    expect(lookups.map((lookup) => lookup.proposal?.status ?? null)).toEqual([
      "Pending",
      null,
      "Pending",
    ]);
    await editor
      .getByRole("button", {
        name: "Conferir propostas atualizadas",
        exact: true,
      })
      .click();
    await expect(editor.getByRole("status")).toContainText(
      "Situação consultada.",
    );
    await expect(
      editor
        .getByRole("list", { name: "Propostas consultadas da série" })
        .getByRole("listitem"),
    ).toHaveCount(2);
    expect(await readBookings()).toEqual(originals);
    const linkResponse = await request.post(
      `${env.apiUrl}${base}/${series.bookings[0].id}/link-cliente`,
      { headers },
    );
    expect(linkResponse.status()).toBe(200);
    const link = (await linkResponse.json()) as { token: string };
    await page.goto(`${env.uiUrl}/#/atendimento/${link.token}`);
    await expect(
      page.getByRole("heading", { name: "Proposta de novo horário" }),
    ).toBeVisible();
    await page
      .getByRole("button", { name: "Aceitar novo horário", exact: true })
      .click();
    await page
      .getByRole("button", { name: "Confirmar novo horário", exact: true })
      .click();
    await expect(
      page.getByRole("heading", { name: "Novo horário aceito" }),
    ).toBeVisible();
    const updated = await readBookings();
    expect(updated[0].date).toBe(dates[0]);
    expect(updated[0].startTime.slice(0, 5)).toBe(proposedStartTime);
    for (const field of [
      "id",
      "customerId",
      "serviceId",
      "serviceName",
      "durationMinutes",
      "price",
      "seriesId",
      "seriesIndex",
      "status",
    ] as const)
      expect(updated[0][field]).toEqual(originals[0][field]);
    expect(updated.slice(1)).toEqual(originals.slice(1));
    const remainingProposal = await request.get(
      `${env.apiUrl}${base}/${series.bookings[2].id}/propostas`,
      { headers },
    );
    expect(remainingProposal.status()).toBe(200);
    expect(
      ((await remainingProposal.json()) as { proposal: Proposal }).proposal
        .status,
    ).toBe("Pending");
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    ).toBe(true);
    await page.screenshot({
      path: testInfo.outputPath("series-proposals-one-accepted.png"),
      fullPage: true,
    });
  });
}
