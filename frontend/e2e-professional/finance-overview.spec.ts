import { test, expect, type Page } from "@playwright/test";
import { mockApi, respond } from "./mockApi";

const isoDay = (date: Date) => date.toISOString().slice(0, 10);
const shift = (day: string, delta: number) => {
  const value = new Date(`${day}T12:00:00Z`);
  value.setUTCDate(value.getUTCDate() + delta);
  return isoDay(value);
};
const todayUtc = isoDay(new Date());
const weekStart = shift(
  todayUtc,
  -((new Date(`${todayUtc}T12:00:00Z`).getUTCDay() + 6) % 7),
);
const weekEnd = shift(weekStart, 6);
const monthStart = `${todayUtc.slice(0, 8)}01`;
const monthEnd = (() => {
  const next = new Date(`${monthStart}T12:00:00Z`);
  next.setUTCMonth(next.getUTCMonth() + 1);
  return shift(isoDay(next), -1);
})();
const monthName = new Intl.DateTimeFormat("pt-BR", {
  month: "long",
  timeZone: "UTC",
}).format(new Date(`${todayUtc}T12:00:00Z`));
const monthTitle = monthName.replace(/^./, (letter) => letter.toUpperCase());
const farBack = shift(todayUtc, -40);

type Row = {
  bookingId: string;
  date: string;
  startTime: string;
  customerId: string;
  customerName: string;
  customerMobile: string;
  serviceName: string;
  status: "Pago" | "AReceber" | "Agendado" | "Faltou";
  priceCents: number | null;
  paymentMethod: string | null;
  discountCents: number;
  amountCents: number | null;
  paidAtUtc: string | null;
};

const row = (
  id: string,
  customerName: string,
  serviceName: string,
  status: Row["status"],
  date: string,
  amountCents: number | null,
  extra: Partial<Row> = {},
): Row => ({
  bookingId: id,
  date,
  startTime: "10:00:00",
  customerId: `c-${id}`,
  customerName,
  customerMobile: "11988887777",
  serviceName,
  status,
  priceCents: amountCents,
  paymentMethod: null,
  discountCents: 0,
  amountCents,
  paidAtUtc: null,
  ...extra,
});

const dueToday = row("b4", "Dora Alves", "Corte", "AReceber", todayUtc, 8000);
const dueOld = row("b5", "Edu Rocha", "Henna", "AReceber", farBack, 4000);
const movements: Row[] = [
  row("b1", "Ana Souza", "Corte", "Pago", todayUtc, 30000, {
    paymentMethod: "Pix",
    paidAtUtc: `${todayUtc}T12:00:00Z`,
  }),
  row("b2", "Bruno Lima", "Henna", "Pago", todayUtc, 10000, {
    paymentMethod: "Dinheiro",
    paidAtUtc: `${todayUtc}T12:00:00Z`,
  }),
  row("b3", "Carla Dias", "Corte", "Pago", todayUtc, 5000, {
    paymentMethod: "Pix",
    priceCents: 6000,
    discountCents: 1000,
    paidAtUtc: `${todayUtc}T12:00:00Z`,
  }),
  dueToday,
  dueOld,
  row("b6", "Fábio Reis", "Corte", "Agendado", shift(todayUtc, 30), 8000),
  row("b7", "Gil Matos", "Henna", "Faltou", todayUtc, 5000),
];

const summary = {
  from: monthStart,
  to: monthEnd,
  received: { cents: 45000, count: 3 },
  receivable: { cents: 12000, count: 2 },
  scheduled: { cents: 8000, count: 1 },
  missed: { cents: 5000, count: 1 },
  byMethod: [
    { method: "Pix", cents: 35000, count: 2 },
    { method: "Dinheiro", cents: 10000, count: 1 },
  ],
  byDay: [{ date: todayUtc, cents: 45000 }],
  receivables: [dueOld, dueToday],
  movements,
};

const paidExpense = {
  id: "7f3b2c1e-0d4a-4b8e-9a61-2c5d7e9f1a30",
  amountCents: 7500,
  currency: "BRL",
  occurrenceDate: todayUtc,
  category: "Aluguel",
  description: "Sala",
  status: "Paid",
  createdAtUtc: `${todayUtc}T08:00:00Z`,
  paidAtUtc: `${todayUtc}T09:00:00Z`,
  paidOn: todayUtc,
};

type Range = { from: string | null; to: string | null };

async function openFinance(page: Page) {
  const summaries: Range[] = [];
  const expenseQueries: string[] = [];
  await mockApi(page, (route, url) => {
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
    const path = url.pathname;
    if (path === "/api/v2/particular/direitos")
      return respond(route, {
        state: "Paid",
        canCreateFinancialEntries: true,
        financeTrialEndsAtUtc: null,
      });
    if (path === "/api/v2/financeiro/chave-pix")
      return respond(route, { pixKey: null });
    if (path === "/api/v2/financeiro/resumo") {
      summaries.push({
        from: url.searchParams.get("from"),
        to: url.searchParams.get("to"),
      });
      return respond(route, {
        ...summary,
        from: url.searchParams.get("from"),
        to: url.searchParams.get("to"),
      });
    }
    if (path === "/api/v2/particular/despesas") {
      expenseQueries.push(`${route.request().method()} ${url.search}`);
      return respond(route, { items: [paidExpense], nextCursor: null });
    }
    return undefined;
  });
  await page.clock.setFixedTime(new Date(`${todayUtc}T12:00:00Z`));
  await page.goto("/#/financeiro");
  await expect(
    page.getByRole("region", { name: `Balanço de ${monthName}` }),
  ).toBeVisible();
  return { summaries, expenseQueries };
}

const dateFrom = (page: Page) =>
  page.getByRole("textbox", { name: "De", exact: true });
const dateTo = (page: Page) =>
  page.getByRole("textbox", { name: "Até", exact: true });
const period = (page: Page) => page.getByRole("group", { name: "Período" });

test("mostra os números do resumo do mês e desconta a despesa paga", async ({
  page,
}) => {
  const { summaries, expenseQueries } = await openFinance(page);

  await expect
    .poll(() => summaries.at(-1))
    .toEqual({ from: monthStart, to: monthEnd });
  for (const entry of summaries)
    expect(entry).toEqual({ from: monthStart, to: monthEnd });
  expect(expenseQueries).toContain("GET ?status=Paid&limit=100");
  await expect(
    period(page).getByRole("button", { name: monthTitle }),
  ).toHaveAttribute("aria-pressed", "true");

  const hero = page.getByRole("region", { name: `Balanço de ${monthName}` });
  await expect(hero).toContainText("R$ 375,00");
  await expect(hero).toContainText(
    "Recebido R$ 450,00 em 3 atendimentos pagos",
  );
  await expect(hero).toContainText("− R$ 75,00 em despesas pagas");
  const bar = await hero.getByRole("img").getAttribute("aria-label");
  expect(bar?.replace(/\s/g, " ")).toBe(
    "Sobrou R$ 375,00, despesas pagas R$ 75,00, a receber R$ 120,00, ainda por vir R$ 80,00",
  );
  await expect(hero.getByText("Sobrou")).toBeVisible();
  await expect(hero.getByText("Despesas pagas", { exact: true })).toBeVisible();
  await expect(hero.getByText("A receber")).toBeVisible();
  await expect(hero.getByText("Ainda por vir")).toBeVisible();
  await expect(hero).toContainText("1 falta · R$ 50,00 que deixaram de entrar");

  const methods = page.getByRole("region", {
    name: "Como seus clientes pagam",
  });
  await expect(methods).toContainText("R$ 450,00 recebidos");
  await expect(
    methods.getByRole("listitem").filter({ hasText: "Pix" }),
  ).toContainText("R$ 350,00");
  await expect(
    methods.getByRole("listitem").filter({ hasText: "Pix" }),
  ).toContainText("78%");
  await expect(
    methods.getByRole("listitem").filter({ hasText: "Dinheiro" }),
  ).toContainText("22%");
  await expect(
    methods.getByRole("listitem").filter({ hasText: "Não informado" }),
  ).toHaveCount(0);

  const services = page.getByRole("region", { name: "O que mais rende" });
  await expect(services).toContainText("Corte");
  await expect(services).toContainText("R$ 350,00 · 2x");
  await expect(services).toContainText("Henna");
  await expect(services).toContainText("R$ 100,00 · 1x");
});

test("troca o período e pede o resumo com as datas de hoje, semana e mês", async ({
  page,
}) => {
  const { summaries } = await openFinance(page);

  await period(page).getByRole("button", { name: "Hoje" }).click();
  await expect(
    page.getByRole("region", { name: "Balanço de hoje" }),
  ).toBeVisible();
  await expect(
    period(page).getByRole("button", { name: "Hoje" }),
  ).toHaveAttribute("aria-pressed", "true");
  await expect
    .poll(() => summaries.at(-1))
    .toEqual({ from: todayUtc, to: todayUtc });
  await expect(
    page
      .getByRole("region", { name: "Balanço de hoje" })
      .getByText("Ainda hoje"),
  ).toBeVisible();

  await period(page).getByRole("button", { name: "Semana" }).click();
  await expect(
    page.getByRole("region", { name: "Balanço da semana" }),
  ).toBeVisible();
  await expect
    .poll(() => summaries.at(-1))
    .toEqual({ from: weekStart, to: weekEnd });

  await period(page).getByRole("button", { name: monthTitle }).click();
  await expect(
    page.getByRole("region", { name: `Balanço de ${monthName}` }),
  ).toBeVisible();
  await expect
    .poll(() => summaries.at(-1))
    .toEqual({ from: monthStart, to: monthEnd });
});

test("valida o período personalizado e consulta só o intervalo válido", async ({
  page,
}) => {
  const { summaries } = await openFinance(page);
  await period(page).getByRole("button", { name: "Personalizado" }).click();

  await expect(dateFrom(page)).toHaveValue(monthStart);
  await expect(dateTo(page)).toHaveValue(todayUtc);
  await expect
    .poll(() => summaries.at(-1))
    .toEqual({ from: monthStart, to: todayUtc });

  await dateTo(page).fill("2026-03-10");
  await dateFrom(page).fill("2026-03-20");
  await expect(
    page.getByText("A data inicial precisa ser antes da data final."),
  ).toBeVisible();
  await expect(page.locator("#fin-hero")).toHaveCount(0);
  expect(
    summaries.some(
      (item) => item.from === "2026-03-20" && item.to === "2026-03-10",
    ),
  ).toBe(false);

  await dateFrom(page).fill("1999-12-31");
  await expect(
    page.getByText("Escolha datas entre 2000 e 2099."),
  ).toBeVisible();
  expect(summaries.some((item) => item.from === "1999-12-31")).toBe(false);

  const before = summaries.length;
  await dateFrom(page).fill("2026-03-01");
  await expect(
    page.getByRole("region", { name: "Balanço de 01/03 a 10/03" }),
  ).toBeVisible();
  await expect(page.getByText("Escolha datas entre 2000 e 2099.")).toHaveCount(
    0,
  );
  await expect.poll(() => summaries.length).toBeGreaterThan(before);
  await expect
    .poll(() => summaries.at(-1))
    .toEqual({ from: "2026-03-01", to: "2026-03-10" });

  await dateFrom(page).fill("2026-03-10");
  await expect(
    page.getByRole("region", { name: "Balanço de 10/03" }),
  ).toBeVisible();
  await expect
    .poll(() => summaries.at(-1))
    .toEqual({ from: "2026-03-10", to: "2026-03-10" });
});

test("lista o que falta receber e filtra pelo período", async ({ page }) => {
  await openFinance(page);

  const tab = page.getByRole("tab", { name: /^A receber/ });
  await expect(tab).toContainText("2");
  await tab.click();
  await expect(page).toHaveURL(/#\/financeiro\?aba=receber$/);
  await expect(tab).toHaveAttribute("aria-selected", "true");

  const panel = page.getByRole("region", { name: "A receber" });
  await expect(
    panel.getByText("Todos os atendimentos sem pagamento, de qualquer data."),
  ).toBeVisible();
  const old = panel.locator(".fin-due").filter({ hasText: "Edu Rocha" });
  await expect(old).toContainText("Henna");
  await expect(old).toContainText("há 40 dias");
  await expect(old).toContainText("R$ 40,00");
  const recent = panel.locator(".fin-due").filter({ hasText: "Dora Alves" });
  await expect(recent).toContainText("Corte");
  await expect(recent).toContainText("hoje");
  await expect(recent).toContainText("R$ 80,00");
  await expect(
    recent.getByRole("button", { name: "Cobrar no WhatsApp" }),
  ).toBeVisible();

  await panel.getByRole("button", { name: "Do período" }).click();
  await expect(
    panel.getByText(`Atendimentos sem pagamento em ${monthName}.`),
  ).toBeVisible();
  await expect(panel.getByText("Dora Alves")).toBeVisible();
  await expect(panel.getByText("Edu Rocha")).toHaveCount(0);

  await period(page).getByRole("button", { name: "Hoje" }).click();
  await expect(panel.getByText("Dora Alves")).toBeVisible();
  await expect(panel.getByText("Edu Rocha")).toHaveCount(0);
});

test("mostra as movimentações e filtra por situação", async ({ page }) => {
  await openFinance(page);

  await page.getByRole("tab", { name: "Movimentações" }).click();
  await expect(page).toHaveURL(/#\/financeiro\?aba=movimentacoes$/);
  const panel = page.getByRole("region", { name: "Movimentações" });
  await expect(panel.locator(".fin-total")).toHaveText("7 registros");
  await expect(panel.getByRole("row")).toHaveCount(8);

  const ana = panel.getByRole("row").filter({ hasText: "Ana Souza" });
  await expect(ana).toContainText("Corte");
  await expect(ana).toContainText("Pix");
  await expect(ana).toContainText("Pago");
  await expect(ana).toContainText("R$ 300,00");
  const carla = panel.getByRole("row").filter({ hasText: "Carla Dias" });
  await expect(carla).toContainText("desconto de R$ 10,00");
  await expect(carla).toContainText("R$ 50,00");
  const edu = panel.getByRole("row").filter({ hasText: "Edu Rocha" });
  await expect(edu).toContainText("A receber");
  await expect(edu.getByRole("button", { name: "Registrar" })).toBeVisible();

  const filters = panel.locator(".fin-filters");
  await expect(filters.getByRole("button", { name: /^Todos/ })).toContainText(
    "7",
  );
  await expect(filters.getByRole("button", { name: /^Pagos/ })).toContainText(
    "3",
  );
  await expect(
    filters.getByRole("button", { name: /^A receber/ }),
  ).toContainText("2");

  await filters.getByRole("button", { name: /^Pagos/ }).click();
  await expect(panel.locator(".fin-total")).toHaveText("3 pagos · R$ 450,00");
  await expect(panel.getByRole("row")).toHaveCount(4);
  await expect(panel.getByText("Edu Rocha")).toHaveCount(0);

  await filters.getByRole("button", { name: /^Faltas/ }).click();
  await expect(panel.locator(".fin-total")).toHaveText("1 falta · R$ 50,00");
  await expect(
    panel.getByRole("row").filter({ hasText: "Gil Matos" }),
  ).toContainText("Faltou");

  await filters.getByRole("button", { name: /^Agendados/ }).click();
  await expect(panel.locator(".fin-total")).toHaveText("1 agendado · R$ 80,00");
});

test("abre o detalhe de uma movimentação paga com desconto", async ({
  page,
}) => {
  await openFinance(page);
  await page.getByRole("tab", { name: "Movimentações" }).click();
  await page.getByRole("button", { name: "Carla Dias" }).click();

  const detail = page.getByRole("dialog", { name: "Carla Dias" });
  await expect(detail).toContainText("Pago");
  await expect(detail).toContainText("Pix");
  await expect(detail).toContainText("Corte");
  await expect(detail).toContainText("R$ 60,00");
  await expect(detail).toContainText("− R$ 10,00");
  await expect(detail).toContainText("Total");
  await expect(detail).toContainText("R$ 50,00");
  await expect(
    detail.getByRole("button", { name: "Cobrar no WhatsApp" }),
  ).toHaveCount(0);
  await expect(
    detail.getByRole("button", { name: "Registrar pagamento" }),
  ).toHaveCount(0);
});
