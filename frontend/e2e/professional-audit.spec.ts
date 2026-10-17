import {
  test,
  expect,
  type APIRequestContext,
  type Request,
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
for (const address of [env.uiUrl, env.apiUrl]) {
  const url = new URL(address);
  if (
    !["127.0.0.1", "localhost", "[::1]"].includes(url.hostname) ||
    !["http:", "https:"].includes(url.protocol) ||
    url.username ||
    url.password
  )
    throw new Error("Use somente API e UI loopback de QA.");
}
if (
  !env.container.startsWith("agendamentos-ui-qa-") ||
  env.agendaAiEnabled !== false
)
  throw new Error("Use banco descartável sintético com IA desligada.");

type Headers = { Authorization: string; "X-Agenda-Request": string };
type AuditEntry = {
  id: string;
  acao: string;
  recursoTipo: string;
  recursoId: string;
  pessoaAfetadaId: string;
  agreementInvitationId: string;
  ocorridoEm: string;
  categoriaAutor: string;
};
type AuditPage = {
  scope: "professional-operational-partial";
  empresaId: string;
  agreementInvitationId: string;
  timeZoneId: string;
  queriedAtUtc: string;
  coverage: unknown;
  items: AuditEntry[];
  nextCursor: string | null;
};

function enablePilot(companyId: string, zone: string) {
  const values = Object.fromEntries(
    readFileSync(path.join(path.dirname(manifestPath!), "postgres.env"), "utf8")
      .trim()
      .split(/\r?\n/)
      .map((line) => {
        const separator = line.indexOf("=");
        return [line.slice(0, separator), line.slice(separator + 1)];
      }),
  );
  const port = Number(env.pgPort);
  if (!values.POSTGRES_PASSWORD || !Number.isInteger(port) || port <= 0)
    throw new Error("O manifesto não contém a configuração local de QA.");
  const variables: Record<string, string | undefined> = {
    ...process.env,
    ConnectionStrings__Default: `Host=127.0.0.1;Port=${port};Database=agendamentos;Username=agendamentos;Password=${values.POSTGRES_PASSWORD}`,
    Agenda__TimeZoneId: zone,
    AgendaAi__Enabled: "false",
    AgendaAssistant__Enabled: "false",
  };
  delete variables.PORT;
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
        "QA sintético isolado de auditoria profissional",
      ],
      { env: variables, stdio: "pipe", timeout: 60000 },
    );
  } catch {
    throw new Error(
      "Não foi possível habilitar o piloto no banco local de QA.",
    );
  }
}

async function createProfessional(
  request: APIRequestContext,
  ownerHeaders: Headers,
  suffix: string,
  label: string,
) {
  const email = `professional-audit-${label}-${suffix}@example.test`;
  const password = `Qa!9${randomBytes(16).toString("hex")}`;
  const name = `Profissional sintético ${label} ${suffix}`;
  const invited = await request.post(env.apiUrl + "/api/contas/convites", {
    headers: ownerHeaders,
    data: { nome: name, email, gerenciaContas: false },
  });
  expect(invited.status()).toBe(200);
  const defined = await request.post(env.apiUrl + "/api/acesso/definir-senha", {
    headers: { "X-Agenda-Request": "1" },
    data: { token: (await invited.json()).token, senha: password },
  });
  expect(defined.status()).toBe(204);
  const session = await authenticateQaActor({
    ...env,
    accounts: { staff: { email, password } },
  });
  return {
    email,
    name,
    session,
    headers: {
      Authorization: `Bearer ${session.accessToken}`,
      "X-Agenda-Request": "1",
    },
  };
}

for (const width of [1440, 390]) {
  test(`auditoria profissional real: associação temporal, privacidade e consulta readonly em ${width}px`, async ({
    page,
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
    const professional = await createProfessional(
      request,
      ownerHeaders,
      suffix,
      "titular",
    );
    const colleague = await createProfessional(
      request,
      ownerHeaders,
      suffix,
      "colega",
    );
    const zoneResponse = await request.get(
      env.apiUrl + "/api/v2/fuso-horario",
      {
        headers: ownerHeaders,
      },
    );
    expect(zoneResponse.status()).toBe(200);
    const zone = (await zoneResponse.json()).timeZoneId as string;
    const bookingDate = moveDay(today(zone), 7);
    const created = await request.post(env.apiUrl + "/api/v2/empresas", {
      headers: ownerHeaders,
      data: { nome: `Empresa sintética auditoria profissional ${suffix}` },
    });
    expect(created.status()).toBe(201);
    const company = (await created.json()) as { id: string };
    enablePilot(company.id, zone);
    const companyPath = `/api/v2/empresas/${company.id}`;
    const spaceResponse = await request.post(
      env.apiUrl + companyPath + "/espacos",
      { headers: ownerHeaders, data: { nome: "Sala sintética da auditoria" } },
    );
    expect(spaceResponse.status()).toBe(201);
    const spaceId = (await spaceResponse.json()).id as string;
    const agreementIds = new Map<string, string>();
    for (const actor of [professional, colleague]) {
      const invitation = await request.post(
        env.apiUrl + `/api/v2/convites-empresa/empresa/${company.id}`,
        {
          headers: ownerHeaders,
          data: {
            email: actor.email,
            role: "Profissional",
            periods: Array.from({ length: 7 }, (_, dayOfWeek) => ({
              spaceId,
              dayOfWeek,
              startsAt: actor === professional ? "08:00" : "12:00",
              endsAt: actor === professional ? "12:00" : "16:00",
            })),
          },
        },
      );
      expect(invitation.status()).toBe(201);
      const id = (await invitation.json()).id as string;
      agreementIds.set(actor.session.usuario.id, id);
      const accepted = await request.post(
        env.apiUrl + `/api/v2/convites-empresa/${id}/aceitar`,
        { headers: actor.headers },
      );
      expect(accepted.status()).toBe(200);
    }
    const agreementId = agreementIds.get(professional.session.usuario.id)!;
    const membersResponse = await request.get(
      env.apiUrl + companyPath + "/vinculos",
      { headers: ownerHeaders },
    );
    expect(membersResponse.status()).toBe(200);
    const members = (await membersResponse.json()) as {
      id: string;
      usuarioId: string;
    }[];
    const membership = members.find(
      (item) => item.usuarioId === professional.session.usuario.id,
    )!;
    expect(membership).toBeDefined();
    const permissionPath = `${companyPath}/vinculos/${membership.id}/funcoes/AgendaGerir`;
    expect(
      (
        await request.put(env.apiUrl + permissionPath, {
          headers: ownerHeaders,
          data: { conceder: true },
        })
      ).status(),
    ).toBe(200);
    const customerName = `Cliente sintético auditoria profissional ${suffix}`;
    const customerEmail = `audit-professional-customer-${suffix}@example.test`;
    const customerResponse = await request.post(
      env.apiUrl + companyPath + "/clientes",
      {
        headers: ownerHeaders,
        data: {
          name: customerName,
          email: customerEmail,
          mobile: "00000000000",
        },
      },
    );
    expect(customerResponse.status()).toBe(201);
    const customerId = (await customerResponse.json()).id as string;
    const serviceName = `Serviço sintético auditoria profissional ${suffix}`;
    const serviceResponse = await request.post(
      env.apiUrl + companyPath + "/servicos",
      {
        headers: ownerHeaders,
        data: { name: serviceName, durationMinutes: 30, price: 57.39 },
      },
    );
    expect(serviceResponse.status()).toBe(201);
    const serviceId = (await serviceResponse.json()).id as string;
    async function createBooking(
      headers: Headers,
      professionalId: string,
      startTime: string,
    ) {
      const response = await request.post(
        env.apiUrl + companyPath + "/agendamentos",
        {
          headers,
          data: {
            customerId,
            serviceId,
            professionalId,
            spaceId,
            date: bookingDate,
            startTime,
          },
        },
      );
      expect(response.status()).toBe(201);
      return (await response.json()).id as string;
    }
    const ownBookingId = await createBooking(
      ownerHeaders,
      professional.session.usuario.id,
      "09:00",
    );
    const colleagueBookingId = await createBooking(
      professional.headers,
      colleague.session.usuario.id,
      "13:00",
    );
    const snapshotResponse = await request.get(
      env.apiUrl + `/api/v2/financeiro/atendimentos/${ownBookingId}/snapshot`,
      { headers: ownerHeaders },
    );
    expect(snapshotResponse.status()).toBe(200);
    expect(await snapshotResponse.json()).toMatchObject({
      state: "Unknown",
      companyId: company.id,
      originalProfessionalId: professional.session.usuario.id,
      agreementInvitationId: agreementId,
      attributionNeedsReview: false,
    });
    expect(
      (
        await request.put(env.apiUrl + permissionPath, {
          headers: ownerHeaders,
          data: { conceder: false },
        })
      ).status(),
    ).toBe(200);

    const auditPath = companyPath + "/auditoria-profissional";
    async function inventory(headers: Headers, limit = 100) {
      const items: AuditEntry[] = [];
      let cursor: string | null = null;
      let pages = 0;
      do {
        const params = new URLSearchParams({ limit: String(limit) });
        if (cursor) params.set("cursor", cursor);
        const response = await request.get(
          `${env.apiUrl}${auditPath}?${params}`,
          {
            headers,
          },
        );
        expect(response.status()).toBe(200);
        expect(response.headers()["cache-control"]).toContain("no-store");
        const result = (await response.json()) as AuditPage;
        expect(result.scope).toBe("professional-operational-partial");
        expect(result.empresaId).toBe(company.id);
        expect(Number.isFinite(Date.parse(result.queriedAtUtc))).toBe(true);
        expect(Object.keys(result).sort()).toEqual([
          "agreementInvitationId",
          "coverage",
          "empresaId",
          "items",
          "nextCursor",
          "queriedAtUtc",
          "scope",
          "timeZoneId",
        ]);
        items.push(...result.items);
        cursor = result.nextCursor;
        pages += 1;
        expect(pages).toBeLessThan(20);
      } while (cursor);
      expect(new Set(items.map((item) => item.id)).size).toBe(items.length);
      return { items, pages };
    }
    async function ownerInventory() {
      const response = await request.get(
        env.apiUrl + companyPath + "/auditoria?limit=100",
        { headers: ownerHeaders },
      );
      expect(response.status()).toBe(200);
      const result = (await response.json()) as {
        items: {
          id: string;
          acao: string;
          recursoId: string;
          autorId: string;
        }[];
        nextCursor: string | null;
      };
      expect(result.nextCursor).toBeNull();
      return result.items;
    }
    const before = await inventory(professional.headers);
    expect(before.items).toHaveLength(3);
    expect(before.items).toEqual(
      expect.arrayContaining([
        expect.objectContaining({
          acao: "ConviteEmpresa.Criado",
          recursoId: agreementId,
          categoriaAutor: "outra pessoa",
        }),
        expect.objectContaining({
          acao: "ConviteEmpresa.Accepted",
          recursoId: agreementId,
          categoriaAutor: "titular",
        }),
        expect.objectContaining({
          acao: "AgendamentoEmpresa.Criado",
          recursoId: ownBookingId,
          categoriaAutor: "outra pessoa",
        }),
      ]),
    );
    const paginated = await inventory(professional.headers, 1);
    expect(paginated.items).toEqual(before.items);
    expect(paginated.pages).toBe(3);
    for (const item of before.items) {
      expect(Object.keys(item).sort()).toEqual([
        "acao",
        "agreementInvitationId",
        "categoriaAutor",
        "id",
        "ocorridoEm",
        "pessoaAfetadaId",
        "recursoId",
        "recursoTipo",
      ]);
      expect(item.pessoaAfetadaId).toBe(professional.session.usuario.id);
      expect(item.agreementInvitationId).toBe(agreementId);
      expect(item.recursoId).not.toBe(colleagueBookingId);
      expect(item.recursoId).not.toBe(customerId);
      expect(item.recursoId).not.toBe(serviceId);
    }
    const colleagueBefore = await inventory(colleague.headers);
    expect(
      colleagueBefore.items.some((item) => item.recursoId === ownBookingId),
    ).toBe(false);
    expect(colleagueBefore.items).toEqual(
      expect.arrayContaining([
        expect.objectContaining({
          acao: "AgendamentoEmpresa.Criado",
          recursoId: colleagueBookingId,
        }),
      ]),
    );
    const ownerBefore = await ownerInventory();
    expect(ownerBefore).toEqual(
      expect.arrayContaining([
        expect.objectContaining({
          acao: "AgendamentoEmpresa.Criado",
          recursoId: ownBookingId,
          autorId: owner.usuario.id,
        }),
        expect.objectContaining({
          acao: "AgendamentoEmpresa.Criado",
          recursoId: colleagueBookingId,
          autorId: professional.session.usuario.id,
        }),
      ]),
    );
    const denied = await request.get(env.apiUrl + auditPath, {
      headers: ownerHeaders,
    });
    expect(denied.status()).toBe(404);
    expect(denied.headers()["cache-control"]).toContain("no-store");

    await page.context().addCookies(professional.session.cookies);
    const writes: string[] = [];
    const auditRequests: string[] = [];
    const observe = (pending: Request) => {
      const url = new URL(pending.url());
      if (
        url.pathname.startsWith("/api/") &&
        !["GET", "HEAD", "OPTIONS"].includes(pending.method())
      )
        writes.push(`${pending.method()} ${url.pathname}`);
      if (url.pathname === auditPath) auditRequests.push(pending.method());
    };
    page.on("request", observe);
    await page.goto(env.uiUrl + "/#/empresas");
    await page
      .getByRole("combobox", { name: "Empresa", exact: true })
      .selectOption(company.id);
    const panel = page.getByRole("region", {
      name: "Auditoria profissional",
      exact: true,
    });
    await expect(panel).toBeVisible();
    await expect(panel.locator("article")).toHaveCount(0);
    expect(auditRequests).toEqual([]);
    await expect(panel).toContainText("Cobertura parcial");
    await expect(panel).toContainText("Transferências, remarcações");
    await expect(panel).toContainText(
      "Uma lista vazia não indica ausência de operações históricas.",
    );
    for (const button of [
      "Consultar auditoria profissional",
      "Atualizar auditoria",
    ]) {
      const pending = page.waitForResponse(
        (response) => new URL(response.url()).pathname === auditPath,
      );
      await panel.getByRole("button", { name: button, exact: true }).click();
      const response = await pending;
      expect(response.status()).toBe(200);
      expect(response.request().method()).toBe("GET");
      expect(response.headers()["cache-control"]).toContain("no-store");
      const result = (await response.json()) as AuditPage;
      expect(result.items).toEqual(before.items);
      expect(result.agreementInvitationId).toBe(agreementId);
      expect(result.nextCursor).toBeNull();
      await expect(
        panel
          .getByRole("group", { name: "Registros profissionais" })
          .locator("article"),
      ).toHaveCount(3);
      await expect(panel).toContainText(result.timeZoneId);
      await expect(panel).toContainText(ownBookingId.slice(0, 8));
      await expect(panel).toContainText("Outra pessoa");
      await expect(panel).toContainText("Você");
      await expect(panel).toContainText(
        "Todos os registros disponíveis nesta cobertura foram consultados.",
      );
    }
    for (const hidden of [
      customerName,
      customerEmail,
      serviceName,
      professional.email,
      colleague.name,
      colleague.email,
      colleagueBookingId.slice(0, 8),
      owner.usuario.nome,
    ])
      await expect(panel).not.toContainText(hidden);
    await expect(
      panel.getByRole("button", { name: /Editar|Excluir|Cancelar/ }),
    ).toHaveCount(0);
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    ).toBe(true);
    expect(
      await page.evaluate(() => ({
        local: Object.keys(localStorage),
        session: Object.keys(sessionStorage),
      })),
    ).toEqual({ local: [], session: [] });
    await page.screenshot({
      path: testInfo.outputPath(`professional-audit-real-${width}.png`),
      fullPage: true,
      animations: "disabled",
    });
    expect((await inventory(professional.headers)).items).toEqual(before.items);
    expect(await ownerInventory()).toEqual(ownerBefore);
    expect(writes).toEqual([]);
    expect(auditRequests).toEqual(["GET", "GET"]);
    page.off("request", observe);
  });
}
