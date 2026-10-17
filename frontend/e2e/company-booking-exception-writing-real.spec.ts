import {
  expect,
  test,
  type APIRequestContext,
  type Page,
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
  seedDate: string;
  companyId: string;
  professionalId: string;
  accounts: {
    staff: { email: string; password: string };
    provider: { email: string; password: string };
  };
};
type Session = Awaited<ReturnType<typeof authenticateQaActor>>;
type Headers = { Authorization: string; "X-Agenda-Request": string };
type ProposalDto = {
  contractVersion: string;
  id: string;
  companyId: string;
  status: string;
  effectiveStatus: string;
  effectiveReason: string | null;
  professionalId: string;
  spaceId: string;
  serviceId: string;
  customerId: string;
  date: string;
  startTime: string;
  endTime: string;
  price: number;
  durationMinutes: number;
  financialTermsState: string;
  factsDigest: string;
  professional: { accepted: boolean; acceptedAtUtc: string | null };
  company: { accepted: boolean; acceptedAtUtc: string | null };
  bookingId: string | null;
  allowedActions: string[];
  reservationHeld: boolean;
};
type PreviewDto = {
  contractVersion: string;
  previewDigest: string;
  companyId: string;
  professionalId: string;
  spaceId: string;
  serviceId: string;
  date: string;
  startTime: string;
  endTime: string;
  canPrepareException: boolean;
  reservationCreated: boolean;
  financialTermsState: "Known" | "Unknown";
};
type OptionsDto = {
  professionals: { id: string }[];
  spaces: { id: string }[];
  services: { id: string }[];
};
type CustomerDto = { id: string; name: string; active: boolean };
type BookingDto = {
  id: string;
  date: string;
  startTime: string;
  customerId: string;
  serviceId: string;
  professionalId: string;
  spaceId: string;
};
const base = `/api/v2/empresas/${env.companyId}`;
const exceptionBase = `${base}/agendamentos/excecoes`;
function headers(session: Session): Headers {
  return {
    Authorization: `Bearer ${session.accessToken}`,
    "X-Agenda-Request": "1",
  };
}
async function openAs(page: Page, actor: "staff" | "provider") {
  const session = await authenticateQaActor(env, actor);
  await page.context().clearCookies();
  await page.context().addCookies(session.cookies);
  if (page.url().startsWith(env.uiUrl)) await page.reload();
  else await page.goto(`${env.uiUrl}/#/agenda`);
  return session;
}
async function getJson<T>(
  request: APIRequestContext,
  path: string,
  auth: Headers,
) {
  const response = await request.get(env.apiUrl + path, { headers: auth });
  expect(response.status(), `${path} returned ${response.status()}`).toBe(200);
  return (await response.json()) as T;
}
async function noBookingAt(
  request: APIRequestContext,
  auth: Headers,
  startTime: string,
) {
  const bookings = await getJson<BookingDto[]>(
    request,
    `${base}/agendamentos?from=${env.seedDate}&to=${env.seedDate}`,
    auth,
  );
  expect(
    bookings.some(
      (booking) =>
        booking.date === env.seedDate &&
        booking.startTime.slice(0, 5) === startTime,
    ),
  ).toBe(false);
}
const previewPanel = (page: Page) =>
  page.getByRole("region", {
    name: "Prévia de exceção pontual ao acordo",
    exact: true,
  });
const proposalPanel = (page: Page) =>
  page.getByRole("region", {
    name: "Propostas de exceção pontual",
    exact: true,
  });
function proposalCard(page: Page, startTime: string) {
  return proposalPanel(page)
    .locator(".exception-proposal-card")
    .filter({ hasText: startTime });
}
async function prepareAndCreate(
  page: Page,
  request: APIRequestContext,
  auth: Headers,
  startTime: string,
) {
  await expect(previewPanel(page)).toBeVisible();
  await previewPanel(page)
    .getByLabel("Data da exceção pontual", { exact: true })
    .fill(env.seedDate);
  const options = await getJson<OptionsDto>(
    request,
    `${exceptionBase}/opcoes?date=${env.seedDate}`,
    auth,
  );
  expect(
    options.professionals.some((item) => item.id === env.professionalId),
  ).toBe(true);
  expect(options.spaces.length).toBeGreaterThan(0);
  expect(options.services.length).toBeGreaterThan(0);
  const customers = await getJson<CustomerDto[]>(
    request,
    `${base}/clientes`,
    auth,
  );
  const customer = customers.find((item) => item.active);
  expect(customer).toBeDefined();
  const customerSelect = previewPanel(page).getByRole("combobox", {
    name: "Cliente da exceção",
    exact: true,
  });
  await expect(customerSelect).toBeEnabled();
  await customerSelect.selectOption(customer!.id);
  await previewPanel(page)
    .getByRole("combobox", { name: "Profissional da exceção", exact: true })
    .selectOption(env.professionalId);
  await previewPanel(page)
    .getByRole("combobox", { name: "Espaço da exceção", exact: true })
    .selectOption(options.spaces[0].id);
  await previewPanel(page)
    .getByRole("combobox", { name: "Serviço da exceção", exact: true })
    .selectOption(options.services[0].id);
  await previewPanel(page)
    .getByLabel("Hora de início da exceção", { exact: true })
    .fill(startTime);
  const previewPath = `${exceptionBase}/previa`;
  const previewResponsePromise = page.waitForResponse(
    (response) =>
      new URL(response.url()).pathname === previewPath &&
      response.request().method() === "POST",
  );
  await previewPanel(page)
    .getByRole("button", {
      name: "Consultar prévia da exceção",
      exact: true,
    })
    .click();
  const previewResponse = await previewResponsePromise;
  expect(previewResponse.status()).toBe(200);
  expect(previewResponse.headers()["cache-control"]).toContain("no-store");
  const previewDto = (await previewResponse.json()) as PreviewDto;
  expect(previewDto).toMatchObject({
    contractVersion: "m2-preview-v0.2",
    companyId: env.companyId,
    professionalId: env.professionalId,
    spaceId: options.spaces[0].id,
    serviceId: options.services[0].id,
    date: env.seedDate,
    startTime,
    canPrepareException: true,
    reservationCreated: false,
  });
  expect(previewDto.previewDigest).toMatch(/^[0-9A-F]{64}$/);
  const previewBody = previewResponse.request().postDataJSON() as Record<
    string,
    unknown
  >;
  expect(previewBody).toEqual({
    professionalId: env.professionalId,
    spaceId: options.spaces[0].id,
    serviceId: options.services[0].id,
    date: env.seedDate,
    startTime,
  });
  await proposalPanel(page)
    .getByRole("button", { name: "Propor exceção", exact: true })
    .click();
  const dialog = page.getByRole("dialog");
  await expect(dialog).toContainText(previewDto.previewDigest);
  await expect(dialog).toContainText(
    "Criar a proposta não é aceite de nenhum dos lados",
  );
  const createPath = `${exceptionBase}/propostas`;
  const createResponsePromise = page.waitForResponse(
    (response) =>
      new URL(response.url()).pathname === createPath &&
      response.request().method() === "POST",
  );
  await dialog
    .getByRole("button", { name: "Criar proposta", exact: true })
    .click();
  const createResponse = await createResponsePromise;
  expect(createResponse.status()).toBe(200);
  expect(createResponse.headers()["cache-control"]).toContain("no-store");
  const created = (await createResponse.json()) as ProposalDto;
  expect(created).toMatchObject({
    contractVersion: "m2-write-v0.4",
    companyId: env.companyId,
    professionalId: env.professionalId,
    spaceId: options.spaces[0].id,
    serviceId: options.services[0].id,
    customerId: customer!.id,
    date: env.seedDate,
    startTime: startTime.slice(0, 5),
    status: "AwaitingBoth",
    effectiveStatus: "AwaitingBoth",
    bookingId: null,
    reservationHeld: false,
  });
  expect(created.factsDigest).toMatch(/^[0-9A-F]{64}$/);
  expect(createResponse.request().postDataJSON()).toEqual({
    commandId: expect.stringMatching(
      /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i,
    ),
    customerId: customer!.id,
    professionalId: env.professionalId,
    spaceId: options.spaces[0].id,
    serviceId: options.services[0].id,
    date: env.seedDate,
    startTime,
    previewDigest: previewDto.previewDigest,
    confirmSimultaneous: false,
  });
  const card = proposalCard(page, startTime);
  await expect(card).toContainText(created.factsDigest);
  await expect(card).toContainText("não reserva nem segura o horário");
  const visibleText = await card.innerText();
  expect(visibleText).not.toMatch(
    /financialTermsVersionId|monetaryTerms|versão financeira [#:] /i,
  );
  return {
    created,
    customerId: customer!.id,
    previewDigest: previewDto.previewDigest,
  };
}
async function decide(
  page: Page,
  startTime: string,
  routeName: "aceitar-profissional" | "aceitar-empresa",
  label: "Aceitar como profissional" | "Aceitar pela empresa",
): Promise<ProposalDto> {
  const card = proposalCard(page, startTime);
  await card.getByRole("button", { name: label, exact: true }).click();
  const dialog = page.getByRole("dialog");
  await expect(dialog).toContainText(/Digest consentido:/);
  const responsePromise = page.waitForResponse((response) => {
    const path = new URL(response.url()).pathname;
    return (
      response.request().method() === "POST" &&
      path.startsWith(`${exceptionBase}/propostas/`) &&
      path.endsWith(`/${routeName}`)
    );
  });
  await dialog.getByRole("button", { name: label, exact: true }).click();
  const response = await responsePromise;
  expect(response.status()).toBe(200);
  expect(response.headers()["cache-control"]).toContain("no-store");
  const result = (await response.json()) as ProposalDto;
  expect(response.request().postDataJSON()).toMatchObject({
    commandId: expect.stringMatching(/^[0-9a-f-]{36}$/i),
    factsDigest: result.factsDigest,
  });
  expect(response.request().postDataJSON()).toEqual({
    commandId: (response.request().postDataJSON() as { commandId: string })
      .commandId,
    factsDigest: result.factsDigest,
  });
  expect(result.id).not.toBe("");
  return result;
}
async function acceptAndVerify(
  page: Page,
  request: APIRequestContext,
  actor: "staff" | "provider",
  startTime: string,
  side: "professional" | "company",
) {
  const session = await openAs(page, actor);
  const companyOptions = page.getByRole("combobox", {
    name: "Agenda",
    exact: true,
  });
  await companyOptions.selectOption(env.companyId);
  await expect(proposalCard(page, startTime)).toBeVisible();
  const result = await decide(
    page,
    startTime,
    side === "professional" ? "aceitar-profissional" : "aceitar-empresa",
    side === "professional"
      ? "Aceitar como profissional"
      : "Aceitar pela empresa",
  );
  return { session, result };
}

test("M2 real: ambos os lados em ordens diferentes, sem hold no primeiro aceite", async ({
  page,
  request,
}, testInfo) => {
  test.setTimeout(240000);
  expect(env.container).toMatch(/^agendamentos-ui-qa-[a-z0-9-]+$/);
  expect(env.agendaAiEnabled).toBe(false);
  expect(new URL(env.apiUrl).hostname).toBe("127.0.0.1");
  expect(new URL(env.uiUrl).hostname).toBe("127.0.0.1");
  const owner = await authenticateQaActor(env, "staff");
  const provider = await authenticateQaActor(env, "provider");
  const ownerHeaders = headers(owner);
  const providerHeaders = headers(provider);
  const pageRequests: { method: string; path: string }[] = [];
  const pageResponses: { method: string; path: string; status: number }[] = [];
  const pageFailures: { method: string; path: string; error: string | null }[] =
    [];
  page.on("request", (entry) => {
    const path = new URL(entry.url()).pathname;
    if (path.startsWith("/api/"))
      pageRequests.push({ method: entry.method(), path });
  });
  page.on("response", (response) => {
    const path = new URL(response.url()).pathname;
    if (path.startsWith("/api/"))
      pageResponses.push({
        method: response.request().method(),
        path,
        status: response.status(),
      });
  });
  page.on("requestfailed", (entry) => {
    const path = new URL(entry.url()).pathname;
    if (path.startsWith("/api/"))
      pageFailures.push({
        method: entry.method(),
        path,
        error: entry.failure()?.errorText ?? null,
      });
  });
  await openAs(page, "staff");
  await page
    .getByRole("combobox", { name: "Agenda", exact: true })
    .selectOption(env.companyId);
  let professionalFirst: Awaited<ReturnType<typeof prepareAndCreate>>;
  try {
    professionalFirst = await prepareAndCreate(
      page,
      request,
      ownerHeaders,
      "19:00",
    );
  } catch (error) {
    await testInfo.attach("m2-browser-network-diagnostics.json", {
      body: JSON.stringify(
        {
          apiUrl: env.apiUrl,
          uiUrl: env.uiUrl,
          pageRequests,
          pageResponses,
          pageFailures,
        },
        null,
        2,
      ),
      contentType: "application/json",
    });
    throw error;
  }
  expect(professionalFirst.created.allowedActions).toContain("AcceptCompany");
  expect(professionalFirst.created.allowedActions).not.toContain(
    "AcceptProfessional",
  );
  await noBookingAt(request, ownerHeaders, "19:00");

  const first = await acceptAndVerify(
    page,
    request,
    "provider",
    "19:00",
    "professional",
  );
  expect(first.result).toMatchObject({
    status: "AwaitingOwner",
    effectiveStatus: "AwaitingOwner",
    professional: { accepted: true },
    company: { accepted: false },
    bookingId: null,
    reservationHeld: false,
  });
  expect(first.result.allowedActions).not.toContain("AcceptCompany");
  await noBookingAt(request, ownerHeaders, "19:00");
  const firstFinal = await acceptAndVerify(
    page,
    request,
    "staff",
    "19:00",
    "company",
  );
  expect(firstFinal.result).toMatchObject({
    status: "Effective",
    effectiveStatus: "Effective",
    professional: { accepted: true },
    company: { accepted: true },
    reservationHeld: false,
  });
  expect(firstFinal.result.bookingId).toMatch(/^[0-9a-f-]{36}$/i);
  const firstBookings = await getJson<BookingDto[]>(
    request,
    `${base}/agendamentos?from=${env.seedDate}&to=${env.seedDate}`,
    ownerHeaders,
  );
  expect(firstBookings).toContainEqual(
    expect.objectContaining({
      id: firstFinal.result.bookingId,
      date: env.seedDate,
      startTime: "19:00",
      customerId: professionalFirst.customerId,
      serviceId: professionalFirst.created.serviceId,
      professionalId: env.professionalId,
      spaceId: professionalFirst.created.spaceId,
    }),
  );

  await openAs(page, "staff");
  await page
    .getByRole("combobox", { name: "Agenda", exact: true })
    .selectOption(env.companyId);
  const companyFirst = await prepareAndCreate(
    page,
    request,
    ownerHeaders,
    "20:00",
  );
  expect(companyFirst.created.allowedActions).toContain("AcceptCompany");
  expect(companyFirst.created.allowedActions).not.toContain(
    "AcceptProfessional",
  );
  const second = await acceptAndVerify(
    page,
    request,
    "staff",
    "20:00",
    "company",
  );
  expect(second.result).toMatchObject({
    status: "AwaitingProfessional",
    effectiveStatus: "AwaitingProfessional",
    professional: { accepted: false },
    company: { accepted: true },
    bookingId: null,
    reservationHeld: false,
  });
  await noBookingAt(request, ownerHeaders, "20:00");
  const secondFinal = await acceptAndVerify(
    page,
    request,
    "provider",
    "20:00",
    "professional",
  );
  expect(secondFinal.result).toMatchObject({
    status: "Effective",
    effectiveStatus: "Effective",
    professional: { accepted: true },
    company: { accepted: true },
    reservationHeld: false,
  });
  const finalBookings = await getJson<BookingDto[]>(
    request,
    `${base}/agendamentos?from=${env.seedDate}&to=${env.seedDate}`,
    ownerHeaders,
  );
  expect(finalBookings).toContainEqual(
    expect.objectContaining({
      id: secondFinal.result.bookingId,
      date: env.seedDate,
      startTime: "20:00",
      customerId: companyFirst.customerId,
      serviceId: companyFirst.created.serviceId,
      professionalId: env.professionalId,
      spaceId: companyFirst.created.spaceId,
    }),
  );
  expect(
    pageRequests.some(
      (item) =>
        item.method !== "GET" && !item.path.includes("/agendamentos/excecoes/"),
    ),
  ).toBe(false);
  await testInfo.attach("m2-real-write-counts.json", {
    body: JSON.stringify(
      {
        proposalCreations: pageRequests.filter(
          (item) =>
            item.path.endsWith("/excecoes/propostas") && item.method === "POST",
        ).length,
        decisions: pageRequests.filter(
          (item) =>
            item.path.includes("/excecoes/propostas/") &&
            item.method === "POST",
        ).length,
        previewWrites: pageRequests.filter(
          (item) =>
            item.path.endsWith("/excecoes/previa") && item.method === "POST",
        ).length,
        effectiveProposalIds: [firstFinal.result.id, secondFinal.result.id],
      },
      null,
      2,
    ),
    contentType: "application/json",
  });
});
