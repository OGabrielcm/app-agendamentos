import { test, expect, type Page } from "@playwright/test";
import { mockApi, respond } from "./mockApi";

const isoDay = (date: Date) => date.toISOString().slice(0, 10);
const shift = (day: string, delta: number) => {
  const value = new Date(`${day}T12:00:00Z`);
  value.setUTCDate(value.getUTCDate() + delta);
  return isoDay(value);
};
const longDay = (day: string) =>
  new Intl.DateTimeFormat("pt-BR", {
    day: "numeric",
    month: "long",
    year: "numeric",
    timeZone: "UTC",
  }).format(new Date(`${day}T12:00:00Z`));
const todayUtc = isoDay(new Date());
const yesterday = shift(todayUtc, -1);
const tomorrow = shift(todayUtc, 1);
const actorId = "00000000-0000-0000-0000-000000000001";
const storageKey = `personal-expense-command:${actorId}`;
const uuidPattern =
  /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/;
const uncertain =
  "Não conseguimos confirmar o resultado. Confira os dados atualizados antes de tentar novamente.";

type Expense = {
  id: string;
  amountCents: number;
  currency: "BRL";
  occurrenceDate: string;
  category: string;
  description: string;
  status: "Planned" | "Paid";
  createdAtUtc: string;
  paidAtUtc: string | null;
  paidOn: string | null;
};
type CreateBody = {
  commandId: string;
  amountCents: number;
  occurrenceDate: string;
  category: string;
  description: string;
  paidOn?: string;
};
type MarkBody = { commandId: string; paidOn?: string };
type Reply = { status: number; body: unknown } | "abort";
type Logged = {
  method: string;
  path: string;
  query: string;
  body: unknown;
};

const expenseId = (n: number) =>
  `00000000-0000-4000-8000-${String(n).padStart(12, "0")}`;

const planned = (n: number, category: string, cents: number): Expense => ({
  id: expenseId(n),
  amountCents: cents,
  currency: "BRL",
  occurrenceDate: todayUtc,
  category,
  description: `Descrição ${category}`,
  status: "Planned",
  createdAtUtc: `${todayUtc}T08:00:00Z`,
  paidAtUtc: null,
  paidOn: null,
});

const paid = (n: number, category: string, cents: number): Expense => ({
  ...planned(n, category, cents),
  status: "Paid",
  paidAtUtc: `${todayUtc}T09:00:00Z`,
  paidOn: todayUtc,
});

const fromBody = (body: CreateBody, id: string): Expense => ({
  id,
  amountCents: body.amountCents,
  currency: "BRL",
  occurrenceDate: body.occurrenceDate,
  category: body.category,
  description: body.description,
  status: body.paidOn ? "Paid" : "Planned",
  createdAtUtc: `${todayUtc}T10:00:00Z`,
  paidAtUtc: body.paidOn ? `${todayUtc}T10:00:00Z` : null,
  paidOn: body.paidOn ?? null,
});

const markedPaid = (expense: Expense, paidOn: string): Expense => ({
  ...expense,
  status: "Paid",
  paidAtUtc: `${todayUtc}T11:00:00Z`,
  paidOn,
});

type Server = {
  store: Expense[];
  log: Logged[];
  create?: (body: CreateBody, call: number) => Reply | undefined;
  mark?: (id: string, body: MarkBody, call: number) => Reply | undefined;
  command?: (id: string, call: number) => Reply | undefined;
};

async function reply(
  route: Parameters<typeof respond>[0],
  value: Reply,
): Promise<void> {
  if (value === "abort") return route.abort("failed");
  return respond(route, value.body, value.status);
}

async function openFinance(page: Page, hash: string, server: Server) {
  let creates = 0;
  let marks = 0;
  let commands = 0;
  await mockApi(page, (route, url) => {
    const path = url.pathname;
    const method = route.request().method();
    if (url.pathname === "/api/auth/session")
      return respond(route, {
        accessToken: "synthetic-interface-session",
        expiresAt: new Date(
          Date.parse(`${todayUtc}T12:00:00Z`) + 86400000,
        ).toISOString(),
        usuario: {
          id: "00000000-0000-0000-0000-000000000001",
          nome: "Conta sintética",
        },
      });
    if (path === "/api/v2/particular/direitos")
      return respond(route, {
        state: "Paid",
        canCreateFinancialEntries: true,
        financeTrialEndsAtUtc: null,
      });
    if (path === "/api/v2/financeiro/chave-pix")
      return respond(route, { pixKey: null });
    if (path === "/api/v2/financeiro/resumo")
      return respond(route, {
        from: url.searchParams.get("from"),
        to: url.searchParams.get("to"),
        received: { cents: 0, count: 0 },
        receivable: { cents: 0, count: 0 },
        scheduled: { cents: 0, count: 0 },
        missed: { cents: 0, count: 0 },
        byMethod: [],
        byDay: [],
        receivables: [],
        movements: [],
      });
    if (!path.startsWith("/api/v2/particular/despesas")) return undefined;
    const body = method === "POST" ? route.request().postDataJSON() : null;
    server.log.push({ method, path, query: url.search, body });
    if (path === "/api/v2/particular/despesas" && method === "GET") {
      const status = url.searchParams.get("status");
      return respond(route, {
        items: server.store.filter((item) => !status || item.status === status),
        nextCursor: null,
      });
    }
    if (path === "/api/v2/particular/despesas" && method === "POST") {
      const custom = server.create?.(body as CreateBody, ++creates);
      if (custom) return reply(route, custom);
      const created = fromBody(
        body as CreateBody,
        expenseId(100 + server.store.length),
      );
      server.store.push(created);
      return respond(route, created, 201);
    }
    const mark = /\/despesas\/([^/]+)\/marcar-paga$/.exec(path);
    if (mark && method === "POST") {
      const custom = server.mark?.(mark[1], body as MarkBody, ++marks);
      if (custom) return reply(route, custom);
      const index = server.store.findIndex((item) => item.id === mark[1]);
      server.store[index] = markedPaid(
        server.store[index],
        (body as MarkBody).paidOn ?? todayUtc,
      );
      return respond(route, server.store[index]);
    }
    const command = /\/despesas\/comandos\/([^/]+)$/.exec(path);
    if (command && method === "GET") {
      const custom = server.command?.(command[1], ++commands);
      if (custom) return reply(route, custom);
      return respond(route, {
        commandId: command[1],
        state: "NotFound",
        expense: null,
      });
    }
    return undefined;
  });
  await page.clock.setFixedTime(new Date(`${todayUtc}T12:00:00Z`));
  await page.goto(hash);
}

const dialog = (page: Page, name: string) => page.getByRole("dialog", { name });

async function fillExpense(
  page: Page,
  values: {
    amount: string;
    date: string;
    category: string;
    description: string;
  },
) {
  const form = dialog(page, "Registrar despesa");
  await form.getByLabel("Valor (R$)").fill(values.amount);
  await form.getByLabel("Data de ocorrência").fill(values.date);
  await form.getByLabel("Categoria").fill(values.category);
  await form.getByLabel("Descrição").fill(values.description);
}

async function openForm(page: Page) {
  await expect(page.getByRole("heading", { name: "Financeiro" })).toBeVisible();
  await expect(page.getByRole("tab", { name: "Painel" })).toBeVisible();
  await page.getByRole("button", { name: "Registrar despesa" }).click();
  await expect(dialog(page, "Registrar despesa")).toBeVisible();
}

const posts = (server: Server, suffix = "") =>
  server.log.filter(
    (entry) => entry.method === "POST" && entry.path.endsWith(suffix),
  );

test("registra uma despesa já paga com data de pagamento e avisa o resultado", async ({
  page,
}) => {
  const server: Server = { store: [], log: [] };
  await openFinance(page, "/#/financeiro", server);
  await openForm(page);
  const form = dialog(page, "Registrar despesa");

  await expect(form.getByRole("button", { name: "Sim" })).toHaveAttribute(
    "aria-pressed",
    "true",
  );
  await expect(
    form.getByText("Despesas pagas descontam do balanço na data do pagamento."),
  ).toBeVisible();

  const occurrence = shift(todayUtc, -3);
  await fillExpense(page, {
    amount: "1234,50",
    date: occurrence,
    category: "Aluguel",
    description: "Sala de março",
  });
  await expect(form.getByLabel("Paga em")).toHaveValue(occurrence);
  await form.getByLabel("Paga em").fill(yesterday);
  await form.getByRole("button", { name: "Registrar despesa" }).click();

  await expect(form).toHaveCount(0);
  await expect(
    page.getByText(
      `Despesa registrada como paga: R$ 1.234,50, paga em ${longDay(yesterday)}.`,
    ),
  ).toBeVisible();
  const sent = posts(server);
  expect(sent).toHaveLength(1);
  expect(sent[0].path).toBe("/api/v2/particular/despesas");
  expect(sent[0].query).toBe("");
  expect(sent[0].body).toEqual({
    commandId: expect.stringMatching(uuidPattern),
    amountCents: 123450,
    occurrenceDate: occurrence,
    category: "Aluguel",
    description: "Sala de março",
    paidOn: yesterday,
  });
  const paidQueries = () =>
    server.log.filter(
      (entry) =>
        entry.method === "GET" && entry.query === "?status=Paid&limit=100",
    );
  await expect.poll(() => paidQueries().length).toBeGreaterThanOrEqual(2);
  expect(
    await page.evaluate((key) => sessionStorage.getItem(key), storageKey),
  ).toBeNull();
});

test("registra uma despesa prevista e não envia data de pagamento", async ({
  page,
}) => {
  const server: Server = { store: [], log: [] };
  await openFinance(page, "/#/financeiro", server);
  await openForm(page);
  const form = dialog(page, "Registrar despesa");

  await form.getByRole("button", { name: "Não" }).click();
  await expect(form.getByRole("button", { name: "Não" })).toHaveAttribute(
    "aria-pressed",
    "true",
  );
  await expect(form.getByLabel("Paga em")).toHaveCount(0);
  await expect(
    form.getByText(
      "Despesas previstas não descontam do balanço. Marque como paga em Movimentações quando pagar.",
    ),
  ).toBeVisible();

  await fillExpense(page, {
    amount: "80",
    date: todayUtc,
    category: "Material",
    description: "  Esmaltes  ",
  });
  await form.getByRole("button", { name: "Registrar despesa" }).click();

  await expect(form).toHaveCount(0);
  await expect(
    page.getByText(
      `Despesa registrada: R$ 80,00, ocorrida em ${longDay(todayUtc)}.`,
    ),
  ).toBeVisible();
  const sent = posts(server);
  expect(sent).toHaveLength(1);
  expect(sent[0].body).toEqual({
    commandId: expect.stringMatching(uuidPattern),
    amountCents: 8000,
    occurrenceDate: todayUtc,
    category: "Material",
    description: "Esmaltes",
  });
  expect(Object.keys(sent[0].body as object)).not.toContain("paidOn");
});

test("valida os campos da despesa antes de enviar", async ({ page }) => {
  const server: Server = { store: [], log: [] };
  await openFinance(page, "/#/financeiro", server);
  await openForm(page);
  const form = dialog(page, "Registrar despesa");
  const submit = form.getByRole("button", { name: "Registrar despesa" });

  await submit.click();
  await expect(form.getByRole("alert")).toHaveText(
    "Confira o valor positivo em reais, as datas e os textos sem quebras de linha.",
  );

  await fillExpense(page, {
    amount: "0",
    date: todayUtc,
    category: "Material",
    description: "Esmaltes",
  });
  await submit.click();
  await expect(form.getByRole("alert")).toHaveText(
    "Confira o valor positivo em reais, as datas e os textos sem quebras de linha.",
  );

  await form.getByLabel("Valor (R$)").fill("25,90");
  await form.getByLabel("Paga em").fill(tomorrow);
  await submit.click();
  await expect(form.getByRole("alert")).toHaveText(
    "A data do pagamento não pode ser depois de hoje.",
  );

  await form.getByRole("button", { name: "Não" }).click();
  await form.getByLabel("Descrição").fill("");
  await submit.click();
  await expect(form.getByRole("alert")).toHaveText(
    "Confira o valor positivo em reais, a data de ocorrência e os textos sem quebras de linha.",
  );
  expect(posts(server)).toHaveLength(0);
});

test("marca uma despesa prevista como paga na lista de movimentações", async ({
  page,
}) => {
  const server: Server = {
    store: [paid(1, "Aluguel", 120000), planned(2, "Material", 8000)],
    log: [],
  };
  await openFinance(page, "/#/financeiro?aba=despesas", server);

  const list = page.getByRole("region", { name: "Despesas particulares" });
  await expect(list).toContainText("Aluguel");
  await expect(list).toContainText("− R$ 1.200,00");
  await expect(list).toContainText("Paga em");
  const row = list.locator(".fin-due").filter({ hasText: "Material" });
  await expect(row).toContainText("− R$ 80,00");
  await expect(page.locator(".fin-total")).toHaveText(
    "2 despesas · R$ 1.280,00 · R$ 1.200,00 pagas",
  );
  expect(
    server.log.some(
      (entry) => entry.method === "GET" && entry.query === "?limit=100",
    ),
  ).toBe(true);

  await row.getByRole("button", { name: "Marcar como paga" }).click();
  const confirm = dialog(page, "Marcar despesa como paga");
  await expect(confirm).toContainText(
    `Material: R$ 80,00, ocorrida em ${longDay(todayUtc)}. Esta ação não pode ser desfeita.`,
  );
  await expect(confirm.getByLabel("Paga em")).toHaveValue(todayUtc);

  await confirm.getByLabel("Paga em").fill(tomorrow);
  await confirm.getByRole("button", { name: "Confirmar pagamento" }).click();
  await expect(confirm.getByRole("alert")).toHaveText(
    "A data do pagamento não pode ser depois de hoje.",
  );
  expect(posts(server)).toHaveLength(0);

  await confirm.getByLabel("Paga em").fill(yesterday);
  await confirm.getByRole("button", { name: "Confirmar pagamento" }).click();

  await expect(confirm).toHaveCount(0);
  await expect(
    page.getByText(`Despesa marcada como paga em ${longDay(yesterday)}.`),
  ).toBeVisible();
  const sent = posts(server, "/marcar-paga");
  expect(sent).toHaveLength(1);
  expect(sent[0].path).toBe(
    `/api/v2/particular/despesas/${expenseId(2)}/marcar-paga`,
  );
  expect(sent[0].body).toEqual({
    commandId: expect.stringMatching(uuidPattern),
    paidOn: yesterday,
  });
  await expect(
    list.getByRole("button", { name: "Marcar como paga" }),
  ).toHaveCount(0);
  await expect(page.locator(".fin-total")).toHaveText(
    "2 despesas · R$ 1.280,00 · todas pagas",
  );
});

test("reenvia a mesma despesa depois de conferir que ela não foi registrada", async ({
  page,
}) => {
  const server: Server = {
    store: [],
    log: [],
    create: (_body, call) =>
      call === 1
        ? { status: 500, body: { codigo: "FALHA", mensagem: "Erro interno" } }
        : undefined,
  };
  await openFinance(page, "/#/financeiro", server);
  await openForm(page);
  const form = dialog(page, "Registrar despesa");
  await form.getByRole("button", { name: "Não" }).click();
  await fillExpense(page, {
    amount: "50,00",
    date: todayUtc,
    category: "Transporte",
    description: "Corrida até o cliente",
  });
  await form.getByRole("button", { name: "Registrar despesa" }).click();

  await expect(form.getByRole("alert")).toHaveText(uncertain);
  await expect(
    form.getByText(
      "Um registro de despesa aguarda conferência. Novos envios ficam bloqueados até consultar o resultado.",
    ),
  ).toBeVisible();
  await expect(
    form.getByRole("button", { name: "Registrar despesa" }),
  ).toBeDisabled();
  const first = posts(server)[0].body as CreateBody;
  const saved = JSON.parse(
    (await page.evaluate((key) => sessionStorage.getItem(key), storageKey)) ??
      "null",
  );
  expect(saved).toMatchObject({
    commandId: first.commandId,
    kind: "Create",
    expenseId: null,
  });

  await form
    .getByRole("button", { name: "Conferir resultado antes de repetir" })
    .click();
  await expect(
    form.getByText(
      "A despesa não foi registrada. Confira os mesmos dados antes de reenviar.",
    ),
  ).toBeVisible();
  const lookups = server.log.filter(
    (entry) => entry.method === "GET" && entry.path.includes("/comandos/"),
  );
  expect(lookups).toHaveLength(1);
  expect(lookups[0].path).toBe(
    `/api/v2/particular/despesas/comandos/${first.commandId}`,
  );
  expect(lookups[0].query).toBe("");

  await form.getByRole("button", { name: "Reenviar a mesma despesa" }).click();
  await expect(form).toHaveCount(0);
  await expect(
    page.getByText(
      `Despesa registrada: R$ 50,00, ocorrida em ${longDay(todayUtc)}.`,
    ),
  ).toBeVisible();
  const sent = posts(server);
  expect(sent).toHaveLength(2);
  expect(sent[1].body).toEqual(first);
  expect(
    await page.evaluate((key) => sessionStorage.getItem(key), storageKey),
  ).toBeNull();
});

test("conclui o registro quando a conferência encontra a despesa criada após falha de rede", async ({
  page,
}) => {
  let accepted: Expense | null = null;
  const server: Server = {
    store: [],
    log: [],
    create: (body, call) => {
      if (call > 1) return undefined;
      accepted = fromBody(body, expenseId(7));
      server.store.push(accepted);
      return "abort";
    },
    command: (id) => ({
      status: 200,
      body: { commandId: id, state: "Created", expense: accepted },
    }),
  };
  await openFinance(page, "/#/financeiro", server);
  await openForm(page);
  const form = dialog(page, "Registrar despesa");
  await fillExpense(page, {
    amount: "99,90",
    date: yesterday,
    category: "Curso",
    description: "Mentoria",
  });
  await form.getByRole("button", { name: "Registrar despesa" }).click();

  await expect(form.getByRole("alert")).toHaveText(uncertain);
  await form
    .getByRole("button", { name: "Conferir resultado antes de repetir" })
    .click();

  await expect(form).toHaveCount(0);
  await expect(
    page.getByText(
      `Despesa registrada como paga: R$ 99,90, paga em ${longDay(yesterday)}.`,
    ),
  ).toBeVisible();
  const first = posts(server)[0].body as CreateBody;
  expect(posts(server)).toHaveLength(1);
  expect(first).toEqual({
    commandId: expect.stringMatching(uuidPattern),
    amountCents: 9990,
    occurrenceDate: yesterday,
    category: "Curso",
    description: "Mentoria",
    paidOn: yesterday,
  });
  const lookups = server.log.filter(
    (entry) => entry.method === "GET" && entry.path.includes("/comandos/"),
  );
  expect(lookups.map((entry) => entry.path)).toEqual([
    `/api/v2/particular/despesas/comandos/${first.commandId}`,
  ]);
  expect(
    await page.evaluate((key) => sessionStorage.getItem(key), storageKey),
  ).toBeNull();
});

test("confere o pagamento incerto de uma despesa e conclui quando o servidor já registrou", async ({
  page,
}) => {
  const target = planned(2, "Material", 8000);
  const server: Server = {
    store: [target],
    log: [],
    mark: (id, body) => {
      server.store[0] = markedPaid(target, body.paidOn ?? todayUtc);
      return { status: 503, body: { codigo: "FALHA", mensagem: id } };
    },
    command: (id) => ({
      status: 200,
      body: { commandId: id, state: "MarkedPaid", expense: server.store[0] },
    }),
  };
  await openFinance(page, "/#/financeiro?aba=despesas", server);
  const list = page.getByRole("region", { name: "Despesas particulares" });
  await list.getByRole("button", { name: "Marcar como paga" }).click();
  const confirm = dialog(page, "Marcar despesa como paga");
  await confirm.getByLabel("Paga em").fill(yesterday);
  await confirm.getByRole("button", { name: "Confirmar pagamento" }).click();
  await expect(confirm.getByRole("alert")).toHaveText(uncertain);

  await confirm.getByRole("button", { name: "Voltar" }).click();
  await expect(confirm).toHaveCount(0);
  await expect(
    list.getByRole("button", { name: "Marcar como paga" }),
  ).toBeDisabled();
  const sent = posts(server, "/marcar-paga");
  expect(sent).toHaveLength(1);
  const body = sent[0].body as MarkBody;
  expect(body).toEqual({
    commandId: expect.stringMatching(uuidPattern),
    paidOn: yesterday,
  });
  const saved = JSON.parse(
    (await page.evaluate((key) => sessionStorage.getItem(key), storageKey)) ??
      "null",
  );
  expect(saved).toMatchObject({
    commandId: body.commandId,
    kind: "MarkPaid",
    expenseId: target.id,
  });

  await list
    .getByRole("button", { name: "Conferir resultado antes de repetir" })
    .click();
  await expect(
    page.getByText(`Despesa marcada como paga em ${longDay(yesterday)}.`),
  ).toBeVisible();
  const lookups = server.log.filter(
    (entry) => entry.method === "GET" && entry.path.includes("/comandos/"),
  );
  expect(lookups.map((entry) => entry.path)).toEqual([
    `/api/v2/particular/despesas/comandos/${body.commandId}`,
  ]);
  expect(
    await page.evaluate((key) => sessionStorage.getItem(key), storageKey),
  ).toBeNull();
  await expect(
    list.getByRole("button", { name: "Marcar como paga" }),
  ).toHaveCount(0);
});

test("retoma a conferência ao recarregar e reenvia o pagamento com o mesmo comando", async ({
  page,
}) => {
  const target = planned(3, "Material", 8000);
  const server: Server = {
    store: [target],
    log: [],
    mark: (_id, _body, call) =>
      call === 1
        ? { status: 500, body: { codigo: "FALHA", mensagem: "Erro interno" } }
        : undefined,
  };
  await openFinance(page, "/#/financeiro?aba=despesas", server);
  const list = page.getByRole("region", { name: "Despesas particulares" });
  await list.getByRole("button", { name: "Marcar como paga" }).click();
  const confirm = dialog(page, "Marcar despesa como paga");
  await confirm.getByRole("button", { name: "Confirmar pagamento" }).click();
  await expect(confirm.getByRole("alert")).toHaveText(uncertain);
  const first = posts(server, "/marcar-paga")[0].body as MarkBody;
  expect(first).toEqual({
    commandId: expect.stringMatching(uuidPattern),
    paidOn: todayUtc,
  });

  await page.reload();
  await expect(
    page.getByText(
      "O pagamento não foi registrado. Você pode reenviar a mesma confirmação.",
    ),
  ).toBeVisible();
  const lookups = server.log.filter(
    (entry) => entry.method === "GET" && entry.path.includes("/comandos/"),
  );
  expect(lookups.length).toBeGreaterThan(0);
  for (const lookup of lookups)
    expect(lookup.path).toBe(
      `/api/v2/particular/despesas/comandos/${first.commandId}`,
    );

  const retry = page
    .getByRole("region", { name: "Despesas particulares" })
    .getByRole("button", { name: "Marcar como paga" });
  await expect(retry).toBeEnabled();
  await retry.click();
  await dialog(page, "Marcar despesa como paga")
    .getByRole("button", { name: "Confirmar pagamento" })
    .click();
  await expect(
    page.getByText(`Despesa marcada como paga em ${longDay(todayUtc)}.`),
  ).toBeVisible();
  const sent = posts(server, "/marcar-paga");
  expect(sent).toHaveLength(2);
  expect(sent[1].path).toBe(sent[0].path);
  expect(sent[1].body).toEqual(first);
});
