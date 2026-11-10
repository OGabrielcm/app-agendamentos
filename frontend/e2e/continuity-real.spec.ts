import { test, expect, type APIRequestContext } from "@playwright/test";
import { readFileSync } from "node:fs";
import { readFile } from "node:fs/promises";
import { openQaSession } from "./qa-session";

type QaManifest = {
  uiUrl: string;
  apiUrl: string;
  container: string;
  agendaAiEnabled: boolean;
  accounts: { staff: { email: string; password: string } };
};

const manifestPath = process.env.QA_ENV_FILE;
if (!manifestPath)
  throw new Error("Esta jornada exige um manifesto sintético QA_ENV_FILE.");
const env = JSON.parse(readFileSync(manifestPath, "utf8")) as QaManifest;
for (const address of [env.uiUrl, env.apiUrl]) {
  const url = new URL(address);
  if (
    !["127.0.0.1", "localhost", "[::1]"].includes(url.hostname) ||
    !["http:", "https:"].includes(url.protocol) ||
    url.username ||
    url.password
  )
    throw new Error(
      "A jornada aceita somente a API e interface loopback de QA.",
    );
}
if (
  !env.container?.startsWith("agendamentos-ui-qa-") ||
  env.agendaAiEnabled !== false
)
  throw new Error("Use o banco descartável de QA com a IA desativada.");

async function freeSlot(
  request: APIRequestContext,
  date: string,
  headers: Record<string, string>,
) {
  const response = await request.get(
    `${env.apiUrl}/api/v2/minha-agenda?from=${date}&to=${date}`,
    { headers },
  );
  expect(response.status()).toBe(200);
  const calendar = (await response.json()) as {
    bookings: { startTime: string; endTime: string; status: string }[];
    contractedBlocks: { startTime: string; endTime: string }[];
  };
  const minute = (value: string) =>
    Number(value.slice(0, 2)) * 60 + Number(value.slice(3, 5));
  const occupied = [
    ...calendar.bookings.filter((booking) => booking.status !== "Cancelado"),
    ...calendar.contractedBlocks,
  ];
  for (let start = 9 * 60; start < 22 * 60; start += 30) {
    if (
      occupied.some(
        (item) =>
          minute(item.startTime) < start + 30 && minute(item.endTime) > start,
      )
    )
      continue;
    return `${String(Math.floor(start / 60)).padStart(2, "0")}:${String(start % 60).padStart(2, "0")}`;
  }
  throw new Error(
    "A massa QA não oferece um intervalo particular de 30 minutos.",
  );
}

for (const width of [1440, 390]) {
  test(`continuidade real: duplicidade, marcação, IA desligada e exportação em ${width}px`, async ({
    page,
    request,
  }, testInfo) => {
    await page.setViewportSize({ width, height: 1000 });
    const run = `${Date.now().toString(36)}-${width}`;
    const customerName = `Cliente sintético continuidade ${run}`;
    const duplicateName = `Cliente sintético revisável ${run}`;
    const serviceName = `Serviço sintético continuidade ${run}`;
    const email = `continuidade-${run}@example.test`;
    const mobile = `859${String(Date.now()).slice(-8)}`;
    const date = new Date(
      Date.now() + (90 + (width === 390 ? 1 : 0)) * 86400000,
    )
      .toISOString()
      .slice(0, 10);

    const session = await openQaSession(page, env, "/atuacao");
    const headers = {
      Authorization: `Bearer ${session.accessToken}`,
      "X-Agenda-Request": "1",
    };
    await expect(
      page.getByRole("heading", { name: "Atuação", exact: true }),
    ).toBeVisible();

    const customerResponse = await request.post(
      `${env.apiUrl}/api/v2/particular/clientes`,
      {
        headers,
        data: { name: customerName, email, mobile },
      },
    );
    expect(customerResponse.status()).toBe(201);
    const customer = (await customerResponse.json()) as { id: string };
    const serviceResponse = await request.post(
      `${env.apiUrl}/api/v2/particular/servicos`,
      {
        headers,
        data: { name: serviceName, durationMinutes: 30, price: 45.5 },
      },
    );
    expect(serviceResponse.status()).toBe(201);
    const service = (await serviceResponse.json()) as { id: string };
    await page.reload();
    await expect(page.getByText(customerName, { exact: true })).toBeVisible();
    await page.getByLabel("Nome do cliente").fill(duplicateName);
    await page.getByLabel("E-mail do cliente").fill(email.toUpperCase());
    await page.getByLabel("Celular do cliente").fill(mobile);
    await expect(page.locator("#customer-duplicate-warning")).toContainText(
      customerName,
    );
    const duplicateEvent = page.waitForResponse(
      (response) =>
        new URL(response.url()).pathname === "/api/v2/particular/clientes" &&
        response.request().method() === "POST",
    );
    await page
      .getByRole("button", { name: "Continuar com novo cadastro" })
      .click();
    const duplicateResponse = await duplicateEvent;
    expect(duplicateResponse.status()).toBe(201);
    const duplicate = (await duplicateResponse.json()) as { id: string };
    await expect(
      page.getByText("Cliente cadastrado neste contexto."),
    ).toBeVisible();
    await expect(page.getByText(customerName, { exact: true })).toBeVisible();

    const startTime = await freeSlot(request, date, headers);
    await page.getByRole("link", { name: "Agenda", exact: true }).click();
    await expect(
      page.getByRole("heading", { name: "Calendário de atendimentos" }),
    ).toBeVisible();
    await page.getByLabel("Data de referência").fill(date);
    await page.getByRole("button", { name: "Dia", exact: true }).click();
    await page
      .getByRole("combobox", { name: "Cliente", exact: true })
      .selectOption(customer.id);
    await page
      .getByRole("combobox", { name: "Serviço", exact: true })
      .selectOption(service.id);
    await page.getByLabel("Data do atendimento", { exact: true }).fill(date);
    await page.getByLabel("Hora de início", { exact: true }).fill(startTime);
    const assistantEvent = page.waitForResponse(
      (response) =>
        new URL(response.url()).pathname === "/api/v2/assistente/minha-agenda",
    );
    await page
      .getByRole("button", { name: "Consultar IA local", exact: true })
      .click();
    expect((await assistantEvent).status()).toBe(503);
    await expect(page.getByRole("alert")).toBeVisible();
    await expect(
      page.getByRole("button", { name: "Criar atendimento", exact: true }),
    ).toBeEnabled();
    const bookingEvent = page.waitForResponse(
      (response) =>
        new URL(response.url()).pathname ===
          "/api/v2/particular/agendamentos" &&
        response.request().method() === "POST",
    );
    await page
      .getByRole("button", { name: "Criar atendimento", exact: true })
      .click();
    const bookingResponse = await bookingEvent;
    expect(bookingResponse.status()).toBe(201);
    const booking = (await bookingResponse.json()) as { id: string };
    await expect(
      page
        .locator(".context-calendar-appointment")
        .filter({ hasText: customerName }),
    ).toHaveCount(1);
    await page.screenshot({
      path: testInfo.outputPath("continuity-real-calendar.png"),
      fullPage: true,
      animations: "disabled",
    });

    const updatedServiceName = `${serviceName} atualizado`;
    const updateResponse = await request.put(
      `${env.apiUrl}/api/v2/particular/servicos/${service.id}`,
      {
        headers,
        data: {
          name: updatedServiceName,
          durationMinutes: 60,
          price: 90,
          active: false,
        },
      },
    );
    expect(updateResponse.status()).toBe(200);
    const inactiveBookingResponse = await request.post(
      `${env.apiUrl}/api/v2/particular/agendamentos`,
      {
        headers,
        data: {
          customerId: customer.id,
          serviceId: service.id,
          date,
          startTime,
        },
      },
    );
    expect(inactiveBookingResponse.status()).toBe(409);
    expect((await inactiveBookingResponse.json()).codigo).toBe(
      "CADASTRO_INATIVO",
    );

    await page.getByRole("link", { name: "Minha conta", exact: true }).click();
    await expect(
      page.getByRole("heading", { name: "Minha conta" }),
    ).toBeVisible();
    const exportResponseEvent = page.waitForResponse(
      (response) =>
        new URL(response.url()).pathname === "/api/v2/minha-conta/exportacao",
    );
    const downloadEvent = page.waitForEvent("download");
    await page
      .getByRole("button", { name: "Baixar meus dados pessoais" })
      .click();
    expect((await exportResponseEvent).status()).toBe(200);
    const download = await downloadEvent;
    expect(download.suggestedFilename()).toBe("dados-pessoais-agenda.json");
    const filename = testInfo.outputPath(
      "continuity-real-personal-export.json",
    );
    await download.saveAs(filename);
    const data = JSON.parse(await readFile(filename, "utf8"));
    expect(data.schemaVersion).toBe(4);
    expect(data.scope).toBe("personal-basic");
    expect(data.profile.id).toBe(session.usuario.id);
    expect(data.profile.nome).toBe(session.usuario.nome);
    expect(data.customers).toEqual(
      expect.arrayContaining([
        expect.objectContaining({
          id: customer.id,
          identityCustomerId: customer.id,
          email,
          name: customerName,
        }),
        expect.objectContaining({
          id: duplicate.id,
          identityCustomerId: duplicate.id,
          email,
          name: duplicateName,
        }),
      ]),
    );
    for (const id of [customer.id, duplicate.id]) {
      const exportedCustomer = data.customers.find(
        (item: { id: string }) => item.id === id,
      );
      expect(exportedCustomer).toBeDefined();
      expect(Object.keys(exportedCustomer).sort()).toEqual(
        [
          "id",
          "name",
          "email",
          "mobile",
          "active",
          "identityCustomerId",
        ].sort(),
      );
    }
    const exportedReview = data.customerReviews.find(
      (item: { firstCustomerId: string; secondCustomerId: string }) =>
        new Set([item.firstCustomerId, item.secondCustomerId]).size === 2 &&
        [item.firstCustomerId, item.secondCustomerId].includes(customer.id) &&
        [item.firstCustomerId, item.secondCustomerId].includes(duplicate.id),
    );
    expect(exportedReview).toBeDefined();
    expect(exportedReview).toMatchObject({
      status: "Pending",
      survivorCustomerId: null,
      nameSourceCustomerId: null,
      emailSourceCustomerId: null,
      mobileSourceCustomerId: null,
      activeSourceCustomerId: null,
    });
    expect(Object.keys(exportedReview).sort()).toEqual(
      [
        "id",
        "firstCustomerId",
        "secondCustomerId",
        "emailMatches",
        "mobileMatches",
        "status",
        "createdAtUtc",
        "decidedAtUtc",
        "survivorCustomerId",
        "nameSourceCustomerId",
        "emailSourceCustomerId",
        "mobileSourceCustomerId",
        "activeSourceCustomerId",
      ].sort(),
    );
    expect(data.services).toEqual(
      expect.arrayContaining([
        expect.objectContaining({
          id: service.id,
          name: updatedServiceName,
          durationMinutes: 60,
          price: 90,
          active: false,
        }),
      ]),
    );
    expect(data.bookings).toEqual(
      expect.arrayContaining([
        expect.objectContaining({
          id: booking.id,
          customerId: customer.id,
          serviceId: service.id,
          serviceName,
          durationMinutes: 30,
          price: 45.5,
          status: "Agendado",
        }),
      ]),
    );
    await expect(
      page.getByRole("button", { name: "Alterar senha" }),
    ).toBeEnabled();
    await page.screenshot({
      path: testInfo.outputPath("continuity-real-account.png"),
      fullPage: true,
      animations: "disabled",
    });
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= window.innerWidth,
      ),
    ).toBe(true);
  });
}
