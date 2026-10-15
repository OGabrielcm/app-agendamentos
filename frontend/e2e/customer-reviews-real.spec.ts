import { test, expect } from "@playwright/test";
import { readFileSync } from "node:fs";
import { authenticateQaActor, openQaSession } from "./qa-session";

const manifestPath = process.env.QA_ENV_FILE;
if (!manifestPath)
  throw new Error("A jornada exige manifesto de QA sintético.");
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

type Customer = {
  id: string;
  name: string;
  email: string;
  mobile: string;
  active: boolean;
};
type Review = {
  id: string;
  status: string;
  createdAtUtc: string;
  decidedAtUtc: string | null;
  emailMatches: boolean;
  mobileMatches: boolean;
  firstCustomer: Customer;
  secondCustomer: Customer;
  reviewFingerprint: string;
};
type ReviewPage = { items: Review[]; nextCursor: string | null };

for (const width of [1440, 390]) {
  test(`revisão durável decide pessoas diferentes e conserva cliente, atendimento e link em ${width}px`, async ({
    page,
    request,
  }, testInfo) => {
    await page.setViewportSize({ width, height: 1000 });
    const session = await openQaSession(page, env, "/atuacao");
    const headers = {
      Authorization: `Bearer ${session.accessToken}`,
      "X-Agenda-Request": "1",
    };
    await expect(
      page.getByRole("heading", { name: "Atuação", exact: true }),
    ).toBeVisible();
    const run = `${Date.now().toString(36)}-${width}`;
    const email = `revisao-${run}@example.test`;
    const mobile = `859${String(Date.now()).slice(-8)}`;
    const basePath = "/api/v2/particular/clientes";
    const endpoint = `${basePath}/revisoes`;
    const created: Customer[] = [];
    for (const name of [
      `Ana sintética revisão ${run}`,
      `Bia sintética revisão ${run}`,
    ]) {
      const response = await request.post(env.apiUrl + basePath, {
        headers,
        data: { name, email, mobile },
      });
      expect(response.status()).toBe(201);
      const customer = (await response.json()) as Customer;
      expect(Object.keys(customer).sort()).toEqual([
        "active",
        "email",
        "id",
        "mobile",
        "name",
      ]);
      created.push(customer);
    }
    const findReview = async (status: "Pending" | "Different") => {
      let cursor: string | null = null;
      const seen = new Set<string>();
      do {
        const params = new URLSearchParams({ status });
        if (cursor) params.set("cursor", cursor);
        const response = await request.get(
          `${env.apiUrl}${endpoint}?${params}`,
          { headers },
        );
        expect(response.status()).toBe(200);
        expect(response.headers()["cache-control"]).toContain("no-store");
        const result = (await response.json()) as ReviewPage;
        const found = result.items.find(
          (item) =>
            new Set([item.firstCustomer.id, item.secondCustomer.id]).size ===
              2 &&
            [item.firstCustomer.id, item.secondCustomer.id].every((id) =>
              created.some((customer) => customer.id === id),
            ),
        );
        if (found) return found;
        cursor = result.nextCursor;
        if (cursor) {
          expect(seen.has(cursor)).toBe(false);
          seen.add(cursor);
        }
      } while (cursor);
      return null;
    };
    const pending = await findReview("Pending");
    expect(pending).not.toBeNull();
    expect(pending!.emailMatches).toBe(true);
    expect(pending!.mobileMatches).toBe(true);
    const serviceResponse = await request.post(
      env.apiUrl + "/api/v2/particular/servicos",
      {
        headers,
        data: {
          name: `Consulta sintética revisão ${run}`,
          durationMinutes: 30,
          price: 55,
        },
      },
    );
    expect(serviceResponse.status()).toBe(201);
    const service = (await serviceResponse.json()) as { id: string };
    const candidateDates = Array.from({ length: 28 }, (_, index) =>
      new Date(Date.now() + (330 + (width === 390 ? 1 : 0) + index) * 86400000)
        .toISOString()
        .slice(0, 10),
    );
    const calendarResponse = await request.get(
      `${env.apiUrl}/api/v2/minha-agenda?from=${candidateDates[0]}&to=${candidateDates.at(-1)}`,
      { headers },
    );
    expect(calendarResponse.status()).toBe(200);
    const calendar = (await calendarResponse.json()) as {
      bookings: { date: string }[];
      contractedBlocks: { date: string }[];
    };
    const occupiedDates = new Set(
      [...calendar.bookings, ...calendar.contractedBlocks].map(
        (item) => item.date,
      ),
    );
    const date = candidateDates.find(
      (candidate) => !occupiedDates.has(candidate),
    );
    expect(date).toBeDefined();
    const bookingResponse = await request.post(
      env.apiUrl + "/api/v2/particular/agendamentos",
      {
        headers,
        data: {
          customerId: created[0].id,
          serviceId: service.id,
          date,
          startTime: "23:00",
        },
      },
    );
    expect(bookingResponse.status()).toBe(201);
    const booking = (await bookingResponse.json()) as { id: string };
    const bookingPath = `/api/v2/particular/agendamentos/${booking.id}`;
    const beforeBookingResponse = await request.get(env.apiUrl + bookingPath, {
      headers,
    });
    expect(beforeBookingResponse.status()).toBe(200);
    const beforeBooking = await beforeBookingResponse.json();
    const linkResponse = await request.post(
      env.apiUrl + bookingPath + "/link-cliente",
      { headers },
    );
    expect(linkResponse.status()).toBe(200);
    const link = (await linkResponse.json()) as { token: string };
    const publicBeforeResponse = await request.post(
      env.apiUrl + "/api/v2/cliente/atendimento/consultar",
      { data: { token: link.token } },
    );
    expect(publicBeforeResponse.status()).toBe(200);
    const publicBefore = await publicBeforeResponse.json();
    const providerSession = await authenticateQaActor(env, "provider");
    const denied = await request.post(
      `${env.apiUrl}${endpoint}/${pending!.id}/pessoas-diferentes`,
      {
        headers: {
          Authorization: `Bearer ${providerSession.accessToken}`,
          "X-Agenda-Request": "1",
        },
        data: { fingerprint: pending!.reviewFingerprint },
      },
    );
    expect(denied.status()).toBe(404);
    expect(denied.headers()["cache-control"]).toContain("no-store");
    const denial = JSON.stringify(await denied.json());
    for (const value of [
      ...created.map((customer) => customer.name),
      email,
      mobile,
    ])
      expect(denial.includes(value)).toBe(false);
    expect((await findReview("Pending"))!.id).toBe(pending!.id);
    await page.reload();
    const panel = page.getByRole("region", {
      name: "Revisão de clientes semelhantes",
      exact: true,
    });
    await expect(panel).toBeVisible();
    await panel
      .getByRole("button", { name: "Consultar revisões", exact: true })
      .click();
    const row = panel
      .getByRole("listitem")
      .filter({ hasText: created[0].name })
      .filter({ hasText: created[1].name });
    await expect(row).toBeVisible();
    await expect(row).toContainText("e-mail e celular");
    await expect(panel).not.toContainText(email);
    await row
      .getByRole("button", {
        name: "Marcar como pessoas diferentes",
        exact: true,
      })
      .click();
    await row.getByRole("button", { name: "Voltar", exact: true }).click();
    expect((await findReview("Pending"))!.id).toBe(pending!.id);
    await row
      .getByRole("button", {
        name: "Marcar como pessoas diferentes",
        exact: true,
      })
      .click();
    const decision = page.waitForResponse(
      (response) =>
        new URL(response.url()).pathname ===
          `${endpoint}/${pending!.id}/pessoas-diferentes` &&
        response.request().method() === "POST",
    );
    await row
      .getByRole("button", {
        name: "Confirmar pessoas diferentes",
        exact: true,
      })
      .click();
    expect((await decision).status()).toBe(200);
    await expect(panel.getByRole("status")).toContainText(
      "Os clientes e seus atendimentos foram preservados",
    );
    expect(await findReview("Pending")).toBeNull();
    const different = await findReview("Different");
    expect(different!.id).toBe(pending!.id);
    expect(different!.status).toBe("Different");
    expect(different!.decidedAtUtc).not.toBeNull();
    await page.reload();
    await panel
      .getByLabel("Estado das revisões", { exact: true })
      .selectOption("Different");
    await panel
      .getByRole("button", { name: "Consultar revisões", exact: true })
      .click();
    await expect(row).toBeVisible();
    await expect(row).toContainText("Decisão em");
    await expect(
      row.getByRole("button", { name: "Marcar como pessoas diferentes" }),
    ).toHaveCount(0);
    const afterCustomers = await request.get(env.apiUrl + basePath, {
      headers,
    });
    expect(afterCustomers.status()).toBe(200);
    const savedCustomers = (await afterCustomers.json()) as Customer[];
    expect(
      created.map((customer) =>
        savedCustomers.find((item) => item.id === customer.id),
      ),
    ).toEqual(created);
    const afterBookingResponse = await request.get(env.apiUrl + bookingPath, {
      headers,
    });
    expect(afterBookingResponse.status()).toBe(200);
    expect(await afterBookingResponse.json()).toEqual(beforeBooking);
    const publicAfterResponse = await request.post(
      env.apiUrl + "/api/v2/cliente/atendimento/consultar",
      { data: { token: link.token } },
    );
    expect(publicAfterResponse.status()).toBe(200);
    expect(await publicAfterResponse.json()).toEqual(publicBefore);
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    ).toBe(true);
    await page.screenshot({
      path: testInfo.outputPath("customer-reviews-different.png"),
      fullPage: true,
    });
  });
}
