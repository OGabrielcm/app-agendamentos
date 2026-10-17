import {
  test,
  expect,
  type APIRequestContext,
  type Locator,
  type Page,
} from "@playwright/test";
import { execFileSync } from "node:child_process";
import { randomBytes } from "node:crypto";
import { readFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { authenticateQaActor } from "./qa-session";
import { moveDay, today } from "../src/shared/time";

const manifestPath = process.env.QA_ENV_FILE;
if (!manifestPath) throw new Error("A jornada exige manifesto sintético QA.");
const env = JSON.parse(readFileSync(manifestPath, "utf8")) as {
  uiUrl: string;
  apiUrl: string;
  container: string;
  agendaAiEnabled: boolean;
  pgPort: string | number;
  accounts: { staff: { email: string; password: string } };
};
type Headers = { Authorization: string; "X-Agenda-Request": string };
type Period = "Weekly" | "Fortnightly" | "Monthly";
type MonetaryTerms = {
  currency: "BRL";
  rentCents: number | null;
  rentPeriod: Period | null;
  commissionPercent: number | null;
  commissionBasis: "Concluded" | "Received" | null;
  settlementPeriod: Period;
};
type Term = {
  id: string;
  versionNumber: number;
  effectiveFrom: string;
  status: string;
  monetaryTermsState: string;
  monetaryTerms: MonetaryTerms | null;
};
type Booking = {
  id: string;
  date: string;
  price: number;
  canReadFinancialSnapshot: boolean;
};
type Snapshot = {
  bookingId: string;
  state: "Known" | "Unknown" | "Personal" | "LegacyUnknown";
  originalServiceDate: string | null;
  priceCents: number | null;
  currency: "BRL";
  companyId: string | null;
  originalProfessionalId: string | null;
  financialTermsVersionId: string | null;
  financialTermsVersionNumber: number | null;
  financialTermsEffectiveFrom: string | null;
  monetaryTerms: MonetaryTerms | null;
  capturedAtUtc: string | null;
  attributionNeedsReview: boolean;
};
const monetaryA: MonetaryTerms = {
  currency: "BRL",
  rentCents: 12345,
  rentPeriod: "Monthly",
  commissionPercent: 12.3456,
  commissionBasis: "Concluded",
  settlementPeriod: "Fortnightly",
};
const monetaryB: MonetaryTerms = {
  currency: "BRL",
  rentCents: 23456,
  rentPeriod: "Weekly",
  commissionPercent: 7.8901,
  commissionBasis: "Received",
  settlementPeriod: "Monthly",
};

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
        "QA sintético isolado de termos e captura financeira",
      ],
      { env: commandEnvironment, stdio: "pipe", timeout: 60000 },
    );
  } catch {
    throw new Error(
      "Não foi possível habilitar o piloto no banco local de QA.",
    );
  }
}

async function createActor(
  request: APIRequestContext,
  ownerHeaders: Headers,
  suffix: string,
  role: string,
) {
  const email = `finance-snapshot-${role}-${suffix}@example.test`;
  const password = `Qa!9${randomBytes(16).toString("hex")}`;
  const invitation = await request.post(env.apiUrl + "/api/contas/convites", {
    headers: ownerHeaders,
    data: {
      nome: `Pessoa sintética ${role} ${suffix}`,
      email,
      gerenciaContas: false,
    },
  });
  expect(invitation.status()).toBe(200);
  const defined = await request.post(env.apiUrl + "/api/acesso/definir-senha", {
    headers: { "X-Agenda-Request": "1" },
    data: { token: (await invitation.json()).token, senha: password },
  });
  expect(defined.status()).toBe(204);
  const session = await authenticateQaActor({
    ...env,
    accounts: { staff: { email, password } },
  });
  return {
    email,
    session,
    headers: {
      Authorization: `Bearer ${session.accessToken}`,
      "X-Agenda-Request": "1",
    },
  };
}

async function openTerms(page: Page, companyId: string, membershipId: string) {
  await page.goto(env.uiUrl + "/#/empresas");
  await page
    .getByRole("combobox", { name: "Empresa", exact: true })
    .selectOption(companyId);
  const panel = page.getByRole("region", {
    name: "Condições do vínculo",
    exact: true,
  });
  await panel
    .getByRole("combobox", { name: "Profissional do acordo", exact: true })
    .selectOption(membershipId);
  const refreshed = page.waitForResponse(
    (response) =>
      new URL(response.url()).pathname ===
        `/api/v2/empresas/${companyId}/vinculos/${membershipId}/termos-financeiros` &&
      response.request().method() === "GET",
  );
  await panel
    .getByRole("button", { name: "Atualizar condições", exact: true })
    .click();
  expect((await refreshed).status()).toBe(200);
  return panel;
}

async function expectMoney(summary: Locator, money: MonetaryTerms) {
  const rent = money.rentCents === monetaryA.rentCents ? "123,45" : "234,56";
  const periods: Record<Period, string> = {
    Weekly: "semanal",
    Fortnightly: "quinzenal",
    Monthly: "mensal",
  };
  await expect(summary).toContainText(
    new RegExp(`Aluguel: R\\$\\s*${rent} · ${periods[money.rentPeriod!]}\\.`),
  );
  await expect(summary).toContainText(
    money.commissionBasis === "Concluded" ? "12,3456%" : "7,8901%",
  );
  await expect(summary).toContainText(
    money.commissionBasis === "Concluded"
      ? "atendimentos concluídos"
      : "valores recebidos",
  );
  await expect(summary).toContainText(
    `Acerto: ${periods[money.settlementPeriod]}.`,
  );
  await expect(summary).toContainText(/dias de corte.*pendentes/i);
}

async function proposeMonetary(
  page: Page,
  panel: Locator,
  termsPath: string,
  effectiveFrom: string,
  money: MonetaryTerms,
) {
  await panel
    .getByLabel("Data futura de vigência", { exact: true })
    .fill(effectiveFrom);
  await panel
    .getByRole("combobox", {
      name: "Ausência exige aprovação da empresa?",
      exact: true,
    })
    .selectOption(money === monetaryA ? "yes" : "no");
  const includeMoney = panel.getByRole("checkbox", {
    name: "Incluir condições monetárias",
    exact: true,
  });
  if (!(await includeMoney.isChecked())) await includeMoney.check();
  await expect(includeMoney).toBeChecked();
  await panel
    .getByRole("checkbox", { name: "Incluir aluguel", exact: true })
    .check();
  await panel
    .getByLabel("Valor do aluguel (R$)", { exact: true })
    .fill(money === monetaryA ? "123,45" : "234,56");
  await panel
    .getByRole("combobox", { name: "Periodicidade do aluguel", exact: true })
    .selectOption(money.rentPeriod!);
  await panel
    .getByRole("checkbox", { name: "Incluir comissão", exact: true })
    .check();
  await panel
    .getByLabel("Percentual da comissão (%)", { exact: true })
    .fill(money === monetaryA ? "12,3456" : "7,8901");
  await panel
    .getByRole("combobox", { name: "Base da comissão", exact: true })
    .selectOption(money.commissionBasis!);
  await panel
    .getByRole("combobox", { name: "Periodicidade do acerto", exact: true })
    .selectOption(money.settlementPeriod);
  const posted = page.waitForResponse(
    (response) =>
      new URL(response.url()).pathname === termsPath &&
      response.request().method() === "POST",
  );
  await panel
    .getByRole("button", { name: "Propor condições do acordo", exact: true })
    .click();
  const response = await posted;
  expect(response.status()).toBe(201);
  const proposed = (await response.json()) as Term;
  expect(proposed).toMatchObject({
    effectiveFrom,
    status: "Pending",
    monetaryTermsState: "Known",
    monetaryTerms: money,
  });
  await expectMoney(
    panel.getByRole("article", {
      name: `Versão ${proposed.versionNumber} do acordo`,
      exact: true,
    }),
    money,
  );
  return proposed;
}

async function acceptMonetary(
  page: Page,
  panel: Locator,
  termsPath: string,
  term: Term,
  money: MonetaryTerms,
) {
  const card = panel.getByRole("article", {
    name: `Versão ${term.versionNumber} do acordo`,
    exact: true,
  });
  await card
    .getByRole("button", { name: "Aceitar condição", exact: true })
    .click();
  const dialog = page.getByRole("dialog", {
    name: "Aceitar condição",
    exact: true,
  });
  await expectMoney(dialog, money);
  const accepted = page.waitForResponse(
    (response) =>
      new URL(response.url()).pathname === `${termsPath}/${term.id}/aceitar` &&
      response.request().method() === "POST",
  );
  await dialog
    .getByRole("button", { name: "Confirmar aceite da condição", exact: true })
    .click();
  const response = await accepted;
  expect(response.status()).toBe(200);
  expect((await response.json()).status).toBe("Accepted");
  await expect(dialog).toHaveCount(0);
  await expect(card).toContainText("Aceita para vigência futura");
}

async function openAgenda(page: Page, companyId: string, date: string) {
  await page.goto(env.uiUrl + "/#/agenda");
  await page
    .getByRole("combobox", { name: "Agenda", exact: true })
    .selectOption(companyId);
  await page.getByLabel("Data de referência", { exact: true }).fill(date);
  await page.getByRole("button", { name: "Dia", exact: true }).click();
}

for (const width of [1440, 390]) {
  test(`termos monetários e captura imutável com API/PostgreSQL reais em ${width}px`, async ({
    page,
    browser,
    request,
  }, testInfo) => {
    test.setTimeout(180000);
    await page.setViewportSize({ width, height: 1000 });
    const owner = await authenticateQaActor(env);
    const ownerHeaders = {
      Authorization: `Bearer ${owner.accessToken}`,
      "X-Agenda-Request": "1",
    };
    const suffix = `${width}-${randomBytes(8).toString("hex")}`;
    const professional = await createActor(
      request,
      ownerHeaders,
      suffix,
      "profissional",
    );
    const attendant = await createActor(
      request,
      ownerHeaders,
      suffix,
      "atendente",
    );
    const zoneResponse = await request.get(
      env.apiUrl + "/api/v2/fuso-horario",
      {
        headers: ownerHeaders,
      },
    );
    expect(zoneResponse.status()).toBe(200);
    const zone = (await zoneResponse.json()).timeZoneId as string;
    const officeToday = today(zone);
    const unknownDate = moveDay(officeToday, 2);
    const legacyDate = moveDay(officeToday, 3);
    const effectiveA = moveDay(officeToday, 4);
    const effectiveB = moveDay(officeToday, 7);
    const serviceDate = moveDay(officeToday, 10);
    const createdCompany = await request.post(env.apiUrl + "/api/v2/empresas", {
      headers: ownerHeaders,
      data: { nome: `Empresa sintética captura ${suffix}` },
    });
    expect(createdCompany.status()).toBe(201);
    const company = (await createdCompany.json()) as {
      id: string;
      nome: string;
    };
    enablePilot(company.id, zone);
    const companyPath = `/api/v2/empresas/${company.id}`;
    const spaceResponse = await request.post(
      env.apiUrl + companyPath + "/espacos",
      {
        headers: ownerHeaders,
        data: { nome: "Sala sintética da captura" },
      },
    );
    expect(spaceResponse.status()).toBe(201);
    const spaceId = (await spaceResponse.json()).id as string;
    for (const actor of [professional, attendant]) {
      const invited = await request.post(
        env.apiUrl + `/api/v2/convites-empresa/empresa/${company.id}`,
        {
          headers: ownerHeaders,
          data: {
            email: actor.email,
            role: actor === professional ? "Profissional" : "Atendente",
            periods:
              actor === professional
                ? Array.from({ length: 7 }, (_, dayOfWeek) => ({
                    spaceId,
                    dayOfWeek,
                    startsAt: "08:00",
                    endsAt: "16:00",
                  }))
                : [],
          },
        },
      );
      expect(invited.status()).toBe(201);
      const invitationId = (await invited.json()).id as string;
      const accepted = await request.post(
        env.apiUrl + `/api/v2/convites-empresa/${invitationId}/aceitar`,
        { headers: actor.headers },
      );
      expect(accepted.status()).toBe(200);
    }
    const membershipsResponse = await request.get(
      env.apiUrl + companyPath + "/vinculos",
      {
        headers: ownerHeaders,
      },
    );
    expect(membershipsResponse.status()).toBe(200);
    const memberships = (await membershipsResponse.json()) as {
      id: string;
      usuarioId: string;
      papel: string;
    }[];
    const professionalMembership = memberships.find(
      (membership) => membership.papel === "Profissional",
    )!;
    const attendantMembership = memberships.find(
      (membership) => membership.papel === "Atendente",
    )!;
    expect(professionalMembership).toBeDefined();
    expect(attendantMembership).toBeDefined();
    const agendaGranted = await request.put(
      env.apiUrl +
        `${companyPath}/vinculos/${attendantMembership.id}/funcoes/AgendaGerir`,
      { headers: ownerHeaders, data: { conceder: true } },
    );
    expect(agendaGranted.status()).toBe(200);
    const customerName = `Cliente sintético captura ${suffix}`;
    const customerResponse = await request.post(
      env.apiUrl + companyPath + "/clientes",
      {
        headers: ownerHeaders,
        data: {
          name: customerName,
          email: `captura-${suffix}@example.test`,
          mobile: "00000000000",
        },
      },
    );
    expect(customerResponse.status()).toBe(201);
    const customerId = (await customerResponse.json()).id as string;
    const serviceName = `Serviço sintético captura ${suffix}`;
    const serviceResponse = await request.post(
      env.apiUrl + companyPath + "/servicos",
      {
        headers: ownerHeaders,
        data: { name: serviceName, durationMinutes: 30, price: 55.37 },
      },
    );
    expect(serviceResponse.status()).toBe(201);
    const serviceId = (await serviceResponse.json()).id as string;
    const bookingBase = companyPath + "/agendamentos";
    async function createBooking(date: string, startTime: string) {
      const response = await request.post(env.apiUrl + bookingBase, {
        headers: ownerHeaders,
        data: {
          customerId,
          serviceId,
          professionalId: professional.session.usuario.id,
          spaceId,
          date,
          startTime,
        },
      });
      expect(response.status()).toBe(201);
      return (await response.json()) as Booking;
    }
    async function readSnapshot(bookingId: string, headers = ownerHeaders) {
      const response = await request.get(
        env.apiUrl + `/api/v2/financeiro/atendimentos/${bookingId}/snapshot`,
        { headers },
      );
      expect(response.status()).toBe(200);
      expect(response.headers()["cache-control"]).toContain("no-store");
      return (await response.json()) as Snapshot;
    }
    const unknownBooking = await createBooking(unknownDate, "09:00");
    const unknownSnapshot = await readSnapshot(unknownBooking.id);
    expect(unknownSnapshot).toMatchObject({
      state: "Unknown",
      originalServiceDate: unknownDate,
      priceCents: 5537,
      companyId: company.id,
      financialTermsVersionId: null,
      financialTermsVersionNumber: null,
      monetaryTerms: null,
      attributionNeedsReview: false,
    });
    const termsPath = `${companyPath}/vinculos/${professionalMembership.id}/termos-financeiros`;
    const historicalResponse = await request.post(env.apiUrl + termsPath, {
      headers: ownerHeaders,
      data: { effectiveFrom: legacyDate, requiresAbsenceApproval: true },
    });
    expect(historicalResponse.status()).toBe(201);
    const historical = (await historicalResponse.json()) as Term;
    expect(historical.monetaryTerms).toBeNull();
    const historicalAccepted = await request.post(
      env.apiUrl + `${termsPath}/${historical.id}/aceitar`,
      { headers: professional.headers },
    );
    expect(historicalAccepted.status()).toBe(200);
    await page.context().addCookies(owner.cookies);
    const ownerTerms = await openTerms(
      page,
      company.id,
      professionalMembership.id,
    );
    const proposedA = await proposeMonetary(
      page,
      ownerTerms,
      termsPath,
      effectiveA,
      monetaryA,
    );
    const guestContext = await browser.newContext({
      viewport: { width, height: 1000 },
      locale: "pt-BR",
    });
    const attendantContext = await browser.newContext({
      viewport: { width, height: 1000 },
      locale: "pt-BR",
    });
    try {
      await guestContext.addCookies(professional.session.cookies);
      await attendantContext.addCookies(attendant.session.cookies);
      const guest = await guestContext.newPage();
      const guestTerms = await openTerms(
        guest,
        company.id,
        professionalMembership.id,
      );
      await acceptMonetary(guest, guestTerms, termsPath, proposedA, monetaryA);
      const bookingA = await createBooking(serviceDate, "09:00");
      const snapshotA = await readSnapshot(bookingA.id);
      expect(snapshotA).toMatchObject({
        state: "Known",
        originalServiceDate: serviceDate,
        originalProfessionalId: professional.session.usuario.id,
        priceCents: 5537,
        currency: "BRL",
        financialTermsVersionId: proposedA.id,
        financialTermsVersionNumber: proposedA.versionNumber,
        financialTermsEffectiveFrom: effectiveA,
        monetaryTerms: monetaryA,
        attributionNeedsReview: false,
      });
      expect(snapshotA.capturedAtUtc).toBeTruthy();
      expect(await readSnapshot(bookingA.id, professional.headers)).toEqual(
        snapshotA,
      );
      const refreshedOwnerTerms = await openTerms(
        page,
        company.id,
        professionalMembership.id,
      );
      const proposedB = await proposeMonetary(
        page,
        refreshedOwnerTerms,
        termsPath,
        effectiveB,
        monetaryB,
      );
      const pendingEffective = await request.get(
        env.apiUrl + `${termsPath}/vigente?date=${serviceDate}`,
        { headers: ownerHeaders },
      );
      expect(pendingEffective.status()).toBe(200);
      expect((await pendingEffective.json()).id).toBe(proposedA.id);
      expect(await readSnapshot(bookingA.id)).toEqual(snapshotA);
      const refreshedGuestTerms = await openTerms(
        guest,
        company.id,
        professionalMembership.id,
      );
      await acceptMonetary(
        guest,
        refreshedGuestTerms,
        termsPath,
        proposedB,
        monetaryB,
      );
      const currentEffective = await request.get(
        env.apiUrl + `${termsPath}/vigente?date=${serviceDate}`,
        { headers: ownerHeaders },
      );
      expect(currentEffective.status()).toBe(200);
      expect((await currentEffective.json()).id).toBe(proposedB.id);
      expect(await readSnapshot(bookingA.id)).toEqual(snapshotA);
      const repriced = await request.put(
        env.apiUrl + `${companyPath}/servicos/${serviceId}`,
        {
          headers: ownerHeaders,
          data: {
            name: serviceName,
            durationMinutes: 30,
            price: 67.89,
            active: true,
          },
        },
      );
      expect(repriced.status()).toBe(200);
      await openAgenda(page, company.id, serviceDate);
      const editor = page
        .getByRole("heading", { name: /^Novo atendimento ·/, level: 2 })
        .locator("..");
      await editor
        .getByLabel("Data do atendimento na empresa", { exact: true })
        .fill(serviceDate);
      await editor
        .getByRole("combobox", { name: "Profissional", exact: true })
        .selectOption(professional.session.usuario.id);
      await editor
        .getByRole("combobox", {
          name: "Cadeira ou sala e período acordado",
          exact: true,
        })
        .selectOption("0");
      await editor
        .getByRole("combobox", { name: "Cliente da empresa", exact: true })
        .selectOption(customerId);
      await editor
        .getByRole("combobox", { name: "Serviço da empresa", exact: true })
        .selectOption(serviceId);
      await editor
        .getByLabel("Hora de início na empresa", { exact: true })
        .fill("10:00");
      const createdUi = page.waitForResponse(
        (response) =>
          new URL(response.url()).pathname === bookingBase &&
          response.request().method() === "POST",
      );
      await editor
        .getByRole("button", {
          name: "Criar atendimento na empresa",
          exact: true,
        })
        .click();
      const createdBookingResponse = await createdUi;
      expect(createdBookingResponse.status()).toBe(201);
      const bookingB = (await createdBookingResponse.json()) as Booking;
      expect(bookingB.price).toBe(67.89);
      const snapshotB = await readSnapshot(bookingB.id);
      expect(snapshotB).toMatchObject({
        state: "Known",
        originalServiceDate: serviceDate,
        priceCents: 6789,
        financialTermsVersionId: proposedB.id,
        financialTermsVersionNumber: proposedB.versionNumber,
        financialTermsEffectiveFrom: effectiveB,
        monetaryTerms: monetaryB,
      });
      expect(await readSnapshot(bookingA.id)).toEqual(snapshotA);
      await page.reload();
      await page
        .getByRole("combobox", { name: "Agenda", exact: true })
        .selectOption(company.id);
      await page
        .getByLabel("Data de referência", { exact: true })
        .fill(serviceDate);
      await page.getByRole("button", { name: "Dia", exact: true }).click();
      for (const [startTime, snapshot, money, price] of [
        ["09:00", snapshotA, monetaryA, "55,37"],
        ["10:00", snapshotB, monetaryB, "67,89"],
      ] as const) {
        const appointment = page
          .locator(".context-calendar-appointment")
          .filter({
            has: page.getByRole("heading", { name: customerName, exact: true }),
          })
          .filter({ hasText: startTime });
        await expect(appointment).toHaveCount(1);
        await appointment
          .getByRole("button", {
            name: "Consultar condições da marcação",
            exact: true,
          })
          .click();
        const dialog = page.getByRole("dialog", {
          name: "Condições capturadas na marcação",
          exact: true,
        });
        await expect(dialog).toContainText(
          `Versão capturada: ${snapshot.financialTermsVersionNumber}.`,
        );
        await expect(dialog).toContainText(
          new RegExp(`Preço capturado: R\\$\\s*${price}`),
        );
        await expectMoney(dialog, money);
        expect(
          await page.evaluate(
            () => document.documentElement.scrollWidth <= innerWidth,
          ),
        ).toBe(true);
        await dialog.screenshot({
          path: testInfo.outputPath(
            `snapshot-${startTime.replace(":", "")}-${width}.png`,
          ),
          animations: "disabled",
        });
        await dialog
          .getByRole("button", { name: "Fechar", exact: true })
          .click();
      }
      await openAgenda(page, company.id, unknownDate);
      await page
        .locator(".context-calendar-appointment")
        .filter({
          has: page.getByRole("heading", { name: customerName, exact: true }),
        })
        .getByRole("button", {
          name: "Consultar condições da marcação",
          exact: true,
        })
        .click();
      const unknownDialog = page.getByRole("dialog", {
        name: "Condições capturadas na marcação",
        exact: true,
      });
      await expect(unknownDialog).toContainText(
        "Condições financeiras desconhecidas nesta marcação.",
      );
      await expect(unknownDialog).toContainText(/Preço capturado: R\$\s*55,37/);
      await expect(unknownDialog).not.toContainText("Aluguel:");
      await expect(unknownDialog).not.toContainText("Comissão:");
      await unknownDialog.screenshot({
        path: testInfo.outputPath(`snapshot-unknown-${width}.png`),
        animations: "disabled",
      });
      await unknownDialog
        .getByRole("button", { name: "Fechar", exact: true })
        .click();
      expect(await readSnapshot(unknownBooking.id)).toEqual(unknownSnapshot);
      await guest.goto(env.uiUrl + "/#/financeiro");
      const history = guest
        .getByRole("region", {
          name: "Histórico dos meus acordos",
          exact: true,
        })
        .getByRole("article", {
          name: `Meu acordo em ${company.nome}`,
          exact: true,
        });
      const historicalCard = history.locator(".invitation-period").filter({
        has: guest.getByRole("heading", {
          name: `Versão ${historical.versionNumber} · Aceita`,
          exact: true,
        }),
      });
      await expect(historicalCard).toContainText(
        "Condições monetárias não incluídas nesta versão",
      );
      await expect(historicalCard).not.toContainText("Aluguel:");
      await expectMoney(
        history.locator(".invitation-period").filter({
          has: guest.getByRole("heading", {
            name: `Versão ${proposedA.versionNumber} · Aceita`,
            exact: true,
          }),
        }),
        monetaryA,
      );
      await expectMoney(
        history.locator(".invitation-period").filter({
          has: guest.getByRole("heading", {
            name: `Versão ${proposedB.versionNumber} · Aceita`,
            exact: true,
          }),
        }),
        monetaryB,
      );
      expect(
        await guest.evaluate(
          () => document.documentElement.scrollWidth <= innerWidth,
        ),
      ).toBe(true);
      await history.screenshot({
        path: testInfo.outputPath(`monetary-history-${width}.png`),
        animations: "disabled",
      });
      const attendeeBookingResponse = await request.get(
        env.apiUrl + `${bookingBase}/${bookingB.id}`,
        { headers: attendant.headers },
      );
      expect(attendeeBookingResponse.status()).toBe(200);
      const attendeeBooking = await attendeeBookingResponse.json();
      expect(attendeeBooking.canReadFinancialSnapshot).toBe(false);
      expect(JSON.stringify(attendeeBooking)).not.toContain("rentCents");
      expect(JSON.stringify(attendeeBooking)).not.toContain(
        "commissionPercent",
      );
      expect(JSON.stringify(attendeeBooking)).not.toContain("monetaryTerms");
      const denied = await request.get(
        env.apiUrl + `/api/v2/financeiro/atendimentos/${bookingB.id}/snapshot`,
        { headers: attendant.headers },
      );
      expect(denied.status()).toBe(404);
      const attendeePage = await attendantContext.newPage();
      await openAgenda(attendeePage, company.id, serviceDate);
      await expect(
        attendeePage
          .locator(".context-calendar-appointment")
          .filter({ hasText: customerName }),
      ).toHaveCount(2);
      await expect(
        attendeePage.getByRole("button", {
          name: "Consultar condições da marcação",
          exact: true,
        }),
      ).toHaveCount(0);
      await attendeePage.screenshot({
        path: testInfo.outputPath(`agenda-only-${width}.png`),
        fullPage: true,
        animations: "disabled",
      });
    } finally {
      await guestContext.close();
      await attendantContext.close();
    }
  });
}
