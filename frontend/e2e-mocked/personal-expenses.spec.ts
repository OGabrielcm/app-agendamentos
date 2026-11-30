import { test, expect, type Page, type Route } from "@playwright/test";
import type { PersonalExpense } from "../src/features/financeiro/personalExpenses";

const actor = {
  id: "00000000-0000-0000-0000-000000000801",
  nome: "Titular sintético F2",
};
const listPath = "/api/v2/particular/despesas";
const commandPath = "/api/v2/particular/despesas/comandos/";

function respond(route: Route, body: unknown, status = 200) {
  return route.fulfill({
    status,
    contentType: "application/json",
    body: JSON.stringify(body),
  });
}

type RecordedRequest = { method: string; path: string; body: unknown };
type Handlers = {
  canCreate?: boolean;
  create?: (route: Route, body: Record<string, unknown>) => Promise<void>;
  command?: (route: Route, id: string) => Promise<void>;
  list?: (route: Route) => Promise<void>;
  initial?: PersonalExpense[];
};

function expense(overrides: Partial<PersonalExpense> = {}): PersonalExpense {
  return {
    id: "00000000-0000-0000-0000-000000000802",
    amountCents: 12345,
    currency: "BRL",
    occurrenceDate: "2026-10-10",
    category: "Alimentação",
    description: "Mercado do mês",
    status: "Planned",
    createdAtUtc: "2026-10-15T12:00:00.123456Z",
    paidAtUtc: null,
    ...overrides,
  };
}

async function app(page: Page, handlers: Handlers = {}) {
  const requests: RecordedRequest[] = [];
  const errors: string[] = [];
  let items = handlers.initial ? [...handlers.initial] : [];
  page.on("pageerror", (error) => errors.push(error.message));
  await page.route("**/api/**", async (route) => {
    const request = route.request();
    const url = new URL(request.url());
    const path = url.pathname;
    const method = request.method();
    const body = request.postDataJSON();
    requests.push({ method, path, body });
    if (path === "/api/auth/session")
      return respond(route, {
        accessToken: "synthetic-f2-session",
        expiresAt: new Date(Date.now() + 3600000).toISOString(),
        usuario: actor,
      });
    if (path === "/api/v2/empresas") return respond(route, []);
    if (path === "/api/v2/fuso-horario")
      return respond(route, { timeZoneId: "America/Manaus" });
    if (path === "/api/v2/financeiro/recebimentos/atendimentos")
      return respond(route, {
        context: "Personal",
        companyId: null,
        items: [],
        nextCursor: null,
      });
    if (path === "/api/v2/particular/direitos")
      return respond(route, {
        context: "Personal",
        state: handlers.canCreate === false ? "Free" : "Paid",
        evaluatedAtUtc: "2026-10-15T12:00:00Z",
        paidCycle: null,
        monthlyBookingLimit: null,
        spaceLimit: null,
        canCreateBookings: true,
        canCreateInvitations: false,
        canCreateFinancialEntries: handlers.canCreate !== false,
        canReadFinancialHistory: true,
        canExportFinancialData: true,
        canGeneratePaidFinancialReport: false,
        debtState: "Unknown",
        pendingReasons: [],
        benefitFromCompanyId: null,
      });
    if (path === listPath && method === "GET")
      return handlers.list
        ? handlers.list(route)
        : respond(route, { items, nextCursor: null });
    if (path === listPath && method === "POST") {
      if (handlers.create) return handlers.create(route, body);
      const created = expense({
        amountCents: body.amountCents,
        occurrenceDate: body.occurrenceDate,
        category: body.category,
        description: body.description,
      });
      items = [created];
      return respond(route, created);
    }
    if (path.endsWith("/marcar-paga")) {
      const paid = {
        ...items[0],
        status: "Paid",
        paidAtUtc: "2026-10-15T15:04:05.654321Z",
      };
      items = [paid as PersonalExpense];
      return respond(route, paid);
    }
    if (path.startsWith(commandPath))
      return handlers.command
        ? handlers.command(route, path.slice(commandPath.length))
        : respond(route, {
            commandId: path.slice(commandPath.length),
            state: "NotFound",
            expense: null,
          });
    return respond(route, []);
  });
  await page.goto("/#/financeiro");
  await expect(panel(page)).toBeVisible();
  return {
    requests,
    errors,
    setItems: (next: PersonalExpense[]) => (items = next),
  };
}

function panel(page: Page) {
  return page.getByRole("region", {
    name: "Despesas particulares",
    exact: true,
  });
}

async function fill(page: Page) {
  const scope = panel(page);
  await scope.getByLabel("Valor (R$)", { exact: true }).fill("123,45");
  await scope
    .getByLabel("Data de ocorrência (quando a despesa aconteceu)", {
      exact: true,
    })
    .fill("2026-10-10");
  await scope.getByLabel("Categoria", { exact: true }).fill(" Alimentação ");
  await scope.getByLabel("Descrição", { exact: true }).fill("Mercado do mês");
}

function posts(requests: RecordedRequest[]) {
  return requests.filter(
    (item) => item.method === "POST" && item.path === listPath,
  );
}

for (const width of [1440, 390]) {
  test(`despesa vazia, prevista e paga com confirmação explícita em ${width}px`, async ({
    page,
  }) => {
    await page.setViewportSize({ width, height: 1000 });
    const log = await app(page);
    await expect(panel(page)).toContainText(
      "Nenhuma despesa particular registrada.",
    );
    await fill(page);
    await panel(page)
      .getByRole("button", { name: "Registrar despesa", exact: true })
      .click();
    await expect(panel(page)).toContainText("Despesa registrada: R$ 123,45");
    const card = panel(page).getByRole("article", {
      name: "Despesa Alimentação",
      exact: true,
    });
    await expect(card).toContainText("Prevista, ainda não paga");
    await expect(card).toContainText(
      "R$ 123,45 · ocorrida em 10 de outubro de 2026",
    );
    const [sent] = posts(log.requests);
    expect(Object.keys(sent.body as object).sort()).toEqual([
      "amountCents",
      "category",
      "commandId",
      "description",
      "occurrenceDate",
    ]);
    expect(sent.body).toMatchObject({
      amountCents: 12345,
      occurrenceDate: "2026-10-10",
      category: "Alimentação",
      description: "Mercado do mês",
    });
    expect(
      await page.evaluate(() => JSON.stringify(sessionStorage)),
    ).not.toContain("Alimentação");
    await card
      .getByRole("button", { name: "Marcar como paga", exact: true })
      .click();
    const dialog = page.getByRole("dialog", {
      name: "Marcar despesa como paga",
      exact: true,
    });
    await expect(dialog).toContainText("não pode ser desfeita");
    await dialog.getByRole("button", { name: "Voltar", exact: true }).click();
    expect(
      log.requests.some((item) => item.path.endsWith("/marcar-paga")),
    ).toBe(false);
    await card
      .getByRole("button", { name: "Marcar como paga", exact: true })
      .click();
    await dialog
      .getByRole("button", { name: "Confirmar pagamento", exact: true })
      .click();
    await expect(panel(page)).toContainText(
      "Despesa marcada como paga em 15/10/2026, 11:04 (fuso America/Manaus)",
    );
    await expect(card).toContainText(
      "Situação: Paga em 15/10/2026, 11:04 (fuso America/Manaus)",
    );
    await expect(
      card.getByRole("button", { name: "Marcar como paga" }),
    ).toHaveCount(0);
    const scroll = await page.evaluate(
      () => document.documentElement.scrollWidth <= window.innerWidth,
    );
    expect(scroll).toBe(true);
    expect(log.errors).toEqual([]);
  });
}

test("sem direito vigente a lista continua visível e a criação fica bloqueada", async ({
  page,
}) => {
  const log = await app(page, { canCreate: false, initial: [expense()] });
  await expect(panel(page)).toContainText(
    "Registrar novas despesas exige direito vigente ao financeiro particular pago.",
  );
  await expect(
    panel(page).getByLabel("Valor (R$)", { exact: true }),
  ).toBeDisabled();
  await expect(
    panel(page).getByRole("button", { name: "Registrar despesa", exact: true }),
  ).toBeDisabled();
  await expect(
    panel(page).getByRole("button", { name: "Marcar como paga", exact: true }),
  ).toBeEnabled();
  expect(posts(log.requests)).toEqual([]);
});

test("resultado incerto bloqueia novo envio até consultar o comando", async ({
  page,
}) => {
  let fail = true;
  const log = await app(page, {
    create: async (route, body) => {
      if (fail) {
        fail = false;
        return respond(
          route,
          { codigo: "ERRO_INTERNO", mensagem: "Falha" },
          500,
        );
      }
      return respond(
        route,
        expense({
          amountCents: body.amountCents as number,
          category: body.category as string,
          description: body.description as string,
        }),
      );
    },
  });
  await fill(page);
  await panel(page)
    .getByRole("button", { name: "Registrar despesa", exact: true })
    .click();
  await expect(panel(page).getByRole("alert")).toContainText(
    "Não conseguimos confirmar o resultado.",
  );
  await expect(
    panel(page).getByRole("button", { name: "Registrar despesa", exact: true }),
  ).toBeDisabled();
  await page.reload();
  await expect(panel(page)).toContainText("aguarda conferência");
  await expect(panel(page)).toContainText("A despesa não foi registrada.");
  await fill(page);
  await panel(page)
    .getByLabel("Descrição", { exact: true })
    .fill("Mercado do mês corrigido");
  await panel(page)
    .getByRole("button", { name: "Reenviar a mesma despesa", exact: true })
    .click();
  await expect(panel(page)).toContainText("Despesa registrada: R$ 123,45");
  const sent = posts(log.requests).map(
    (item) => (item.body as { commandId: string }).commandId,
  );
  expect(sent).toHaveLength(2);
  expect(sent[0]).toBe(sent[1]);
  expect(log.requests.some((item) => item.path === commandPath + sent[0])).toBe(
    true,
  );
  expect(await page.evaluate(() => sessionStorage.length)).toBe(0);
});

test("resultado incerto já confirmado conclui pela consulta sem reenviar", async ({
  page,
}) => {
  let created: PersonalExpense | null = null;
  const log = await app(page, {
    create: async (route, body) => {
      created = expense({
        amountCents: body.amountCents as number,
        category: body.category as string,
        description: body.description as string,
      });
      return route.abort("failed");
    },
    command: (route, id) =>
      respond(route, {
        commandId: id,
        state: created ? "Created" : "NotFound",
        expense: created,
      }),
  });
  await fill(page);
  await panel(page)
    .getByRole("button", { name: "Registrar despesa", exact: true })
    .click();
  await expect(panel(page).getByRole("alert")).toContainText(
    "Não conseguimos confirmar o resultado.",
  );
  await panel(page)
    .getByRole("button", {
      name: "Conferir resultado antes de repetir",
      exact: true,
    })
    .click();
  await expect(panel(page)).toContainText("Despesa registrada: R$ 123,45");
  expect(posts(log.requests)).toHaveLength(1);
});

test("pagamento restaurado com resposta contraditória mantém a chave até consulta coerente", async ({
  page,
}) => {
  const planned = expense();
  let coherent = false;
  const log = await app(page, {
    initial: [planned],
    command: (route, id) =>
      respond(route, {
        commandId: id,
        state: "MarkedPaid",
        expense: coherent
          ? {
              ...planned,
              status: "Paid",
              paidAtUtc: "2026-10-15T15:04:05.654321Z",
            }
          : { ...planned, status: "Planned", paidAtUtc: null },
      }),
  });
  const commandId = "00000000-0000-4000-8000-000000000899";
  const key = `personal-expense-command:${actor.id}`;
  const saved = JSON.stringify({
    commandId,
    kind: "MarkPaid",
    expenseId: planned.id,
    payloadHash: "a".repeat(64),
  });
  await page.evaluate(
    ([name, value]) => sessionStorage.setItem(name, value),
    [key, saved],
  );
  await page.reload();
  await expect(panel(page).getByRole("alert")).toContainText(
    "não corresponde ao registro",
  );
  await expect(panel(page)).toContainText("aguarda conferência");
  await expect(panel(page)).not.toContainText("Despesa marcada como paga");
  expect(await page.evaluate((name) => sessionStorage.getItem(name), key)).toBe(
    saved,
  );
  await expect(
    panel(page).getByRole("button", { name: "Registrar despesa", exact: true }),
  ).toBeDisabled();
  coherent = true;
  log.setItems([
    { ...planned, status: "Paid", paidAtUtc: "2026-10-15T15:04:05.654321Z" },
  ]);
  await panel(page)
    .getByRole("button", {
      name: "Conferir resultado antes de repetir",
      exact: true,
    })
    .click();
  await expect(panel(page)).toContainText(
    "Despesa marcada como paga em 15/10/2026, 11:04 (fuso America/Manaus)",
  );
  expect(
    await page.evaluate((name) => sessionStorage.getItem(name), key),
  ).toBeNull();
  expect(log.requests.some((item) => item.path.endsWith("/marcar-paga"))).toBe(
    false,
  );
  expect(
    log.requests.filter((item) => item.path.endsWith(`/comandos/${commandId}`))
      .length,
  ).toBeGreaterThanOrEqual(2);
  expect(log.errors).toEqual([]);
});

test("falha ao listar mostra erro com nova tentativa", async ({ page }) => {
  let failing = true;
  await app(page, {
    list: (route) =>
      failing
        ? respond(
            route,
            { codigo: "ERRO_INTERNO", mensagem: "Falha ao consultar." },
            500,
          )
        : respond(route, { items: [expense()], nextCursor: null }),
  });
  await expect(panel(page).getByRole("alert")).toContainText(
    "Falha ao consultar.",
  );
  failing = false;
  await panel(page)
    .getByRole("button", { name: "Tentar novamente", exact: true })
    .click();
  await expect(
    panel(page).getByRole("article", {
      name: "Despesa Alimentação",
      exact: true,
    }),
  ).toBeVisible();
});
