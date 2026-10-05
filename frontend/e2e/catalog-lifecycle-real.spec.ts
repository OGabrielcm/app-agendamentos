import {
  test,
  expect,
  type APIRequestContext,
  type Page,
} from "@playwright/test";
import { readFileSync } from "node:fs";
import { execFileSync } from "node:child_process";
import { randomBytes } from "node:crypto";
import { authenticateQaActor, openQaSession } from "./qa-session";

const manifestPath = process.env.QA_ENV_FILE;
if (!manifestPath)
  throw new Error("A jornada exige manifesto de QA sintético.");
const env = JSON.parse(readFileSync(manifestPath, "utf8")) as {
  uiUrl: string;
  apiUrl: string;
  container: string;
  pgPort: number | string;
  agendaAiEnabled: boolean;
  accounts: { staff: { email: string; password: string } };
};

type Headers = Record<string, string>;
type Service = {
  id: string;
  name: string;
  durationMinutes: number;
  price: number;
  active: boolean;
  professionalOwnerId: string | null;
};
type Booking = {
  id: string;
  customerId: string;
  serviceId: string;
  serviceName: string;
  durationMinutes: number;
  price: number;
  date: string;
  startTime: string;
  endTime: string;
  status: string;
  seriesId: string | null;
  seriesIndex: number | null;
  professionalId?: string;
  spaceId?: string;
};
type Proposal = {
  id: string;
  bookingId: string;
  status: string;
  proposedDate: string;
  proposedStartTime: string;
  proposedEndTime: string;
};
type Fixture = {
  contextId: string;
  base: string;
  customerName: string;
  service: Service;
  original: Booking;
  createData: Record<string, string>;
  proposedStartTime: string;
  newStartTime: string;
  inactiveBeforeProposal: boolean;
};

async function create<T>(
  request: APIRequestContext,
  headers: Headers,
  route: string,
  data: unknown,
): Promise<T> {
  const response = await request.post(env.apiUrl + route, { headers, data });
  expect(response.status(), route).toBe(201);
  return response.json() as Promise<T>;
}

async function read<T>(
  request: APIRequestContext,
  headers: Headers,
  route: string,
): Promise<T> {
  const response = await request.get(env.apiUrl + route, { headers });
  expect(response.status(), route).toBe(200);
  return response.json() as Promise<T>;
}

async function createBookingFixture(
  request: APIRequestContext,
  headers: Headers,
  base: string,
  run: string,
  date: string,
  startTime: string,
  professional?: { id: string; spaceId: string; headers: Headers },
) {
  const context = professional ? "empresa" : "particular";
  const customerName = `Cliente catálogo ${context} ${run}`;
  const customer = await create<{ id: string }>(
    request,
    headers,
    `${base}/clientes`,
    {
      name: customerName,
      email: `g3-${context}-${run}@example.test`,
      mobile: "11999990001",
    },
  );
  const service = await create<Service>(
    request,
    professional?.headers ?? headers,
    `${base}/servicos`,
    {
      name: `Consulta catálogo ${context} ${run}`,
      durationMinutes: 30,
      price: 55,
    },
  );
  expect(service.professionalOwnerId).toBe(professional?.id ?? null);
  const createData = {
    customerId: customer.id,
    serviceId: service.id,
    date,
    ...(professional
      ? { professionalId: professional.id, spaceId: professional.spaceId }
      : {}),
  };
  const original = await create<Booking>(
    request,
    headers,
    `${base}/agendamentos`,
    { ...createData, startTime },
  );
  return { base, customerName, service, original, createData };
}

function enableSyntheticPilot(
  companyId: string,
  name: string,
  ownerId: string,
) {
  if (
    !/^agendamentos-ui-qa-[a-z0-9-]+$/.test(env.container) ||
    env.agendaAiEnabled !== false ||
    !/^G3 catálogo sintético [a-z0-9-]+$/.test(name) ||
    ![companyId, ownerId].every((value) => /^[0-9a-f-]{36}$/.test(value))
  )
    throw new Error("O piloto aceita somente a nova empresa sintética de QA.");
  const dockerEnv = { ...process.env };
  for (const key of [
    "DOCKER_HOST",
    "DOCKER_CONTEXT",
    "DOCKER_TLS",
    "DOCKER_TLS_VERIFY",
    "DOCKER_CERT_PATH",
  ])
    delete dockerEnv[key];
  const docker = (args: string[]) =>
    execFileSync("docker", ["--host=unix:///var/run/docker.sock", ...args], {
      env: dockerEnv,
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
  const updated = docker([
    "exec",
    env.container,
    "psql",
    "-U",
    "agendamentos",
    "-d",
    "agendamentos",
    "-v",
    "ON_ERROR_STOP=1",
    "-At",
    "-c",
    `UPDATE "Empresas" SET "PilotoAtivo" = TRUE WHERE "Id" = '${companyId}' AND "Nome" = '${name}' AND "ProprietarioId" = '${ownerId}' AND "AssinaturaAtiva" = FALSE RETURNING "Id";`,
  ]);
  expect(updated.trim().split("\n")).toEqual([companyId, "UPDATE 1"]);
}

async function editService(
  page: Page,
  fixture: Fixture,
  name: string,
  active: boolean,
) {
  await page.getByRole("link", { name: "Atuação", exact: true }).click();
  await page.reload();
  await page
    .getByRole("combobox", { name: "Atuação", exact: true })
    .selectOption(fixture.contextId);
  const row = page.getByRole("listitem").filter({ hasText: name });
  await expect(row).toBeVisible();
  await row.getByRole("button", { name: "Editar", exact: true }).click();
  const editedName = `${fixture.service.name} atualizado`;
  await page.getByLabel("Nome do serviço", { exact: true }).fill(editedName);
  await page.getByLabel("Duração em minutos", { exact: true }).fill("45");
  await page.getByLabel("Preço em reais", { exact: true }).fill("88");
  await page
    .getByRole("checkbox", { name: "Serviço ativo", exact: true })
    .setChecked(active);
  const endpoint = `${fixture.base}/servicos/${fixture.service.id}`;
  const pending = page.waitForResponse(
    (response) =>
      new URL(response.url()).pathname === endpoint &&
      response.request().method() === "PUT",
  );
  await page
    .getByRole("button", { name: "Salvar serviço", exact: true })
    .click();
  expect((await pending).status()).toBe(200);
  await expect(
    page
      .getByRole("status")
      .filter({ hasText: "Serviço atualizado neste contexto." }),
  ).toHaveText("Serviço atualizado neste contexto.");
  const saved = page.getByRole("listitem").filter({ hasText: editedName });
  await expect(saved).toContainText("45 min");
  await expect(saved).toContainText("88,00");
  if (!active) await expect(saved).toContainText("Inativo");
}

async function openBooking(page: Page, fixture: Fixture) {
  await page.getByRole("link", { name: "Agenda", exact: true }).click();
  await page
    .getByRole("combobox", { name: "Agenda", exact: true })
    .selectOption(
      fixture.contextId === "personal" ? "mine" : fixture.contextId,
    );
  await page
    .getByLabel("Data de referência", { exact: true })
    .fill(fixture.original.date);
  await page.getByRole("button", { name: "Dia", exact: true }).click();
  await page.getByRole("button", { name: "Atualizar", exact: true }).click();
  const card = page
    .getByRole("article")
    .filter({ hasText: fixture.customerName })
    .filter({
      has: page.getByText(`${fixture.service.name} · Agendado`, {
        exact: true,
      }),
    });
  await expect(card).toBeVisible();
  return card;
}

for (const width of [1440, 390]) {
  test(`catálogo particular e por profissional preservam snapshots em ${width}px`, async ({
    page,
    request,
  }, testInfo) => {
    test.setTimeout(180000);
    await page.setViewportSize({ width, height: 1000 });
    const session = await openQaSession(page, env, "/atuacao");
    const headers = {
      Authorization: `Bearer ${session.accessToken}`,
      "X-Agenda-Request": "1",
    };
    const run = `${Date.now().toString(36)}-${width}`;
    const dates = Array.from({ length: 16 }, (_, index) =>
      new Date(
        Date.now() + (330 + index * 2 + (width === 390 ? 1 : 0)) * 86400000,
      )
        .toISOString()
        .slice(0, 10),
    );
    const calendar = await read<{
      bookings: Booking[];
      contractedBlocks: { date: string; startTime: string; endTime: string }[];
    }>(
      request,
      headers,
      `/api/v2/minha-agenda?from=${dates[0]}&to=${dates.at(-1)}`,
    );
    const minutes = (value: string) =>
      Number(value.slice(0, 2)) * 60 + Number(value.slice(3, 5));
    const occupied = [
      ...calendar.bookings.filter((item) => item.status !== "Cancelado"),
      ...calendar.contractedBlocks,
    ];
    const available = dates
      .map((date) => ({
        date,
        freeTimes: ["19:00", "20:00", "21:00", "22:00", "23:00"].filter(
          (candidate) =>
            !occupied.some(
              (item) =>
                item.date === date &&
                minutes(item.startTime) < minutes(candidate) + 45 &&
                minutes(item.endTime) > minutes(candidate),
            ),
        ),
      }))
      .find((item) => item.freeTimes.length >= 3);
    expect(available).toBeDefined();
    const { date, freeTimes } = available!;

    const fixtures: Fixture[] = [];
    fixtures.push({
      ...(await createBookingFixture(
        request,
        headers,
        "/api/v2/particular",
        run,
        date,
        freeTimes[0],
      )),
      contextId: "personal",
      proposedStartTime: freeTimes[1],
      newStartTime: freeTimes[2],
      inactiveBeforeProposal: true,
    });

    const companyName = `G3 catálogo sintético ${run}`;
    const company = await create<{ id: string }>(
      request,
      headers,
      "/api/v2/empresas",
      { nome: companyName },
    );
    enableSyntheticPilot(company.id, companyName, session.usuario.id);
    const companyBase = `/api/v2/empresas/${company.id}`;
    const space = await create<{ id: string }>(
      request,
      headers,
      `${companyBase}/espacos`,
      { nome: `Sala catálogo ${run}` },
    );
    const provider = {
      email: `g3-profissional-${run}@example.test`,
      password: `Qa!9${randomBytes(16).toString("hex")}`,
    };
    const account = await request.post(env.apiUrl + "/api/contas/convites", {
      headers,
      data: {
        nome: `Profissional catálogo ${run}`,
        email: provider.email,
        gerenciaContas: false,
      },
    });
    expect(account.status()).toBe(200);
    const invitationToken = (await account.json()) as { token: string };
    const password = await request.post(
      env.apiUrl + "/api/acesso/definir-senha",
      {
        headers: { "X-Agenda-Request": "1" },
        data: { token: invitationToken.token, senha: provider.password },
      },
    );
    expect(password.status()).toBe(204);
    const providerSession = await authenticateQaActor(
      { ...env, accounts: { ...env.accounts, provider } },
      "provider",
    );
    const providerHeaders = {
      Authorization: `Bearer ${providerSession.accessToken}`,
      "X-Agenda-Request": "1",
    };
    const invitation = await create<{ id: string }>(
      request,
      headers,
      `/api/v2/convites-empresa/empresa/${company.id}`,
      {
        email: provider.email,
        role: "Profissional",
        periods: [
          {
            spaceId: space.id,
            dayOfWeek: new Date(date + "T12:00:00Z").getUTCDay(),
            startsAt: "08:00",
            endsAt: "18:00",
          },
        ],
      },
    );
    const accepted = await request.post(
      `${env.apiUrl}/api/v2/convites-empresa/${invitation.id}/aceitar`,
      { headers: providerHeaders },
    );
    expect(accepted.status()).toBe(200);
    const mode = await request.put(
      `${env.apiUrl}${companyBase}/catalogo/configuracao`,
      { headers, data: { modoCatalogo: "PorProfissional" } },
    );
    expect(mode.status()).toBe(200);
    fixtures.push({
      ...(await createBookingFixture(
        request,
        headers,
        companyBase,
        run,
        date,
        "10:00",
        {
          id: providerSession.usuario.id,
          spaceId: space.id,
          headers: providerHeaders,
        },
      )),
      contextId: company.id,
      proposedStartTime: "11:00",
      newStartTime: "12:00",
      inactiveBeforeProposal: false,
    });

    const evidence: unknown[] = [];
    for (const fixture of fixtures) {
      const bookingPath = `${fixture.base}/agendamentos/${fixture.original.id}`;
      const readOriginal = () => read<Booking>(request, headers, bookingPath);
      const readService = () =>
        read<Service>(
          request,
          headers,
          `${fixture.base}/servicos/${fixture.service.id}`,
        );
      const original = await readOriginal();
      const originalSnapshot = {
        serviceId: fixture.service.id,
        serviceName: fixture.service.name,
        durationMinutes: 30,
        price: 55,
      };
      expect(original).toMatchObject(originalSnapshot);
      await editService(page, fixture, fixture.service.name, true);
      expect(await readOriginal()).toEqual(original);
      const updatedName = `${fixture.service.name} atualizado`;
      const current = await readService();
      expect(current).toMatchObject({
        name: updatedName,
        durationMinutes: 45,
        price: 88,
        active: true,
      });
      const newBooking = await create<Booking>(
        request,
        headers,
        `${fixture.base}/agendamentos`,
        { ...fixture.createData, startTime: fixture.newStartTime },
      );
      const readNewBooking = () =>
        read<Booking>(
          request,
          headers,
          `${fixture.base}/agendamentos/${newBooking.id}`,
        );
      const newSnapshot = {
        serviceId: fixture.service.id,
        serviceName: updatedName,
        durationMinutes: 45,
        price: 88,
      };
      expect(await readNewBooking()).toMatchObject(newSnapshot);
      if (fixture.inactiveBeforeProposal)
        await editService(page, fixture, updatedName, false);
      const card = await openBooking(page, fixture);
      await card
        .getByRole("button", { name: "Proposta de mudança", exact: true })
        .click();
      await card
        .getByRole("button", { name: "Propor outro horário", exact: true })
        .click();
      await card.getByLabel("Nova data", { exact: true }).fill(date);
      await card
        .getByLabel("Novo início", { exact: true })
        .fill(fixture.proposedStartTime);
      if (fixture.contextId !== "personal") {
        await expect(
          card.getByText(
            "Neste catálogo, a proposta mantém o profissional atual; você pode mudar o espaço ou o horário.",
          ),
        ).toBeVisible();
        const professionalCombo = card.getByRole("combobox", {
          name: "Profissional da alternativa",
          exact: true,
        });
        await expect(professionalCombo.locator("option")).toHaveCount(2);
        await professionalCombo.selectOption(fixture.createData.professionalId);
        await card
          .getByRole("combobox", { name: "Espaço da alternativa", exact: true })
          .selectOption(fixture.createData.spaceId);
      }
      const proposalResponse = page.waitForResponse(
        (response) =>
          new URL(response.url()).pathname === `${bookingPath}/propostas` &&
          response.request().method() === "POST",
      );
      await card
        .getByRole("button", { name: "Criar proposta", exact: true })
        .click();
      expect((await proposalResponse).status()).toBe(201);
      await expect(
        card
          .getByRole("status")
          .filter({ hasText: "Aguardando resposta do cliente" }),
      ).toContainText("Aguardando resposta do cliente");
      const pending = await read<{ proposal: Proposal }>(
        request,
        headers,
        `${bookingPath}/propostas`,
      );
      expect(pending.proposal.status).toBe("Pending");
      expect(
        minutes(pending.proposal.proposedEndTime) -
          minutes(pending.proposal.proposedStartTime),
      ).toBe(30);
      expect(await readOriginal()).toEqual(original);
      if (!fixture.inactiveBeforeProposal) {
        await editService(page, fixture, updatedName, false);
        expect(
          await read<{ proposal: Proposal }>(
            request,
            headers,
            `${bookingPath}/propostas`,
          ),
        ).toEqual(pending);
      }
      const inactive = await readService();
      expect(inactive.active).toBe(false);
      const refused = await request.post(
        `${env.apiUrl}${fixture.base}/agendamentos`,
        { headers, data: { ...fixture.createData, startTime: "14:00" } },
      );
      expect(refused.status()).toBe(409);
      expect((await refused.json()).codigo).toBe(
        fixture.contextId === "personal"
          ? "CADASTRO_INATIVO"
          : "SERVICO_INDISPONIVEL",
      );
      expect(await readOriginal()).toEqual(original);
      expect(await readNewBooking()).toMatchObject(newSnapshot);
      const linkCard = fixture.inactiveBeforeProposal
        ? card
        : await openBooking(page, fixture);
      const serviceCombo = page.getByRole("combobox", {
        name:
          fixture.contextId === "personal" ? "Serviço" : "Serviço da empresa",
        exact: true,
      });
      if (fixture.contextId !== "personal")
        await page
          .getByRole("combobox", { name: "Profissional", exact: true })
          .selectOption(fixture.createData.professionalId);
      await expect(
        serviceCombo.locator("option").filter({ hasText: updatedName }),
      ).toHaveCount(0);
      const issueResponse = page.waitForResponse(
        (response) =>
          new URL(response.url()).pathname === `${bookingPath}/link-cliente` &&
          response.request().method() === "POST",
      );
      await linkCard
        .getByRole("button", { name: "Link para o cliente", exact: true })
        .click();
      expect((await issueResponse).status()).toBe(200);
      const link = await linkCard
        .getByRole("textbox", { name: "Link do atendimento", exact: true })
        .inputValue();
      expect(
        await page.evaluate(
          () => document.documentElement.scrollWidth <= innerWidth,
        ),
      ).toBe(true);
      await page.screenshot({
        path: testInfo.outputPath(
          `${fixture.contextId === "personal" ? "particular" : "empresa"}-catalog-inactive.png`,
        ),
        fullPage: true,
      });
      await page.goto(link);
      await expect(
        page.getByRole("heading", {
          name: "Proposta de novo horário",
          exact: true,
        }),
      ).toBeVisible();
      await expect(
        page.getByText(fixture.service.name, { exact: false }),
      ).toBeVisible();
      await expect(page.getByText(updatedName, { exact: false })).toHaveCount(
        0,
      );
      await page
        .getByRole("button", { name: "Aceitar novo horário", exact: true })
        .click();
      const acceptResponse = page.waitForResponse(
        (response) =>
          new URL(response.url()).pathname ===
            "/api/v2/cliente/atendimento/proposta/aceitar" &&
          response.request().method() === "POST",
      );
      await page
        .getByRole("button", { name: "Confirmar novo horário", exact: true })
        .click();
      expect((await acceptResponse).status()).toBe(200);
      await expect(
        page.getByRole("heading", { name: "Novo horário aceito", exact: true }),
      ).toBeVisible();
      const after = await readOriginal();
      expect(after.date).toBe(date);
      expect(after.startTime.slice(0, 5)).toBe(fixture.proposedStartTime);
      expect(minutes(after.endTime) - minutes(after.startTime)).toBe(30);
      expect(after).toEqual({
        ...original,
        date: pending.proposal.proposedDate,
        startTime: pending.proposal.proposedStartTime,
        endTime: pending.proposal.proposedEndTime,
      });
      const decided = await read<{ proposal: Proposal }>(
        request,
        headers,
        `${bookingPath}/propostas`,
      );
      expect(decided.proposal.id).toBe(pending.proposal.id);
      expect(decided.proposal.status).toBe("Accepted");
      expect(await readService()).toEqual(inactive);
      expect(await readNewBooking()).toMatchObject(newSnapshot);
      expect(
        await page.evaluate(
          () => document.documentElement.scrollWidth <= innerWidth,
        ),
      ).toBe(true);
      await page.screenshot({
        path: testInfo.outputPath(
          `${fixture.contextId === "personal" ? "particular" : "empresa"}-catalog-accepted.png`,
        ),
        fullPage: true,
      });
      evidence.push({
        context:
          fixture.contextId === "personal" ? "particular" : "PorProfissional",
        serviceId: fixture.service.id,
        bookingId: original.id,
        newBookingId: newBooking.id,
        proposalId: pending.proposal.id,
        inactiveBeforeProposal: fixture.inactiveBeforeProposal,
        originalSnapshot,
        newSnapshot,
        acceptedStartTime: after.startTime,
      });
      await openQaSession(page, env, "/atuacao");
    }
    await testInfo.attach("catalog-lifecycle-snapshots", {
      body: JSON.stringify({ width, date, evidence }, null, 2),
      contentType: "application/json",
    });
  });
}
