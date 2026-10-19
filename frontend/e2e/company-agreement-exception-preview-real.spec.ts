import { expect, test, type APIRequestContext } from "@playwright/test";
import { execFileSync } from "node:child_process";
import { randomBytes } from "node:crypto";
import { readFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { authenticateQaActor, openQaSession } from "./qa-session";

const manifestPath = process.env.QA_ENV_FILE;
if (!manifestPath) throw new Error("A jornada exige manifesto sintético QA.");
const env = JSON.parse(readFileSync(manifestPath, "utf8")) as {
  uiUrl: string;
  apiUrl: string;
  container: string;
  pgPort: string | number;
  agendaAiEnabled: boolean;
  seedDate: string;
  professionalId: string;
  companyId: string;
  accounts: {
    staff: { email: string; password: string };
    provider: { email: string; password: string };
  };
};
type Headers = { Authorization: string; "X-Agenda-Request": string };
type Options = {
  contractVersion: string;
  companyId: string;
  canPreview: boolean;
  operationEnabled: boolean;
  professionals: {
    id: string;
    membershipId: string;
    currentInvitationId: string;
    rootInvitationId: string;
  }[];
  spaces: { id: string; name: string }[];
  services: { id: string; name: string }[];
};
type Preview = {
  contractVersion: string;
  companyId: string;
  professionalId: string;
  spaceId: string;
  serviceId: string;
  price: number;
  durationMinutes: number;
  date: string;
  startTime: string;
  endTime: string;
  withinAgreement: boolean;
  canPrepareException: boolean;
  financialTermsState: "Known" | "Unknown";
  conflicts: { code: string; message: string }[];
  agreement: {
    membershipId: string;
    currentInvitationId: string;
    rootInvitationId: string;
    periods: {
      spaceId: string;
      spaceName: string;
      dayOfWeek: number;
      startsAt: string;
      endsAt: string;
    }[];
  };
  approvals: {
    professional: { required: boolean; accepted: boolean };
    company: { required: boolean; accepted: boolean };
  };
  reservationCreated: boolean;
};
const tables = [
  "Empresas",
  "EspacosEmpresa",
  "VinculosEmpresa",
  "PermissoesVinculo",
  "ConvitesEmpresa",
  "PeriodosContratados",
  "SolicitacoesSaidaVinculo",
  "ClientesContextuais",
  "RevisoesClientesSemelhantes",
  "ServicosContextuais",
  "AgendamentosContextuais",
  "PropostasMudancaAtendimento",
  "ConfiguracoesAgendaParticular",
  "NotificationJobs",
  "LocalInboxEntries",
  "AuditEvents",
  "SubscriptionPaidCycles",
  "FinancialTermsVersions",
  "FinancialTermsNotices",
  "BookingFinancialSnapshots",
];
function inventory() {
  if (
    !/^agendamentos-ui-qa-[a-z0-9-]+$/.test(env.container) ||
    env.agendaAiEnabled !== false
  )
    throw new Error(
      "O inventário aceita somente PostgreSQL descartável de QA com IA desligada.",
    );
  const commandEnvironment = { ...process.env };
  for (const key of [
    "DOCKER_HOST",
    "DOCKER_CONTEXT",
    "DOCKER_TLS",
    "DOCKER_TLS_VERIFY",
    "DOCKER_CERT_PATH",
  ])
    delete commandEnvironment[key];
  const docker = (args: string[]) =>
    execFileSync("docker", ["--host=unix:///var/run/docker.sock", ...args], {
      env: commandEnvironment,
      encoding: "utf8",
      stdio: "pipe",
      timeout: 15000,
    });
  const ports = JSON.parse(
    docker([
      "inspect",
      "--format",
      "{{json .NetworkSettings.Ports}}",
      env.container,
    ]),
  ) as Record<string, { HostIp: string; HostPort: string }[]>;
  if (
    !ports["5432/tcp"]?.some(
      (port) =>
        port.HostIp === "127.0.0.1" &&
        Number(port.HostPort) === Number(env.pgPort),
    )
  )
    throw new Error(
      "O container não corresponde ao PostgreSQL loopback do manifesto.",
    );
  const entries = tables.map(
    (table) =>
      `'${table}', (SELECT coalesce(jsonb_agg(to_jsonb(entry) ORDER BY to_jsonb(entry)::text), '[]'::jsonb) FROM "${table}" entry)`,
  );
  return JSON.parse(
    docker([
      "exec",
      env.container,
      "psql",
      "-U",
      "agendamentos",
      "-d",
      "agendamentos",
      "-v",
      "ON_ERROR_STOP=1",
      "-qAt",
      "-c",
      `BEGIN ISOLATION LEVEL REPEATABLE READ READ ONLY; SELECT jsonb_build_object(${entries.join(",")}); COMMIT;`,
    ]),
  ) as Record<string, unknown[]>;
}
function enablePilot(companyId: string, zone: string) {
  const entries = readFileSync(
    path.join(path.dirname(manifestPath!), "postgres.env"),
    "utf8",
  )
    .trim()
    .split(/\r?\n/)
    .map((line) => {
      const separator = line.indexOf("=");
      return [line.slice(0, separator), line.slice(separator + 1)];
    });
  const values = Object.fromEntries(entries);
  const port = Number(env.pgPort);
  if (!values.POSTGRES_PASSWORD || !Number.isInteger(port) || port <= 0)
    throw new Error("O manifesto não contém a configuração local de QA.");
  const commandEnvironment: Record<string, string | undefined> = {
    ...process.env,
    ConnectionStrings__Default: `Host=127.0.0.1;Port=${port};Database=agendamentos;Username=agendamentos;Password=${values.POSTGRES_PASSWORD}`,
    Agenda__TimeZoneId: zone,
    AgendaAi__Enabled: "false",
    AgendaAssistant__Enabled: "false",
  };
  delete commandEnvironment.PORT;
  try {
    execFileSync(
      "dotnet",
      [
        fileURLToPath(
          new URL(
            "../../backend/Agendamentos.Api/bin/Release/net10.0/Agendamentos.Api.dll",
            import.meta.url,
          ),
        ),
        "set-company-pilot",
        "--company-id",
        companyId,
        "--enabled",
        "true",
        "--reason",
        "QA sintético isolado da prévia M2",
      ],
      { env: commandEnvironment, stdio: "pipe", timeout: 60000 },
    );
  } catch {
    throw new Error(
      "Não foi possível habilitar o piloto no banco local de QA.",
    );
  }
}
async function post<T>(
  request: APIRequestContext,
  endpoint: string,
  headers: Headers,
  data?: unknown,
  status = 201,
) {
  const response = await request.post(env.apiUrl + endpoint, {
    headers,
    ...(data === undefined ? {} : { data }),
  });
  expect(response.status()).toBe(status);
  return response.json() as Promise<T>;
}
async function createProfessional(
  request: APIRequestContext,
  headers: Headers,
  suffix: string,
) {
  const email = `m2-professional-${suffix}@example.test`;
  const name = `Profissional sintético M2 ${suffix}`;
  const password = `Qa!9${randomBytes(16).toString("hex")}`;
  const invitation = await post<{ token: string }>(
    request,
    "/api/contas/convites",
    headers,
    {
      nome: name,
      email,
      gerenciaContas: false,
    },
    200,
  );
  const defined = await request.post(env.apiUrl + "/api/acesso/definir-senha", {
    headers: { "X-Agenda-Request": "1" },
    data: { token: invitation.token, senha: password },
  });
  expect(defined.status()).toBe(204);
  const session = await authenticateQaActor({
    ...env,
    accounts: { staff: { email, password } },
  });
  return { email, name, session };
}

for (const width of [1440, 390]) {
  test(`prévia M2 readonly com API/PostgreSQL reais em ${width}px`, async ({
    page,
    request,
  }, testInfo) => {
    test.setTimeout(180000);
    await page.setViewportSize({ width, height: 1000 });
    const owner = await authenticateQaActor(env);
    const suffix = `${width}-${randomBytes(8).toString("hex")}`;
    const headers: Headers = {
      Authorization: `Bearer ${owner.accessToken}`,
      "X-Agenda-Request": "1",
    };
    const professional = await createProfessional(request, headers, suffix);
    const professionalId = professional.session.usuario.id;
    const providerHeaders: Headers = {
      Authorization: `Bearer ${professional.session.accessToken}`,
      "X-Agenda-Request": "1",
    };
    expect(professional.session.usuario.nome).toBe(professional.name);
    const zoneResponse = await request.get(
      env.apiUrl + "/api/v2/fuso-horario",
      { headers },
    );
    expect(zoneResponse.status()).toBe(200);
    const zone = (await zoneResponse.json()).timeZoneId as string;
    const company = await post<{ id: string; nome: string }>(
      request,
      "/api/v2/empresas",
      headers,
      { nome: `Empresa sintética prévia M2 ${suffix}` },
    );
    const base = `/api/v2/empresas/${company.id}`;
    const space = await post<{ id: string; nome: string }>(
      request,
      base + "/espacos",
      headers,
      { nome: `Sala sintética M2 ${width}` },
    );
    enablePilot(company.id, zone);
    const weekday = new Date(env.seedDate + "T12:00:00Z").getUTCDay();
    const agreedHour = width === 1440 ? "06" : "07";
    const invitation = await post<{ id: string }>(
      request,
      `/api/v2/convites-empresa/empresa/${company.id}`,
      headers,
      {
        email: professional.email,
        role: "Profissional",
        periods: [
          {
            spaceId: space.id,
            dayOfWeek: weekday,
            startsAt: `${agreedHour}:00`,
            endsAt: `${agreedHour}:30`,
          },
        ],
      },
    );
    await post(
      request,
      `/api/v2/convites-empresa/${invitation.id}/aceitar`,
      providerHeaders,
      undefined,
      200,
    );
    const service = await post<{ id: string; name: string }>(
      request,
      base + "/servicos",
      headers,
      {
        name: `Serviço sintético prospectivo M2 ${suffix}`,
        durationMinutes: 15,
        price: 73.5,
      },
    );
    const privateCompany = await post<{ id: string; nome: string }>(
      request,
      "/api/v2/empresas",
      headers,
      {
        nome: `Empresa privada de conflito M2 ${suffix}`,
      },
    );
    const privateBase = `/api/v2/empresas/${privateCompany.id}`;
    const privateSpace = await post<{ id: string }>(
      request,
      privateBase + "/espacos",
      headers,
      { nome: `Espaço privado M2 ${suffix}` },
    );
    enablePilot(privateCompany.id, zone);
    const privateInvitation = await post<{ id: string }>(
      request,
      `/api/v2/convites-empresa/empresa/${privateCompany.id}`,
      headers,
      {
        email: professional.email,
        role: "Profissional",
        periods: [
          {
            spaceId: privateSpace.id,
            dayOfWeek: weekday,
            startsAt: "10:00",
            endsAt: "12:00",
          },
        ],
      },
    );
    await post(
      request,
      `/api/v2/convites-empresa/${privateInvitation.id}/aceitar`,
      providerHeaders,
      undefined,
      200,
    );
    const privateCustomerName = `Cliente privado de conflito M2 ${suffix}`;
    const privateCustomer = await post<{ id: string }>(
      request,
      privateBase + "/clientes",
      headers,
      {
        name: privateCustomerName,
        email: `private-m2-${suffix}@example.test`,
        mobile: "00000000000",
      },
    );
    const privateService = await post<{ id: string }>(
      request,
      privateBase + "/servicos",
      headers,
      {
        name: `Serviço privado M2 ${suffix}`,
        durationMinutes: 30,
        price: 200,
      },
    );
    const privateBooking = await post<{ id: string }>(
      request,
      privateBase + "/agendamentos",
      headers,
      {
        customerId: privateCustomer.id,
        serviceId: privateService.id,
        professionalId,
        spaceId: privateSpace.id,
        date: env.seedDate,
        startTime: "11:00",
      },
    );
    await expect
      .poll(
        async () => {
          const response = await request.get(
            env.apiUrl + privateBase + "/comunicacao",
            { headers },
          );
          expect(response.status()).toBe(200);
          const messages = (await response.json()) as {
            items: { bookingId: string; kind: string; status: string }[];
          };
          return messages.items.find(
            (item) =>
              item.bookingId === privateBooking.id &&
              item.kind === "Confirmation",
          )?.status;
        },
        { timeout: 45000 },
      )
      .toBe("Captured");
    const beforeOptions = inventory();
    const optionsResponse = await request.get(
      `${env.apiUrl}${base}/agendamentos/excecoes/opcoes?date=${env.seedDate}`,
      { headers },
    );
    expect(optionsResponse.status()).toBe(200);
    expect(optionsResponse.headers()["cache-control"]).toContain("no-store");
    const options = (await optionsResponse.json()) as Options;
    expect(options).toMatchObject({
      contractVersion: "m2-preview-v0.1",
      companyId: company.id,
      canPreview: true,
      operationEnabled: true,
    });
    expect(options.professionals).toEqual([
      {
        id: professionalId,
        name: professional.name,
        membershipId: expect.any(String),
        currentInvitationId: invitation.id,
        rootInvitationId: invitation.id,
      },
    ]);
    expect(options.spaces).toEqual([{ id: space.id, name: space.nome }]);
    expect(options.services).toEqual([
      {
        id: service.id,
        name: service.name,
        professionalId: null,
        durationMinutes: 15,
        price: 73.5,
      },
    ]);
    expect(inventory()).toEqual(beforeOptions);
    const membershipId = options.professionals[0].membershipId;
    const writes: { method: string; path: string }[] = [];
    page.on("request", (entry) => {
      const pathname = new URL(entry.url()).pathname;
      if (
        pathname.startsWith("/api/") &&
        entry.method() !== "GET" &&
        !pathname.startsWith("/api/auth/") &&
        !pathname.endsWith("/excecoes/previa")
      )
        writes.push({ method: entry.method(), path: pathname });
    });
    await openQaSession(page, env, "/agenda");
    const beforeUiOptions = inventory();
    await page
      .getByRole("combobox", { name: "Agenda", exact: true })
      .selectOption(company.id);
    const panel = page.getByRole("region", {
      name: "Prévia de exceção pontual ao acordo",
      exact: true,
    });
    await panel
      .getByLabel("Data da exceção pontual", { exact: true })
      .fill(env.seedDate);
    await panel
      .getByRole("combobox", { name: "Profissional da exceção", exact: true })
      .selectOption(professionalId);
    await panel
      .getByRole("combobox", { name: "Espaço da exceção", exact: true })
      .selectOption(space.id);
    await panel
      .getByRole("combobox", { name: "Serviço da exceção", exact: true })
      .selectOption(service.id);
    expect(inventory()).toEqual(beforeUiOptions);
    const result = panel.getByRole("region", {
      name: "Resultado da prévia de exceção",
      exact: true,
    });
    async function consult(startTime: string) {
      await panel
        .getByLabel("Hora de início da exceção", { exact: true })
        .fill(startTime);
      await expect(result).toHaveCount(0);
      const before = inventory();
      const response = page.waitForResponse(
        (entry) =>
          new URL(entry.url()).pathname ===
            base + "/agendamentos/excecoes/previa" &&
          entry.request().method() === "POST",
      );
      await panel
        .getByRole("button", {
          name: "Consultar prévia da exceção",
          exact: true,
        })
        .click();
      const received = await response;
      expect(received.status()).toBe(200);
      expect(received.headers()["cache-control"]).toContain("no-store");
      expect(received.request().postDataJSON()).toEqual({
        professionalId,
        spaceId: space.id,
        serviceId: service.id,
        date: env.seedDate,
        startTime,
      });
      const data = (await received.json()) as Preview;
      expect(data).toMatchObject({
        contractVersion: "m2-preview-v0.2",
        previewDigest: expect.stringMatching(/^[0-9A-F]{64}$/),
        companyId: company.id,
        professionalId,
        spaceId: space.id,
        serviceId: service.id,
        price: 73.5,
        durationMinutes: 15,
        date: env.seedDate,
        reservationCreated: false,
        approvals: {
          professional: { required: true, accepted: false },
          company: { required: true, accepted: false },
        },
        agreement: {
          membershipId,
          currentInvitationId: invitation.id,
          rootInvitationId: invitation.id,
          periods: [
            {
              spaceId: space.id,
              spaceName: space.nome,
              dayOfWeek: weekday,
              startsAt: `${agreedHour}:00`,
              endsAt: `${agreedHour}:30`,
            },
          ],
        },
      });
      for (const key of [
        "monetaryTerms",
        "financialTermsVersionId",
        "requiresAbsenceApproval",
        "customerId",
        "bookingId",
      ])
        expect(data).not.toHaveProperty(key);
      await expect(result).toBeVisible();
      await expect(result).toContainText(`${agreedHour}:00–${agreedHour}:30`);
      await expect(result).toContainText("Nenhuma reserva foi criada");
      await expect(
        result.getByText("Obrigatório · ainda não recebido", { exact: true }),
      ).toHaveCount(2);
      expect(inventory()).toEqual(before);
      return data;
    }
    const outside = await consult("19:00");
    expect(outside).toMatchObject({
      startTime: "19:00",
      endTime: "19:15",
      withinAgreement: false,
      canPrepareException: true,
      financialTermsState: "Unknown",
      conflicts: [],
    });
    await expect(result).toContainText("Desconhecidas para essa data");
    await expect(result).toContainText("dois aceites continuam pendentes");
    await page.screenshot({
      path: testInfo.outputPath("m2-preview-unknown.png"),
      fullPage: true,
    });
    const covered = await consult(`${agreedHour}:00`);
    expect(covered).toMatchObject({
      withinAgreement: true,
      canPrepareException: false,
      conflicts: [
        {
          code: "DENTRO_DO_ACORDO",
          message: "O intervalo já pertence ao acordo. Use a marcação comum.",
        },
      ],
    });
    await expect(result).toContainText("já está coberto pelo acordo vigente");
    const conflict = await consult("11:00");
    expect(conflict.withinAgreement).toBe(false);
    expect(conflict.canPrepareException).toBe(false);
    expect(conflict.conflicts.map((item) => item.code)).toEqual([
      "PROFISSIONAL_OCUPADO",
      "PROFISSIONAL_CONTRATADO",
    ]);
    await expect(result).toContainText(
      "O profissional possui impedimento neste intervalo",
    );
    await expect(result).not.toContainText("Cliente empresa QA");
    await expect(result).not.toContainText("Empresa demonstração QA");
    await expect(result).not.toContainText(privateCustomerName);
    await expect(result).not.toContainText(privateCompany.nome);
    const termsPath = `${base}/vinculos/${membershipId}/termos-financeiros`;
    const terms = await post<{ id: string }>(request, termsPath, headers, {
      effectiveFrom: env.seedDate,
      requiresAbsenceApproval: false,
      monetaryTerms: {
        rentCents: 12345,
        rentPeriod: "Monthly",
        commissionPercent: null,
        commissionBasis: null,
        settlementPeriod: "Monthly",
      },
    });
    await post(
      request,
      `${termsPath}/${terms.id}/aceitar`,
      providerHeaders,
      undefined,
      200,
    );
    const known = await consult("19:00");
    expect(known).toMatchObject({
      withinAgreement: false,
      canPrepareException: true,
      financialTermsState: "Known",
      conflicts: [],
    });
    await expect(result).toContainText("Conhecidas para essa data");
    await expect(result).not.toContainText("123,45");
    await expect(result).not.toContainText(terms.id);
    await expect(
      panel.getByRole("button", { name: /confirmar|aceitar|criar|propor/i }),
    ).toHaveCount(0);
    expect(writes).toEqual([]);
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    ).toBe(true);
    await page.screenshot({
      path: testInfo.outputPath("m2-preview-known.png"),
      fullPage: true,
    });
    await testInfo.attach("m2-readonly-evidence", {
      body: JSON.stringify({
        companyId: company.id,
        width,
        inventoryTables: tables,
        previews: [outside, covered, conflict, known].map(
          ({
            withinAgreement,
            canPrepareException,
            financialTermsState,
            conflicts,
            reservationCreated,
          }) => ({
            withinAgreement,
            canPrepareException,
            financialTermsState,
            conflicts,
            reservationCreated,
          }),
        ),
        writes,
      }),
      contentType: "application/json",
    });
  });
}
