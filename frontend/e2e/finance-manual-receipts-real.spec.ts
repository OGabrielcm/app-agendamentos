import {
  test,
  expect,
  type APIRequestContext,
  type Page,
} from "@playwright/test";
import { execFileSync } from "node:child_process";
import { randomBytes } from "node:crypto";
import { readFileSync } from "node:fs";
import { authenticateQaActor } from "./qa-session";
import { moveDay, today } from "../src/shared/time";
import type {
  ManualReceipt,
  ReceiptPreview,
} from "../src/features/financeiro/manualReceipts";

const manifestPath = process.env.QA_ENV_FILE;
if (!manifestPath) throw new Error("A jornada exige manifesto sintético QA.");
const env = JSON.parse(readFileSync(manifestPath, "utf8")) as {
  uiUrl: string;
  apiUrl: string;
  container: string;
  agendaAiEnabled: boolean;
  pgPort: string | number;
  accounts: {
    staff: { email: string; password: string };
    provider: { email: string; password: string };
  };
};
type Headers = { Authorization: string; "X-Agenda-Request": string };
let databaseValidated = false;

function uuid(value: string) {
  if (
    !/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(
      value,
    )
  )
    throw new Error("A fixture exige um identificador UUID.");
  return value;
}

function sql(statement: string) {
  if (!databaseValidated) {
    for (const address of [env.apiUrl, env.uiUrl]) {
      const url = new URL(address);
      if (
        url.protocol !== "http:" ||
        url.hostname !== "127.0.0.1" ||
        url.username ||
        url.password
      )
        throw new Error("A fixture aceita somente serviços loopback de QA.");
    }
    if (
      !/^agendamentos-ui-qa-[a-z0-9-]+$/.test(env.container) ||
      env.agendaAiEnabled !== false
    )
      throw new Error(
        "A fixture exige banco sintético descartável com IA desligada.",
      );
    const ports = JSON.parse(
      execFileSync(
        "docker",
        [
          "inspect",
          env.container,
          "--format",
          "{{json .NetworkSettings.Ports}}",
        ],
        { encoding: "utf8", stdio: "pipe" },
      ),
    );
    if (
      !ports["5432/tcp"]?.some(
        (port: { HostIp: string; HostPort: string }) =>
          port.HostIp === "127.0.0.1" &&
          Number(port.HostPort) === Number(env.pgPort),
      )
    )
      throw new Error(
        "O container não corresponde ao banco loopback do manifesto.",
      );
    databaseValidated = true;
  }
  return execFileSync(
    "docker",
    [
      "exec",
      "-i",
      env.container,
      "psql",
      "-U",
      "agendamentos",
      "-d",
      "agendamentos",
      "-v",
      "ON_ERROR_STOP=1",
      "-At",
    ],
    { input: statement, encoding: "utf8", stdio: "pipe", timeout: 15000 },
  ).trim();
}

async function createActor(
  request: APIRequestContext,
  headers: Headers,
  suffix: string,
  role: "owner" | "professional" | "attendant",
) {
  const email = `f1-${role}-${suffix}@example.test`;
  const password = `Qa!9${randomBytes(16).toString("hex")}`;
  const invitation = await request.post(env.apiUrl + "/api/contas/convites", {
    headers,
    data: {
      nome: `Pessoa sintética ${role} F1 ${suffix}`,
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

function panel(page: Page) {
  return page.getByRole("region", {
    name: "Recebimentos manuais",
    exact: true,
  });
}

async function openReceipt(
  page: Page,
  customerName: string,
  companyId?: string,
) {
  await page.goto(env.uiUrl + "/#/financeiro");
  if (companyId)
    await page
      .getByRole("combobox", { name: "Atuação", exact: true })
      .selectOption(companyId);
  const card = panel(page).getByRole("article", {
    name: `Recebimento de ${customerName}`,
    exact: true,
  });
  await expect(card).toContainText("Atendimento concluído");
  await card
    .getByRole("button", { name: "Consultar recebimento", exact: true })
    .click();
  return page.getByRole("dialog", {
    name: "Confirmar recebimento manual",
    exact: true,
  });
}

for (const width of [1440, 390]) {
  test(`recebimentos particular, direto e caixa com permissão exata em ${width}px`, async ({
    page,
    browser,
    request,
  }, testInfo) => {
    test.setTimeout(180000);
    await page.setViewportSize({ width, height: 1000 });
    const manager = await authenticateQaActor(env);
    const managerHeaders: Headers = {
      Authorization: `Bearer ${manager.accessToken}`,
      "X-Agenda-Request": "1",
    };
    const managerRightsResponse = await request.get(
      env.apiUrl + "/api/v2/particular/direitos",
      { headers: managerHeaders },
    );
    expect(managerRightsResponse.status()).toBe(200);
    const managerRightsBefore = await managerRightsResponse.json();
    const suffix = `${width}-${randomBytes(8).toString("hex")}`;
    const ownerActor = await createActor(
      request,
      managerHeaders,
      suffix,
      "owner",
    );
    const owner = ownerActor.session;
    const ownerHeaders: Headers = ownerActor.headers;
    const professionalActor = await createActor(
      request,
      managerHeaders,
      suffix,
      "professional",
    );
    const professional = professionalActor.session;
    const professionalHeaders: Headers = professionalActor.headers;
    const attendant = await createActor(
      request,
      managerHeaders,
      suffix,
      "attendant",
    );
    const zoneResponse = await request.get(
      env.apiUrl + "/api/v2/fuso-horario",
      { headers: ownerHeaders },
    );
    expect(zoneResponse.status()).toBe(200);
    const zone = (await zoneResponse.json()).timeZoneId as string;
    const date = moveDay(today(zone), width === 1440 ? 20 : 21);
    const createdCompany = await request.post(env.apiUrl + "/api/v2/empresas", {
      headers: ownerHeaders,
      data: { nome: `Empresa sintética F1 ${suffix}` },
    });
    expect(createdCompany.status()).toBe(201);
    const companyId = uuid((await createdCompany.json()).id);
    const companyPath = `/api/v2/empresas/${companyId}`;
    const createdSpace = await request.post(
      env.apiUrl + companyPath + "/espacos",
      { headers: ownerHeaders, data: { nome: "Sala sintética F1" } },
    );
    expect(createdSpace.status()).toBe(201);
    const spaceId = uuid((await createdSpace.json()).id);
    sql(`INSERT INTO "SubscriptionPaidCycles" ("Id", "PersonalOwnerId", "CompanyId", "SpaceLimit", "StartsAtUtc", "EndsAtUtc", "RecordedAtUtc", "Origin", "EvidenceReference") VALUES
      (gen_random_uuid(), NULL, '${companyId}', 5, NOW() - INTERVAL '1 day', NOW() + INTERVAL '2 days', NOW(), 'SyntheticTest', 'ui-f1-company-${suffix}');
      INSERT INTO "SubscriptionPaidCycles" ("Id", "PersonalOwnerId", "CompanyId", "SpaceLimit", "StartsAtUtc", "EndsAtUtc", "RecordedAtUtc", "Origin", "EvidenceReference")
      SELECT gen_random_uuid(), '${uuid(professional.usuario.id)}', NULL, NULL, NOW() - INTERVAL '1 day', NOW() + INTERVAL '2 days', NOW(), 'SyntheticTest', 'ui-f1-personal-${suffix}'
      WHERE NOT EXISTS (SELECT 1 FROM "SubscriptionPaidCycles" WHERE "PersonalOwnerId" = '${uuid(professional.usuario.id)}' AND "StartsAtUtc" <= NOW() AND "EndsAtUtc" > NOW());`);
    for (const [email, headers, role] of [
      [professionalActor.email, professionalHeaders, "Profissional"],
      [attendant.email, attendant.headers, "Atendente"],
    ] as const) {
      const invitation = await request.post(
        env.apiUrl + `/api/v2/convites-empresa/empresa/${companyId}`,
        {
          headers: ownerHeaders,
          data: {
            email,
            role,
            periods:
              role === "Profissional"
                ? Array.from({ length: 7 }, (_, dayOfWeek) => ({
                    spaceId,
                    dayOfWeek,
                    startsAt: "08:00",
                    endsAt: "18:00",
                  }))
                : [],
          },
        },
      );
      expect(invitation.status()).toBe(201);
      const accepted = await request.post(
        env.apiUrl +
          `/api/v2/convites-empresa/${(await invitation.json()).id}/aceitar`,
        { headers },
      );
      expect(accepted.status()).toBe(200);
    }
    const membershipsResponse = await request.get(
      env.apiUrl + companyPath + "/vinculos",
      { headers: ownerHeaders },
    );
    expect(membershipsResponse.status()).toBe(200);
    const memberships = (await membershipsResponse.json()) as {
      id: string;
      usuarioId: string;
      papel: string;
    }[];
    const attendantMembership = memberships.find(
      (item) => item.usuarioId === attendant.session.usuario.id,
    )!;
    expect(attendantMembership).toBeDefined();
    async function permission(name: string, grant: boolean) {
      const response = await request.put(
        env.apiUrl +
          `${companyPath}/vinculos/${attendantMembership.id}/funcoes/${name}`,
        { headers: ownerHeaders, data: { conceder: grant } },
      );
      expect(response.status()).toBe(200);
    }
    const deniedFunctions = [
      "AgendaGerir",
      "AgendaCompletaLer",
      "FinanceiroDashboardLer",
      "FinanceiroRelatoriosExportar",
      "FinanceiroDespesasGerir",
    ];
    for (const name of deniedFunctions) await permission(name, false);
    await permission("FinanceiroPagamentosConfirmar", true);
    const effectiveMemberships = await request.get(
      env.apiUrl + companyPath + "/vinculos",
      { headers: ownerHeaders },
    );
    expect(effectiveMemberships.status()).toBe(200);
    const effectiveFunctions = (
      (await effectiveMemberships.json()) as { id: string; funcoes: string[] }[]
    ).find((item) => item.id === attendantMembership.id)!.funcoes;
    expect(effectiveFunctions).toContain("FinanceiroPagamentosConfirmar");
    for (const name of deniedFunctions)
      expect(effectiveFunctions).not.toContain(name);
    async function service(base: string, name: string) {
      const response = await request.post(env.apiUrl + base + "/servicos", {
        headers: ownerHeaders,
        data: { name, durationMinutes: 30, price: 55.37 },
      });
      expect(response.status()).toBe(201);
      return uuid((await response.json()).id);
    }
    const companyServiceName = `Serviço empresarial conservado F1 ${suffix}`;
    const personalServiceName = `Serviço particular conservado F1 ${suffix}`;
    const companyServiceId = await service(companyPath, companyServiceName);
    const personalServiceId = await service(
      "/api/v2/particular",
      personalServiceName,
    );
    const fixtures: {
      id: string;
      customerId: string;
      customerName: string;
      serviceName: string;
      base: string;
      receiverKind: "Personal" | "ProfessionalDirect" | "CompanyCash";
      snapshot: unknown;
    }[] = [];
    for (const [index, kind] of [
      "Personal",
      "ProfessionalDirect",
      "CompanyCash",
      "CompanyCash",
    ].entries()) {
      const base = kind === "Personal" ? "/api/v2/particular" : companyPath;
      const customerName = `Cliente sintético F1 ${index} ${suffix}`;
      const customer = await request.post(env.apiUrl + base + "/clientes", {
        headers: ownerHeaders,
        data: {
          name: customerName,
          email: `f1-${index}-${suffix}@example.test`,
          mobile: "00000000000",
        },
      });
      expect(customer.status()).toBe(201);
      const customerId = uuid((await customer.json()).id);
      const created = await request.post(env.apiUrl + base + "/agendamentos", {
        headers: ownerHeaders,
        data: {
          customerId,
          serviceId: kind === "Personal" ? personalServiceId : companyServiceId,
          date,
          startTime: `${8 + index}`.padStart(2, "0") + ":00",
          ...(kind === "Personal"
            ? {}
            : { professionalId: professional.usuario.id, spaceId }),
        },
      });
      expect(created.status()).toBe(201);
      const id = uuid((await created.json()).id);
      const snapshotResponse = await request.get(
        env.apiUrl + `/api/v2/financeiro/atendimentos/${id}/snapshot`,
        { headers: ownerHeaders },
      );
      expect(snapshotResponse.status()).toBe(200);
      const snapshot = await snapshotResponse.json();
      expect(snapshot.priceCents).toBe(5537);
      expect(snapshot.state).toBe(kind === "Personal" ? "Personal" : "Unknown");
      const minutes = (width === 1440 ? 180 : 480) + index * 45;
      sql(
        `UPDATE "AgendamentosContextuais" SET "StartsAtUtc" = NOW() - INTERVAL '${minutes} minutes', "EndsAtUtc" = NOW() - INTERVAL '${minutes - 30} minutes' WHERE "Id" = '${id}' AND "Status" = 'Agendado';`,
      );
      const finished = await request.put(
        env.apiUrl + `${base}/agendamentos/${id}/concluir`,
        { headers: ownerHeaders },
      );
      expect(finished.status()).toBe(200);
      expect((await finished.json()).status).toBe("Concluido");
      fixtures.push({
        id,
        customerId,
        customerName,
        serviceName:
          kind === "Personal" ? personalServiceName : companyServiceName,
        base,
        receiverKind: kind as "Personal" | "ProfessionalDirect" | "CompanyCash",
        snapshot,
      });
    }
    const repriced = await request.put(
      env.apiUrl + `${companyPath}/servicos/${companyServiceId}`,
      {
        headers: ownerHeaders,
        data: {
          name: companyServiceName,
          durationMinutes: 30,
          price: 67.89,
          active: true,
        },
      },
    );
    expect(repriced.status()).toBe(200);
    const ownAgenda = await request.get(
      env.apiUrl + `${companyPath}/agendamentos?from=${date}&to=${date}`,
      { headers: attendant.headers },
    );
    expect(ownAgenda.status()).toBe(200);
    expect(await ownAgenda.json()).toEqual([]);
    const colleagueAgenda = await request.get(
      env.apiUrl +
        `${companyPath}/agendamentos?from=${date}&to=${date}&professionalId=${professional.usuario.id}`,
      { headers: attendant.headers },
    );
    expect(colleagueAgenda.status()).toBe(404);
    const colleagueBooking = await request.get(
      env.apiUrl + `${companyPath}/agendamentos/${fixtures[3].id}`,
      { headers: attendant.headers },
    );
    expect(colleagueBooking.status()).toBe(404);
    const creationDenied = await request.post(
      env.apiUrl + `${companyPath}/agendamentos`,
      {
        headers: attendant.headers,
        data: {
          customerId: fixtures[3].customerId,
          serviceId: companyServiceId,
          professionalId: professional.usuario.id,
          spaceId,
          date,
          startTime: "13:00",
        },
      },
    );
    expect(creationDenied.status()).toBe(404);
    expect((await creationDenied.json()).codigo).toBe("RECURSO_NAO_ENCONTRADO");
    const snapshotDenied = await request.get(
      env.apiUrl + `/api/v2/financeiro/atendimentos/${fixtures[3].id}/snapshot`,
      { headers: attendant.headers },
    );
    expect(snapshotDenied.status()).toBe(404);
    const allowed = await request.get(
      env.apiUrl +
        `/api/v2/financeiro/atendimentos/${fixtures[3].id}/recebimento`,
      { headers: attendant.headers },
    );
    expect(allowed.status()).toBe(200);
    expect(allowed.headers()["cache-control"]).toContain("no-store");
    const attendantPreview = (await allowed.json()) as ReceiptPreview;
    expect(attendantPreview.receivers).toEqual([
      expect.objectContaining({
        receiverKind: "CompanyCash",
        receiverUserId: attendant.session.usuario.id,
        canConfirm: true,
      }),
    ]);
    const professionalContext = await browser.newContext({
      viewport: { width, height: 1000 },
      locale: "pt-BR",
    });
    const attendantContext = await browser.newContext({
      viewport: { width, height: 1000 },
      locale: "pt-BR",
    });
    const received: ManualReceipt[] = [];
    try {
      await page.context().addCookies(owner.cookies);
      await professionalContext.addCookies(professional.cookies);
      await attendantContext.addCookies(attendant.session.cookies);
      const professionalPage = await professionalContext.newPage();
      const attendantPage = await attendantContext.newPage();
      for (const [index, target, receiverId, selectedCompany] of [
        [0, page, owner.usuario.id, undefined],
        [1, professionalPage, professional.usuario.id, undefined],
        [2, page, owner.usuario.id, companyId],
      ] as const) {
        const fixture = fixtures[index];
        const modal = await openReceipt(
          target,
          fixture.customerName,
          selectedCompany,
        );
        await expect(modal).toContainText(fixture.customerName);
        await expect(modal).toContainText(fixture.serviceName);
        await expect(modal).toContainText(
          /Valor integral capturado: R\$\s*55,37/,
        );
        const confirm = modal.getByRole("button", {
          name: "Confirmar que recebi o valor integral",
          exact: true,
        });
        await expect(confirm).toBeDisabled();
        await modal
          .getByRole("combobox", { name: "Quem recebeu e onde", exact: true })
          .selectOption(`${fixture.receiverKind}:${receiverId}`);
        await expect(modal.getByText(/^Recebedor:/)).toBeVisible();
        expect(
          await target.evaluate(
            () => document.documentElement.scrollWidth <= innerWidth,
          ),
        ).toBe(true);
        await modal.screenshot({
          path: testInfo.outputPath(
            `receipt-${fixture.receiverKind}-${width}.png`,
          ),
          animations: "disabled",
        });
        const saved = target.waitForResponse(
          (response) =>
            new URL(response.url()).pathname ===
              `/api/v2/financeiro/atendimentos/${fixture.id}/recebimento` &&
            response.request().method() === "POST",
        );
        await confirm.click();
        const response = await saved;
        expect(response.status()).toBe(200);
        expect(response.headers()["cache-control"]).toContain("no-store");
        const result = (await response.json()) as ManualReceipt;
        expect(result).toMatchObject({
          bookingId: fixture.id,
          priceCents: 5537,
          receiverKind: fixture.receiverKind,
          receiverUserId: receiverId,
        });
        received.push(result);
        await expect(
          panel(target).getByRole("heading", {
            name: "Recebimento manual declarado",
            exact: true,
          }),
        ).toBeVisible();
      }
      const lost = fixtures[3];
      let committed: ManualReceipt | null = null;
      await attendantPage.route(
        `**/api/v2/financeiro/atendimentos/${lost.id}/recebimento`,
        async (route) => {
          if (route.request().method() !== "POST") return route.continue();
          const response = await route.fetch({ maxRetries: 0 });
          expect(response.status()).toBe(200);
          committed = (await response.json()) as ManualReceipt;
          await route.abort("failed");
        },
      );
      const modal = await openReceipt(
        attendantPage,
        lost.customerName,
        companyId,
      );
      await modal
        .getByRole("combobox", { name: "Quem recebeu e onde", exact: true })
        .selectOption(`CompanyCash:${attendant.session.usuario.id}`);
      await modal
        .getByRole("button", {
          name: "Confirmar que recebi o valor integral",
          exact: true,
        })
        .click();
      await expect(modal.getByRole("alert")).toContainText(
        "Não conseguimos confirmar o resultado",
      );
      expect(committed).not.toBeNull();
      received.push(committed!);
      await permission("FinanceiroPagamentosConfirmar", false);
      const reconciled = attendantPage.waitForResponse((response) =>
        new URL(response.url()).pathname.includes("/recebimentos/comandos/"),
      );
      await attendantPage.reload();
      const reconciliationResponse = await reconciled;
      expect(reconciliationResponse.status()).toBe(200);
      expect((await reconciliationResponse.json()).state).toBe("Confirmed");
      await expect(
        panel(attendantPage).getByRole("heading", {
          name: "Recebimento manual declarado",
          exact: true,
        }),
      ).toBeVisible();
      await expect(panel(attendantPage)).toContainText(
        `Declarado por ${attendant.session.usuario.nome}`,
      );
      expect(
        await attendantPage.evaluate(
          () => document.documentElement.scrollWidth <= innerWidth,
        ),
      ).toBe(true);
      await panel(attendantPage).screenshot({
        path: testInfo.outputPath(`receipt-lost-response-${width}.png`),
        animations: "disabled",
      });
      for (const fixture of fixtures) {
        const booking = await request.get(
          env.apiUrl + `${fixture.base}/agendamentos/${fixture.id}`,
          { headers: ownerHeaders },
        );
        expect(booking.status()).toBe(200);
        expect((await booking.json()).status).toBe("Concluido");
        const captured = await request.get(
          env.apiUrl + `/api/v2/financeiro/atendimentos/${fixture.id}/snapshot`,
          { headers: ownerHeaders },
        );
        expect(captured.status()).toBe(200);
        expect(await captured.json()).toEqual(fixture.snapshot);
      }
      const ids = fixtures.map((fixture) => `'${uuid(fixture.id)}'`).join(",");
      expect(
        sql(
          `SELECT COUNT(*) FROM "ManualBookingReceipts" WHERE "BookingId" IN (${ids});`,
        ),
      ).toBe("4");
      expect(
        sql(
          `SELECT COUNT(*) FROM "AuditEvents" WHERE "Action" = 'RecebimentoManual.Confirmado' AND "ResourceId" IN (SELECT "Id" FROM "ManualBookingReceipts" WHERE "BookingId" IN (${ids}));`,
        ),
      ).toBe("4");
      const managerRightsAfter = await request.get(
        env.apiUrl + "/api/v2/particular/direitos",
        { headers: managerHeaders },
      );
      expect(managerRightsAfter.status()).toBe(200);
      expect(await managerRightsAfter.json()).toMatchObject({
        canCreateFinancialEntries:
          managerRightsBefore.canCreateFinancialEntries,
        canGeneratePaidFinancialReport:
          managerRightsBefore.canGeneratePaidFinancialReport,
        benefitFromCompanyId: managerRightsBefore.benefitFromCompanyId,
        paidCycle: managerRightsBefore.paidCycle,
      });
      await testInfo.attach("manual-receipts-synthetic-results", {
        body: JSON.stringify(received, null, 2),
        contentType: "application/json",
      });
    } finally {
      await professionalContext.close();
      await attendantContext.close();
    }
  });
}
