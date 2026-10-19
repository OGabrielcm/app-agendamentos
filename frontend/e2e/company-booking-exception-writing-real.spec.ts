import {
  expect,
  request as sessionRequests,
  test,
  type APIRequestContext,
  type Page,
  type Response,
} from "@playwright/test";
import { randomUUID } from "node:crypto";
import { readFileSync } from "node:fs";
import { authenticateQaActor } from "./qa-session";

const manifestPath = process.env.QA_ENV_FILE;
if (!manifestPath) throw new Error("A jornada exige manifesto sintético QA.");
type QaAccount = { email: string; password: string };
type QaEnvironment = {
  uiUrl: string;
  apiUrl: string;
  container: string;
  agendaAiEnabled: boolean;
  seedDate: string;
  companyId: string;
  professionalId: string;
  accounts: {
    staff: QaAccount;
    provider: QaAccount;
  };
};
let env = JSON.parse(readFileSync(manifestPath, "utf8")) as QaEnvironment;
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
  startsAtUtc: string;
  expiresAtUtc: string;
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
  conflicts: { code: string; message: string }[];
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
type DecisionRoute =
  | "aceitar-profissional"
  | "aceitar-empresa"
  | "recusar"
  | "desistir";
type DecisionLabel =
  | "Aceitar como profissional"
  | "Aceitar pela empresa"
  | "Recusar proposta"
  | "Desistir da proposta";
type PrepareOptions = {
  date?: string;
  professionalId?: string;
  spaceId?: string;
};
let base = "";
let exceptionBase = "";
let companySpaceId: string | null = null;
let ownerProfessionalSpaceId: string | null = null;
let expiryTestProfessionalAccount: QaAccount | null = null;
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
async function postJson<T>(
  request: APIRequestContext,
  path: string,
  auth: Headers,
  body: unknown,
  expectedStatus: number,
) {
  const response = await request.post(env.apiUrl + path, {
    headers: auth,
    data: body,
  });
  expect(response.status(), `${path} returned ${response.status()}`).toBe(
    expectedStatus,
  );
  return (await response.json()) as T;
}
async function noBookingAt(
  request: APIRequestContext,
  auth: Headers,
  startTime: string,
  date = env.seedDate,
) {
  const bookings = await getJson<BookingDto[]>(
    request,
    `${base}/agendamentos?from=${date}&to=${date}`,
    auth,
  );
  expect(
    bookings.some(
      (booking) =>
        booking.date === date && booking.startTime.slice(0, 5) === startTime,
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
function proposalCard(page: Page, startTime: string, date = env.seedDate) {
  const dateText = new Intl.DateTimeFormat("pt-BR", {
    day: "numeric",
    month: "long",
    year: "numeric",
    timeZone: "UTC",
  }).format(new Date(`${date}T12:00:00Z`));
  return proposalPanel(page)
    .locator(".exception-proposal-card")
    .filter({
      has: page.getByRole("heading", {
        level: 4,
        name: `${dateText} · ${startTime}–`,
      }),
    });
}
async function prepareAndCreate(
  page: Page,
  request: APIRequestContext,
  auth: Headers,
  startTime: string,
  prepare: PrepareOptions = {},
) {
  const date = prepare.date ?? env.seedDate;
  const professionalId = prepare.professionalId ?? env.professionalId;
  await expect(previewPanel(page)).toBeVisible();
  await previewPanel(page)
    .getByLabel("Data da exceção pontual", { exact: true })
    .fill(date);
  const options = await getJson<OptionsDto>(
    request,
    `${exceptionBase}/opcoes?date=${date}`,
    auth,
  );
  expect(options.professionals.some((item) => item.id === professionalId)).toBe(
    true,
  );
  expect(options.spaces.length).toBeGreaterThan(0);
  expect(options.services.length).toBeGreaterThan(0);
  const spaceId = prepare.spaceId ?? options.spaces[0].id;
  const serviceId = options.services[0].id;
  expect(options.spaces.some((item) => item.id === spaceId)).toBe(true);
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
    .selectOption(professionalId);
  await previewPanel(page)
    .getByRole("combobox", { name: "Espaço da exceção", exact: true })
    .selectOption(spaceId);
  await previewPanel(page)
    .getByRole("combobox", { name: "Serviço da exceção", exact: true })
    .selectOption(serviceId);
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
    professionalId,
    spaceId,
    serviceId,
    date,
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
    professionalId,
    spaceId,
    serviceId,
    date,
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
    professionalId,
    spaceId,
    serviceId,
    customerId: customer!.id,
    date,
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
    professionalId,
    spaceId,
    serviceId,
    date,
    startTime,
    previewDigest: previewDto.previewDigest,
    confirmSimultaneous: false,
  });
  const card = proposalCard(page, startTime, date);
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
    spaceId,
    serviceId,
  };
}
async function submitDecision(
  page: Page,
  startTime: string,
  routeName: DecisionRoute,
  label: DecisionLabel,
): Promise<Response> {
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
  return await responsePromise;
}
async function decide(
  page: Page,
  startTime: string,
  routeName: DecisionRoute,
  label: DecisionLabel,
): Promise<ProposalDto> {
  const response = await submitDecision(page, startTime, routeName, label);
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
  const session = await openCompanyAgenda(page, actor);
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
async function openCompanyAgenda(page: Page, actor: "staff" | "provider") {
  const session = await openAs(page, actor);
  await page
    .getByRole("combobox", { name: "Agenda", exact: true })
    .selectOption(env.companyId);
  return session;
}
async function ensureOwnerProfessionalRole(
  request: APIRequestContext,
  owner: Session,
) {
  const ownerHeaders = headers(owner);
  const spaces = await getJson<{ id: string; nome: string }[]>(
    request,
    `${base}/espacos`,
    ownerHeaders,
  );
  let space = spaces.find(
    (item) => item.nome === "Sala QA de papel acumulado M2",
  );
  if (!space) {
    space = await postJson<{ id: string; nome: string }>(
      request,
      `${base}/espacos`,
      ownerHeaders,
      { nome: "Sala QA de papel acumulado M2" },
      201,
    );
  }
  const members = await getJson<
    { usuarioId: string; papel: string; estado: string }[]
  >(request, `${base}/vinculos`, ownerHeaders);
  const ownerIsProfessional = members.some(
    (member) =>
      member.usuarioId === owner.usuario.id &&
      member.papel === "Profissional" &&
      member.estado === "Ativo",
  );
  if (!ownerIsProfessional) {
    const invitation = await postJson<{ id: string; status: string }>(
      request,
      `/api/v2/convites-empresa/empresa/${env.companyId}/proprio-profissional`,
      ownerHeaders,
      {
        periods: Array.from({ length: 7 }, (_, dayOfWeek) => ({
          spaceId: space.id,
          dayOfWeek,
          startsAt: "03:00",
          endsAt: "04:00",
        })),
      },
      201,
    );
    expect(invitation.status).toBe("Pending");
    const accepted = await postJson<{ id: string; status: string }>(
      request,
      `/api/v2/convites-empresa/${invitation.id}/aceitar`,
      ownerHeaders,
      undefined,
      200,
    );
    expect(accepted).toMatchObject({ id: invitation.id, status: "Accepted" });
  }
  ownerProfessionalSpaceId = space.id;
  return space.id;
}
function isoUtcMicroseconds(instant: Date) {
  return instant
    .toISOString()
    .replace(
      /\.(\d{3})Z$/,
      (_match, milliseconds: string) => `.${milliseconds}000Z`,
    );
}
test.beforeAll(async () => {
  const setupRequest = await sessionRequests.newContext();
  try {
    expect(env.container).toMatch(/^agendamentos-ui-qa-[a-z0-9-]+$/);
    expect(env.agendaAiEnabled).toBe(false);
    expect(new URL(env.apiUrl).hostname).toBe("127.0.0.1");
    expect(new URL(env.uiUrl).hostname).toBe("127.0.0.1");

    const admin = await authenticateQaActor(env, "staff");
    const adminHeaders = headers(admin);
    const run = randomUUID();
    const createAccount = async (name: string, role: string) => {
      const account = {
        email: `m2-${role}-${run}@example.test`,
        password: `Qa!9${randomUUID()}`,
      };
      const invitation = await setupRequest.post(
        env.apiUrl + "/api/contas/convites",
        {
          headers: adminHeaders,
          data: { email: account.email, nome: name, gerenciaContas: false },
        },
      );
      expect(invitation.status()).toBe(200);
      const { token } = (await invitation.json()) as { token: string };
      const defined = await setupRequest.post(
        env.apiUrl + "/api/acesso/definir-senha",
        {
          headers: { "X-Agenda-Request": "1" },
          data: { token, senha: account.password },
        },
      );
      expect(defined.status()).toBe(204);
      return account;
    };

    const ownerAccount = await createAccount(`Titular M2 QA ${run}`, "owner");
    const providerAccount = await createAccount(
      `Profissional M2 QA ${run}`,
      "professional",
    );
    expiryTestProfessionalAccount = await createAccount(
      `Profissional de expiração M2 QA ${run}`,
      "expiry",
    );
    const owner = await authenticateQaActor(
      { ...env, accounts: { ...env.accounts, staff: ownerAccount } },
      "staff",
    );
    const provider = await authenticateQaActor(
      { ...env, accounts: { ...env.accounts, provider: providerAccount } },
      "provider",
    );
    const ownerHeaders = headers(owner);
    const providerHeaders = headers(provider);

    const company = await postJson<{ id: string }>(
      setupRequest,
      "/api/v2/empresas",
      ownerHeaders,
      { nome: `Empresa M2 QA ${run}` },
      201,
    );
    const start = new Date(Date.now() - 60_000);
    const end = new Date(start.getTime() + 7 * 24 * 60 * 60 * 1000);
    await postJson(
      setupRequest,
      `/api/v2/administracao/empresas/${company.id}/ciclos-pagos`,
      adminHeaders,
      {
        commandId: randomUUID(),
        startsAtUtc: isoUtcMicroseconds(start),
        endsAtUtc: isoUtcMicroseconds(end),
        spaceLimit: 10,
        evidenceReference: `SINT-M2-${run}`,
      },
      200,
    );
    const space = await postJson<{ id: string }>(
      setupRequest,
      `/api/v2/empresas/${company.id}/espacos`,
      ownerHeaders,
      { nome: `Sala M2 QA ${run}` },
      201,
    );
    companySpaceId = space.id;
    await postJson<{ id: string }>(
      setupRequest,
      `/api/v2/empresas/${company.id}/clientes`,
      ownerHeaders,
      {
        name: "Cliente empresa QA",
        email: `cliente-m2-${run}@example.test`,
        mobile: "85900000001",
      },
      201,
    );
    await postJson<{ id: string }>(
      setupRequest,
      `/api/v2/empresas/${company.id}/servicos`,
      ownerHeaders,
      { name: "Consulta empresa QA", durationMinutes: 30, price: 60 },
      201,
    );
    const providerInvitation = await postJson<{ id: string }>(
      setupRequest,
      `/api/v2/convites-empresa/empresa/${company.id}`,
      ownerHeaders,
      {
        email: providerAccount.email,
        role: "Profissional",
        periods: Array.from({ length: 7 }, (_, dayOfWeek) => ({
          spaceId: space.id,
          dayOfWeek,
          startsAt: "08:00",
          endsAt: "18:00",
        })),
      },
      201,
    );
    await postJson(
      setupRequest,
      `/api/v2/convites-empresa/${providerInvitation.id}/aceitar`,
      providerHeaders,
      undefined,
      200,
    );

    env.accounts = {
      ...env.accounts,
      staff: ownerAccount,
      provider: providerAccount,
    };
    env.companyId = company.id;
    env.professionalId = provider.usuario.id;
    base = `/api/v2/empresas/${env.companyId}`;
    exceptionBase = `${base}/agendamentos/excecoes`;
    await ensureOwnerProfessionalRole(setupRequest, owner);
  } finally {
    await setupRequest.dispose();
  }
});
function nextLocalMinute(minutesAhead: number) {
  const instant = new Date(Date.now() + minutesAhead * 60_000);
  instant.setSeconds(0, 0);
  const parts = new Intl.DateTimeFormat("en-CA", {
    timeZone: "America/Fortaleza",
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
    hour: "2-digit",
    minute: "2-digit",
    hourCycle: "h23",
  })
    .formatToParts(instant)
    .reduce<Record<string, string>>((result, part) => {
      if (part.type !== "literal") result[part.type] = part.value;
      return result;
    }, {});
  return {
    date: `${parts.year}-${parts.month}-${parts.day}`,
    startTime: `${parts.hour}:${parts.minute}`,
  };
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

test("M2 real no celular: a mesma pessoa aceita separadamente como profissional e proprietário", async ({
  page,
  request,
}) => {
  test.setTimeout(240000);
  expect(env.container).toMatch(/^agendamentos-ui-qa-[a-z0-9-]+$/);
  expect(env.agendaAiEnabled).toBe(false);
  await page.setViewportSize({ width: 390, height: 844 });
  const owner = await authenticateQaActor(env, "staff");
  const ownerHeaders = headers(owner);
  const spaceId = await ensureOwnerProfessionalRole(request, owner);
  await openCompanyAgenda(page, "staff");
  const accumulated = await prepareAndCreate(
    page,
    request,
    ownerHeaders,
    "22:00",
    { professionalId: owner.usuario.id, spaceId },
  );
  expect(accumulated.created).toMatchObject({
    professionalId: owner.usuario.id,
    status: "AwaitingBoth",
  });
  expect(accumulated.created.allowedActions).toContain("AcceptCompany");
  expect(accumulated.created.allowedActions).toContain("AcceptProfessional");
  await noBookingAt(request, ownerHeaders, "22:00");

  const companyDecision = await decide(
    page,
    "22:00",
    "aceitar-empresa",
    "Aceitar pela empresa",
  );
  expect(companyDecision).toMatchObject({
    status: "AwaitingProfessional",
    professional: { accepted: false },
    company: { accepted: true },
    bookingId: null,
    reservationHeld: false,
  });
  expect(companyDecision.allowedActions).toContain("AcceptProfessional");
  expect(companyDecision.allowedActions).not.toContain("AcceptCompany");

  const professionalDecision = await decide(
    page,
    "22:00",
    "aceitar-profissional",
    "Aceitar como profissional",
  );
  expect(professionalDecision).toMatchObject({
    status: "Effective",
    effectiveStatus: "Effective",
    professional: { accepted: true },
    company: { accepted: true },
    reservationHeld: false,
  });
  expect(professionalDecision.bookingId).toMatch(/^[0-9a-f-]{36}$/i);
  const bookings = await getJson<BookingDto[]>(
    request,
    `${base}/agendamentos?from=${env.seedDate}&to=${env.seedDate}`,
    ownerHeaders,
  );
  expect(bookings).toContainEqual(
    expect.objectContaining({
      id: professionalDecision.bookingId,
      date: env.seedDate,
      startTime: "22:00",
      professionalId: owner.usuario.id,
      customerId: accumulated.customerId,
      serviceId: accumulated.serviceId,
      spaceId,
    }),
  );
});

test("M2 real: recusa e desistência antes ou depois do primeiro aceite", async ({
  page,
  request,
}) => {
  test.setTimeout(300000);
  const owner = await authenticateQaActor(env, "staff");
  const ownerHeaders = headers(owner);
  const providerHeaders = headers(await authenticateQaActor(env, "provider"));

  await openCompanyAgenda(page, "staff");
  const declined = await prepareAndCreate(page, request, ownerHeaders, "02:00");
  await openCompanyAgenda(page, "provider");
  const declineResult = await decide(
    page,
    "02:00",
    "recusar",
    "Recusar proposta",
  );
  expect(declineResult).toMatchObject({
    status: "Declined",
    effectiveStatus: "Declined",
    bookingId: null,
    allowedActions: [],
  });
  await expect(proposalCard(page, "02:00")).toContainText("Recusada");
  await expect(
    proposalCard(page, "02:00").getByRole("button", {
      name: /Aceitar|Recusar|Desistir/,
    }),
  ).toHaveCount(0);
  await noBookingAt(request, ownerHeaders, "02:00");

  await openCompanyAgenda(page, "staff");
  await prepareAndCreate(page, request, ownerHeaders, "02:30");
  const ownerWithdrawal = await decide(
    page,
    "02:30",
    "desistir",
    "Desistir da proposta",
  );
  expect(ownerWithdrawal).toMatchObject({
    status: "Withdrawn",
    effectiveStatus: "Withdrawn",
    professional: { accepted: false },
    company: { accepted: false },
    bookingId: null,
    allowedActions: [],
  });
  await noBookingAt(request, ownerHeaders, "02:30");

  await openCompanyAgenda(page, "staff");
  await prepareAndCreate(page, request, ownerHeaders, "03:00");
  const ownerAccepted = await decide(
    page,
    "03:00",
    "aceitar-empresa",
    "Aceitar pela empresa",
  );
  expect(ownerAccepted.status).toBe("AwaitingProfessional");
  expect(ownerAccepted.allowedActions).toContain("Withdraw");
  const ownerAcceptedWithdrawal = await decide(
    page,
    "03:00",
    "desistir",
    "Desistir da proposta",
  );
  expect(ownerAcceptedWithdrawal).toMatchObject({
    status: "Withdrawn",
    professional: { accepted: false },
    company: { accepted: true },
    bookingId: null,
    allowedActions: [],
  });
  await noBookingAt(request, ownerHeaders, "03:00");

  await openCompanyAgenda(page, "staff");
  await prepareAndCreate(page, request, ownerHeaders, "03:30");
  await openCompanyAgenda(page, "provider");
  const providerAccepted = await decide(
    page,
    "03:30",
    "aceitar-profissional",
    "Aceitar como profissional",
  );
  expect(providerAccepted.status).toBe("AwaitingOwner");
  expect(providerAccepted.allowedActions).toContain("Withdraw");
  const providerAcceptedWithdrawal = await decide(
    page,
    "03:30",
    "desistir",
    "Desistir da proposta",
  );
  expect(providerAcceptedWithdrawal).toMatchObject({
    status: "Withdrawn",
    professional: { accepted: true },
    company: { accepted: false },
    bookingId: null,
    allowedActions: [],
  });
  await noBookingAt(request, ownerHeaders, "03:30");

  const stored = await getJson<ProposalDto>(
    request,
    `${exceptionBase}/propostas/${declined.created.id}`,
    providerHeaders,
  );
  expect(stored).toMatchObject({ status: "Declined", bookingId: null });
});

test("M2 real no celular: proposta expirada aparece encerrada e sem decisões", async ({
  page,
  request,
}) => {
  test.setTimeout(300000);
  const owner = await authenticateQaActor(env, "staff");
  const ownerHeaders = headers(owner);
  expect(expiryTestProfessionalAccount).not.toBeNull();
  const expirySpace = await postJson<{ id: string }>(
    request,
    `${base}/espacos`,
    ownerHeaders,
    { nome: `Sala M2 QA sem períodos ${randomUUID()}` },
    201,
  );
  const expiryAgreementSpace = await postJson<{ id: string }>(
    request,
    `${base}/espacos`,
    ownerHeaders,
    { nome: `Sala M2 QA acordo expiração ${randomUUID()}` },
    201,
  );
  const expiryProfessional = await authenticateQaActor(
    {
      ...env,
      accounts: {
        ...env.accounts,
        provider: expiryTestProfessionalAccount!,
      },
    },
    "provider",
  );
  expect(expiryProfessional.usuario.id).not.toBe(owner.usuario.id);
  expect(expiryProfessional.usuario.id).not.toBe(env.professionalId);
  const expiryInvitation = await postJson<{ id: string }>(
    request,
    `/api/v2/convites-empresa/empresa/${env.companyId}`,
    ownerHeaders,
    {
      email: expiryTestProfessionalAccount!.email,
      role: "Profissional",
      periods: Array.from({ length: 7 }, (_, dayOfWeek) => ({
        spaceId: expiryAgreementSpace.id,
        dayOfWeek,
        startsAt: "03:00",
        endsAt: "04:00",
      })),
    },
    201,
  );
  await postJson(
    request,
    `/api/v2/convites-empresa/${expiryInvitation.id}/aceitar`,
    headers(expiryProfessional),
    undefined,
    200,
  );
  expect(expirySpace.id).not.toBe(expiryAgreementSpace.id);
  const slot = nextLocalMinute(2);
  const options = await getJson<OptionsDto>(
    request,
    `${exceptionBase}/opcoes?date=${slot.date}`,
    ownerHeaders,
  );
  expect(
    options.professionals.some(
      (professional) => professional.id === expiryProfessional.usuario.id,
    ),
  ).toBe(true);
  expect(options.spaces.some((space) => space.id === expirySpace.id)).toBe(
    true,
  );
  await page.setViewportSize({ width: 390, height: 844 });
  await openCompanyAgenda(page, "staff");
  const expired = await prepareAndCreate(
    page,
    request,
    ownerHeaders,
    slot.startTime,
    {
      date: slot.date,
      professionalId: expiryProfessional.usuario.id,
      spaceId: expirySpace.id,
    },
  );
  expect(expired.created.expiresAtUtc).toBe(expired.created.startsAtUtc);
  await noBookingAt(request, ownerHeaders, slot.startTime, slot.date);
  await expect
    .poll(
      async () =>
        (
          await getJson<ProposalDto>(
            request,
            `${exceptionBase}/propostas/${expired.created.id}`,
            ownerHeaders,
          )
        ).effectiveStatus,
      { timeout: 210000, intervals: [1000, 3000, 5000] },
    )
    .toBe("Expired");

  await openCompanyAgenda(page, "staff");
  await proposalPanel(page)
    .getByRole("button", { name: "Encerradas", exact: true })
    .click();
  const card = proposalCard(page, slot.startTime, slot.date);
  await expect(card).toContainText("Expirada");
  await expect(
    card.getByRole("button", {
      name: /Aceitar|Recusar|Desistir/,
    }),
  ).toHaveCount(0);
  const stored = await getJson<ProposalDto>(
    request,
    `${exceptionBase}/propostas/${expired.created.id}`,
    ownerHeaders,
  );
  expect(stored).toMatchObject({
    effectiveStatus: "Expired",
    effectiveReason: "EXPIRADA",
    bookingId: null,
    allowedActions: [],
  });
});

test("M2 real: conflito criado após o primeiro aceite bloqueia a efetivação final", async ({
  page,
  request,
}) => {
  test.setTimeout(240000);
  const owner = await authenticateQaActor(env, "staff");
  const ownerHeaders = headers(owner);
  const ownerProfessionalSpace = await ensureOwnerProfessionalRole(
    request,
    owner,
  );
  const options = await getJson<OptionsDto>(
    request,
    `${exceptionBase}/opcoes?date=${env.seedDate}`,
    ownerHeaders,
  );
  const exceptionSpaceId = companySpaceId;
  expect(exceptionSpaceId).not.toBeNull();
  expect(exceptionSpaceId).not.toBe(ownerProfessionalSpace);
  expect(options.spaces.some((space) => space.id === exceptionSpaceId)).toBe(
    true,
  );
  await openCompanyAgenda(page, "staff");
  const startTime = "03:00";
  const pending = await prepareAndCreate(
    page,
    request,
    ownerHeaders,
    startTime,
    { professionalId: owner.usuario.id, spaceId: exceptionSpaceId! },
  );
  expect(Date.parse(pending.created.startsAtUtc)).toBeGreaterThan(Date.now());
  const firstAcceptance = await decide(
    page,
    startTime,
    "aceitar-empresa",
    "Aceitar pela empresa",
  );
  expect(firstAcceptance).toMatchObject({
    status: "AwaitingProfessional",
    bookingId: null,
    reservationHeld: false,
  });
  await noBookingAt(request, ownerHeaders, startTime);

  const competingBooking = await postJson<BookingDto>(
    request,
    `${base}/agendamentos`,
    ownerHeaders,
    {
      customerId: pending.customerId,
      serviceId: pending.serviceId,
      professionalId: owner.usuario.id,
      spaceId: ownerProfessionalSpace,
      date: env.seedDate,
      startTime,
    },
    201,
  );
  expect(competingBooking).toMatchObject({
    customerId: pending.customerId,
    serviceId: pending.serviceId,
    professionalId: owner.usuario.id,
    spaceId: ownerProfessionalSpace,
    date: env.seedDate,
    startTime,
  });
  const conflictedPreviewResponse = await request.post(
    env.apiUrl + `${exceptionBase}/previa`,
    {
      headers: ownerHeaders,
      data: {
        professionalId: owner.usuario.id,
        spaceId: exceptionSpaceId,
        serviceId: pending.serviceId,
        date: env.seedDate,
        startTime,
      },
    },
  );
  expect(conflictedPreviewResponse.status()).toBe(200);
  const conflictedPreview =
    (await conflictedPreviewResponse.json()) as PreviewDto;
  expect(conflictedPreview).toMatchObject({
    canPrepareException: false,
    reservationCreated: false,
  });
  expect(
    conflictedPreview.conflicts.map((conflict) => conflict.code),
  ).toContain("PROFISSIONAL_OCUPADO");

  await openCompanyAgenda(page, "staff");
  const response = await submitDecision(
    page,
    startTime,
    "aceitar-profissional",
    "Aceitar como profissional",
  );
  expect(response.status()).toBe(409);
  expect(response.headers()["cache-control"]).toContain("no-store");
  expect(await response.json()).toMatchObject({
    codigo: "M2_HORARIO_INDISPONIVEL",
    mensagem: "A proposta precisa ser consultada novamente antes de continuar.",
  });
  await expect(page.getByRole("alert")).toContainText(
    "A proposta precisa ser consultada novamente antes de continuar.",
  );
  const stored = await getJson<ProposalDto>(
    request,
    `${exceptionBase}/propostas/${pending.created.id}`,
    ownerHeaders,
  );
  expect(stored).toMatchObject({
    status: "AwaitingProfessional",
    effectiveStatus: "AwaitingProfessional",
    professional: { accepted: false },
    company: { accepted: true },
    bookingId: null,
    allowedActions: expect.arrayContaining(["AcceptProfessional"]),
  });
  const bookings = await getJson<BookingDto[]>(
    request,
    `${base}/agendamentos?from=${env.seedDate}&to=${env.seedDate}`,
    ownerHeaders,
  );
  expect(
    bookings.filter(
      (booking) =>
        booking.date === env.seedDate && booking.startTime === startTime,
    ),
  ).toEqual([expect.objectContaining({ id: competingBooking.id })]);
});

test("M2 real no celular: resposta perdida é reconciliada pelo comando aplicado", async ({
  page,
  request,
}) => {
  test.setTimeout(240000);
  const owner = await authenticateQaActor(env, "staff");
  const provider = await authenticateQaActor(env, "provider");
  const ownerHeaders = headers(owner);
  const providerHeaders = headers(provider);
  const startTime = "04:00";
  expect(companySpaceId).not.toBeNull();
  await page.setViewportSize({ width: 390, height: 844 });
  await openCompanyAgenda(page, "staff");
  const pending = await prepareAndCreate(
    page,
    request,
    ownerHeaders,
    startTime,
    { spaceId: companySpaceId! },
  );
  expect(Date.parse(pending.created.startsAtUtc)).toBeGreaterThan(Date.now());
  const first = await decide(
    page,
    startTime,
    "aceitar-empresa",
    "Aceitar pela empresa",
  );
  expect(first).toMatchObject({
    status: "AwaitingProfessional",
    bookingId: null,
  });

  await openCompanyAgenda(page, "provider");
  const decisionPath = `${exceptionBase}/propostas/${pending.created.id}/aceitar-profissional`;
  const decisionUrl = env.apiUrl + decisionPath;
  let commandId: string | null = null;
  let serverStatus: number | null = null;
  let serverResult: ProposalDto | null = null;
  const browserRequests: { method: string; path: string }[] = [];
  page.on("request", (entry) => {
    const path = new URL(entry.url()).pathname;
    if (path.startsWith(exceptionBase))
      browserRequests.push({ method: entry.method(), path });
  });
  const card = proposalCard(page, startTime);
  await card
    .getByRole("button", { name: "Aceitar como profissional", exact: true })
    .click();
  const dialog = page.getByRole("dialog");
  await expect(dialog).toContainText(/Digest consentido:/);
  const requestPromise = page.waitForRequest(
    (entry) =>
      entry.method() === "POST" &&
      new URL(entry.url()).pathname === decisionPath,
  );
  const failurePromise = page.waitForEvent(
    "requestfailed",
    (entry) => new URL(entry.url()).pathname === decisionPath,
  );
  await page.route(decisionUrl, async (route) => {
    commandId = (route.request().postDataJSON() as { commandId: string })
      .commandId;
    const upstream = await route.fetch();
    serverStatus = upstream.status();
    serverResult = (await upstream.json()) as ProposalDto;
    await route.abort("connectionreset");
  });
  await dialog
    .getByRole("button", {
      name: "Aceitar como profissional",
      exact: true,
    })
    .click();
  await requestPromise;
  await failurePromise;
  await page.unroute(decisionUrl);
  expect(serverStatus).toBe(200);
  expect(serverResult).toMatchObject({
    status: "Effective",
    effectiveStatus: "Effective",
    professional: { accepted: true },
    company: { accepted: true },
  });
  expect(commandId).toMatch(/^[0-9a-f-]{36}$/i);

  await expect(
    page.getByText(
      "O comando foi confirmado e o estado atual da proposta foi atualizado.",
      { exact: true },
    ),
  ).toBeVisible();
  await proposalPanel(page)
    .getByRole("button", { name: "Encerradas", exact: true })
    .click();
  await expect(proposalCard(page, startTime)).toContainText(
    "Atendimento efetivado",
  );
  expect(
    browserRequests.filter(
      (entry) => entry.method === "POST" && entry.path === decisionPath,
    ),
  ).toHaveLength(1);
  expect(
    browserRequests.some(
      (entry) =>
        entry.method === "GET" &&
        entry.path === `${exceptionBase}/comandos/${commandId}`,
    ),
  ).toBe(true);
  const command = await getJson<{
    state: string;
    kind: string;
    proposalId: string;
  }>(request, `${exceptionBase}/comandos/${commandId}`, providerHeaders);
  expect(command).toMatchObject({
    state: "Applied",
    kind: "AcceptProfessional",
    proposalId: pending.created.id,
  });
  const bookings = await getJson<BookingDto[]>(
    request,
    `${base}/agendamentos?from=${env.seedDate}&to=${env.seedDate}`,
    ownerHeaders,
  );
  expect(bookings).toContainEqual(
    expect.objectContaining({
      id: serverResult!.bookingId,
      date: env.seedDate,
      startTime,
      customerId: pending.customerId,
      serviceId: pending.serviceId,
      professionalId: env.professionalId,
      spaceId: pending.spaceId,
    }),
  );
});
