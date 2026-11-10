import { test, expect, type Page, type Route } from "@playwright/test";
import type {
  CompanyPaidCycle,
  CompanyPaidCycleList,
} from "../src/features/admin/companyPaidCycles";

const companyId = "00000000-0000-4000-8000-000000000a01";
const base = `/api/v2/administracao/empresas/${companyId}/ciclos-pagos`;
const evaluatedAtUtc = "2026-10-17T12:00:00.123456Z";

function respond(route: Route, body: unknown, status = 200) {
  return route.fulfill({
    status,
    contentType: "application/json",
    body: JSON.stringify(body),
  });
}

function cycle(overrides: Partial<CompanyPaidCycle> = {}): CompanyPaidCycle {
  return {
    id: "00000000-0000-4000-8000-000000000a02",
    companyId,
    startsAtUtc: evaluatedAtUtc,
    endsAtUtc: "2026-11-16T12:00:00.123456Z",
    spaceLimit: 10,
    origin: "ApprovedPayment",
    recordedAtUtc: evaluatedAtUtc,
    annulment: null,
    ...overrides,
  };
}

type Recorded = { method: string; path: string; body: unknown };
type Handlers = {
  manager?: boolean;
  register?: (route: Route, body: Record<string, unknown>) => Promise<void>;
  command?: (route: Route) => Promise<void>;
  initial?: CompanyPaidCycle[];
};

async function app(page: Page, handlers: Handlers = {}) {
  const requests: Recorded[] = [];
  const errors: string[] = [];
  let items = handlers.initial ? [...handlers.initial] : [];
  page.on("pageerror", (error) => errors.push(error.message));
  await page.route("**/api/**", async (route) => {
    const request = route.request();
    const path = new URL(request.url()).pathname;
    const method = request.method();
    const body = request.postDataJSON();
    requests.push({ method, path, body });
    if (path === "/api/auth/session")
      return respond(route, {
        accessToken: "synthetic-a2-session",
        expiresAt: new Date(Date.now() + 3600000).toISOString(),
        usuario: {
          id: "00000000-0000-4000-8000-000000000a03",
          nome: "Gestão sintética A2",
          gerenciaContas: handlers.manager !== false,
        },
      });
    if (path === "/api/v2/fuso-horario")
      return respond(route, { timeZoneId: "America/Sao_Paulo" });
    if (path === "/api/v2/particular/direitos")
      return respond(route, {
        context: "Personal",
        state: "Free",
        evaluatedAtUtc,
        paidCycle: null,
        monthlyBookingLimit: null,
        spaceLimit: null,
        canCreateBookings: true,
        canCreateInvitations: false,
        canCreateFinancialEntries: false,
        canReadFinancialHistory: false,
        canExportFinancialData: false,
        canGeneratePaidFinancialReport: false,
        debtState: "Unknown",
        pendingReasons: [],
        benefitFromCompanyId: null,
      });
    if (path === "/api/v2/financeiro/recebimentos/atendimentos")
      return respond(route, {
        context: "Personal",
        companyId: null,
        items: [],
        nextCursor: null,
      });
    if (path === "/api/v2/particular/despesas")
      return respond(route, { items: [], nextCursor: null });
    if (path === base && method === "GET") {
      const list: CompanyPaidCycleList = {
        companyId,
        companyName: "Empresa sintética A2",
        evaluatedAtUtc,
        activeCycleId:
          items.find(
            (x) => x.annulment === null && x.startsAtUtc === evaluatedAtUtc,
          )?.id ?? null,
        items,
        hasMore: false,
      };
      return respond(route, list);
    }
    if (path === base && method === "POST") {
      if (handlers.register) return handlers.register(route, body);
      const created = cycle({
        id: "00000000-0000-4000-8000-000000000a04",
        startsAtUtc: body.startsAtUtc,
        endsAtUtc: body.endsAtUtc,
        spaceLimit: body.spaceLimit,
      });
      items = [created, ...items];
      return respond(route, created);
    }
    if (path.endsWith("/anulacao")) {
      const target = items.find((x) => path.includes(x.id))!;
      const annulled = {
        ...target,
        annulment: {
          annulledAtUtc: "2026-10-17T12:05:00.000001Z",
          reason: body.reason,
        },
      };
      items = items.map((x) => (x.id === target.id ? annulled : x));
      return respond(route, annulled);
    }
    if (path.startsWith(`${base}/comandos/`))
      return handlers.command
        ? handlers.command(route)
        : respond(route, {
            commandId: path.split("/").pop(),
            state: "NotFound",
            cycle: null,
          });
    if (path.includes("/administracao/"))
      return respond(
        route,
        {
          codigo: "RECURSO_NAO_ENCONTRADO",
          mensagem: "Registro não encontrado.",
        },
        404,
      );
    return respond(route, []);
  });
  await page.goto("/#/ciclos-pagos");
  return {
    requests,
    errors,
    setItems: (next: CompanyPaidCycle[]) => (items = next),
  };
}

async function consult(page: Page, id = companyId) {
  await page.getByLabel("ID da empresa", { exact: true }).fill(id);
  await page.getByRole("button", { name: "Consultar", exact: true }).click();
}

for (const width of [1440, 390]) {
  test(`registra, renova com início travado e anula ciclo em ${width}px`, async ({
    page,
  }) => {
    await page.setViewportSize({ width, height: 1000 });
    const log = await app(page);
    await expect(
      page.getByRole("link", { name: "Ciclos pagos" }),
    ).toBeVisible();
    await consult(page);
    await expect(page.getByText("Empresa sintética A2")).toBeVisible();
    await expect(page.getByText("Sem ciclo pago vigente.")).toBeVisible();
    await page
      .getByRole("button", { name: "Começar agora", exact: true })
      .click();
    await expect(page.getByText(`UTC ${evaluatedAtUtc}`)).toBeVisible();
    await page.getByLabel("Fim (America/Sao_Paulo)").fill("2026-11-16T09:00");
    await expect(
      page.getByText("UTC 2026-11-16T12:00:00.000000Z"),
    ).toBeVisible();
    await page.getByLabel("Referência do pagamento aprovado").fill("SINT-A2-1");
    await page
      .getByRole("button", { name: "Revisar registro", exact: true })
      .click();
    const dialog = page.getByRole("dialog", { name: "Confirmar ciclo pago" });
    await expect(dialog).toContainText("Empresa sintética A2");
    await expect(dialog).toContainText("SINT-A2-1");
    const confirm = dialog.getByRole("button", { name: "Registrar ciclo" });
    await expect(confirm).toBeDisabled();
    await dialog.getByRole("checkbox").check();
    await confirm.click();
    await expect(page.getByText(/^Ciclo registrado:/)).toBeVisible();
    const sent = log.requests.find(
      (x) => x.method === "POST" && x.path === base,
    )!;
    expect(Object.keys(sent.body as object).sort()).toEqual([
      "commandId",
      "endsAtUtc",
      "evidenceReference",
      "spaceLimit",
      "startsAtUtc",
    ]);
    expect(sent.body).toMatchObject({
      startsAtUtc: evaluatedAtUtc,
      endsAtUtc: "2026-11-16T12:00:00.000000Z",
      spaceLimit: 10,
      evidenceReference: "SINT-A2-1",
    });
    expect(
      log.requests.filter((x) => x.method === "GET" && x.path === base).length,
    ).toBeGreaterThanOrEqual(3);
    log.setItems([cycle()]);
    await consult(page);
    await page.getByRole("button", { name: "Renovar", exact: true }).click();
    await expect(
      page.getByText("UTC 2026-11-16T12:00:00.123456Z"),
    ).toBeVisible();
    await expect(page.getByLabel("Início")).toHaveAttribute("readonly", "");
    await page.getByRole("button", { name: "Cancelar", exact: true }).click();
    await page.getByRole("button", { name: "Anular", exact: true }).click();
    const annul = page.getByRole("dialog", { name: "Anular ciclo pago" });
    await expect(annul).toContainText(
      "o histórico e os fatos já registrados são mantidos",
    );
    const annulButton = annul.getByRole("button", { name: "Anular ciclo" });
    await annul.getByLabel("Motivo").fill("curto");
    await annul.getByRole("checkbox").check();
    await expect(annulButton).toBeDisabled();
    await annul.getByLabel("Motivo").fill("  Capacidade registrada com erro  ");
    await annulButton.click();
    await expect(
      page.getByText(/Anulado em .* — Capacidade registrada com erro/),
    ).toBeVisible();
    await expect(
      page.getByRole("button", { name: "Registrar ciclo correto" }),
    ).toBeVisible();
    const annulRequest = log.requests.find((x) =>
      x.path.endsWith("/anulacao"),
    )!;
    expect(annulRequest.body).toMatchObject({
      reason: "Capacidade registrada com erro",
    });
    expect(
      await page.evaluate(
        () => JSON.stringify(sessionStorage) + JSON.stringify(localStorage),
      ),
    ).not.toContain("SINT-A2-1");
    expect(log.errors).toEqual([]);
  });
}

test("estado incerto bloqueia novo envio até a verificação do comando", async ({
  page,
}) => {
  let commandState: "NotFound" | "Applied" = "NotFound";
  const created = cycle({ id: "00000000-0000-4000-8000-000000000a05" });
  const log = await app(page, {
    register: (route) => route.fulfill({ status: 502, body: "" }),
    command: (route) =>
      respond(route, {
        commandId: new URL(route.request().url()).pathname.split("/").pop(),
        state: commandState,
        cycle: commandState === "Applied" ? created : null,
      }),
  });
  await consult(page);
  await page
    .getByRole("button", { name: "Começar agora", exact: true })
    .click();
  await page
    .getByLabel("Referência do pagamento aprovado")
    .fill("SINT-INCERTO");
  await page
    .getByRole("button", { name: "Revisar registro", exact: true })
    .click();
  const dialog = page.getByRole("dialog", { name: "Confirmar ciclo pago" });
  await dialog.getByRole("checkbox").check();
  await dialog.getByRole("button", { name: "Registrar ciclo" }).click();
  await expect(
    page.getByText(/O resultado do envio não foi confirmado/),
  ).toBeVisible();
  await expect(
    page.getByRole("button", { name: "Começar agora" }),
  ).toBeDisabled();
  await expect(
    page.getByRole("button", { name: "Consultar", exact: true }),
  ).toBeDisabled();
  await page.getByRole("button", { name: "Verificar registro" }).click();
  await expect(
    page.getByText(/reenviar os mesmos dados com segurança/),
  ).toBeVisible();
  await page.getByRole("button", { name: "Reenviar os mesmos dados" }).click();
  await expect(
    page.getByRole("button", { name: "Verificar registro" }),
  ).toBeVisible();
  commandState = "Applied";
  await page.getByRole("button", { name: "Verificar registro" }).click();
  await expect(page.getByText(/^Ciclo registrado:/)).toBeVisible();
  const posts = log.requests.filter(
    (x) => x.method === "POST" && x.path === base,
  );
  expect(posts).toHaveLength(2);
  expect(posts[0].body).toEqual(posts[1].body);
  const lookups = log.requests.filter((x) => x.path.includes("/comandos/"));
  expect(
    lookups.every((x) =>
      x.path.endsWith((posts[0].body as { commandId: string }).commandId),
    ),
  ).toBe(true);
});

for (const commandState of ["Applied", "NotFound"] as const) {
  test(`estado incerto sobrevive à navegação e reconcilia ${commandState}`, async ({
    page,
  }) => {
    const posts: Record<string, unknown>[] = [];
    const created = cycle({
      id: "00000000-0000-4000-8000-000000000a06",
    });
    await app(page, {
      register: (route, body) => {
        posts.push(body);
        if (posts.length === 1) return route.fulfill({ status: 502, body: "" });
        return respond(
          route,
          cycle({
            ...created,
            startsAtUtc: body.startsAtUtc as string,
            endsAtUtc: body.endsAtUtc as string,
            spaceLimit: body.spaceLimit as 5 | 10 | 20,
          }),
        );
      },
      command: (route) =>
        respond(route, {
          commandId: new URL(route.request().url()).pathname.split("/").pop(),
          state: commandState,
          cycle: commandState === "Applied" ? created : null,
        }),
    });

    await consult(page);
    await page
      .getByRole("button", { name: "Começar agora", exact: true })
      .click();
    await page
      .getByLabel("Referência do pagamento aprovado")
      .fill(`SINT-NAVEGACAO-${commandState}`);
    await page
      .getByRole("button", { name: "Revisar registro", exact: true })
      .click();
    const dialog = page.getByRole("dialog", { name: "Confirmar ciclo pago" });
    await dialog.getByRole("checkbox").check();
    await dialog.getByRole("button", { name: "Registrar ciclo" }).click();
    await expect(
      page.getByText(/O resultado do envio não foi confirmado/),
    ).toBeVisible();

    await page
      .getByRole("link", { name: "Planos e financeiro", exact: true })
      .click();
    await expect(
      page.getByRole("heading", { name: "Planos e financeiro", exact: true }),
    ).toBeVisible();
    await expect(
      page.getByRole("heading", { name: "Ciclos pagos", exact: true }),
    ).toHaveCount(0);
    await page.getByRole("link", { name: "Ciclos pagos", exact: true }).click();
    await expect(
      page.getByRole("button", { name: "Verificar registro", exact: true }),
    ).toBeVisible();
    const firstCommandId = posts[0].commandId as string;
    const expectedCommandPath = `${base}/comandos/${firstCommandId}`;
    const lookupRequest = page.waitForRequest(
      (request) =>
        request.method() === "GET" &&
        new URL(request.url()).pathname === expectedCommandPath,
    );
    await page.getByRole("button", { name: "Verificar registro" }).click();

    const lookup = await lookupRequest;
    expect(new URL(lookup.url()).pathname).toBe(expectedCommandPath);
    if (commandState === "Applied") {
      await expect(page.getByText(/^Ciclo registrado:/)).toBeVisible();
      expect(posts).toHaveLength(1);
    } else {
      await expect(
        page.getByText(/reenviar os mesmos dados com segurança/),
      ).toBeVisible();
      await page
        .getByRole("button", { name: "Reenviar os mesmos dados" })
        .click();
      await expect(page.getByText(/^Ciclo registrado:/)).toBeVisible();
      expect(posts).toHaveLength(2);
      expect(posts[1]).toEqual(posts[0]);
    }
  });
}

test("conflito, empresa inexistente e item oculto para quem não gere contas", async ({
  page,
}) => {
  await app(page, {
    register: (route) =>
      respond(
        route,
        { codigo: "PAID_CYCLE_OVERLAP", mensagem: "Período coincide." },
        409,
      ),
  });
  await consult(page, "00000000-0000-4000-8000-0000000000ff");
  await expect(page.getByText("Empresa não encontrada.")).toBeVisible();
  await consult(page);
  await page
    .getByRole("button", { name: "Começar agora", exact: true })
    .click();
  await page
    .getByLabel("Referência do pagamento aprovado")
    .fill("SINT-CONFLITO");
  await page
    .getByRole("button", { name: "Revisar registro", exact: true })
    .click();
  const dialog = page.getByRole("dialog", { name: "Confirmar ciclo pago" });
  await dialog.getByRole("checkbox").check();
  await dialog.getByRole("button", { name: "Registrar ciclo" }).click();
  await expect(dialog).toContainText(
    "O período coincide com outro ciclo válido da empresa.",
  );
  await page.goto("about:blank");
  const other = await page.context().newPage();
  await app(other, { manager: false });
  await expect(other.getByRole("link", { name: "Agenda" })).toBeVisible();
  await expect(other.getByRole("link", { name: "Ciclos pagos" })).toHaveCount(
    0,
  );
});
