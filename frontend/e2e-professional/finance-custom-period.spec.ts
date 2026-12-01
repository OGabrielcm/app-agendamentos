import { test, expect, type Page } from "@playwright/test";
import { mockApi, respond } from "./mockApi";

const pinned = "2026-03-15T12:00:00Z";
const monthStart = "2026-03-01";
const monthEnd = "2026-03-31";

type Range = { from: string | null; to: string | null };

async function openFinance(page: Page) {
  const summaries: Range[] = [];
  const errors: string[] = [];
  page.on("pageerror", (error) => errors.push(error.message));
  await mockApi(page, (route, url) => {
    const path = url.pathname;
    if (path === "/api/auth/session")
      return respond(route, {
        accessToken: "synthetic-interface-session",
        expiresAt: new Date(Date.parse(pinned) + 86400000).toISOString(),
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
    if (path === "/api/v2/financeiro/resumo") {
      const from = url.searchParams.get("from");
      const to = url.searchParams.get("to");
      summaries.push({ from, to });
      return respond(route, {
        from,
        to,
        received: { cents: 0, count: 0 },
        receivable: { cents: 0, count: 0 },
        scheduled: { cents: 0, count: 0 },
        missed: { cents: 0, count: 0 },
        byMethod: [],
        byDay: [],
        receivables: [],
        movements: [],
      });
    }
    if (path === "/api/v2/particular/despesas")
      return respond(route, { items: [], nextCursor: null });
    return undefined;
  });
  await page.clock.setFixedTime(new Date(pinned));
  await page.goto("/#/financeiro");
  await expect(
    page.getByRole("region", { name: "Balanço de março" }),
  ).toBeVisible();
  await page.getByRole("button", { name: "Personalizado" }).click();
  await expect(dateFrom(page)).toHaveValue(monthStart);
  await expect
    .poll(() => summaries.at(-1))
    .toEqual({ from: monthStart, to: "2026-03-15" });
  return { summaries, errors };
}

const dateFrom = (page: Page) =>
  page.getByRole("textbox", { name: "De", exact: true });
const dateTo = (page: Page) =>
  page.getByRole("textbox", { name: "Até", exact: true });

async function clearAndExpectHandled(
  page: Page,
  summaries: Range[],
  errors: string[],
  clear: () => Promise<void>,
) {
  await clear();
  await expect(page.getByRole("alert")).toHaveText("Escolha as duas datas.");
  await expect(
    page.getByRole("heading", { name: "Financeiro" }).first(),
  ).toBeVisible();
  await expect(dateFrom(page)).toBeVisible();
  await expect(dateTo(page)).toBeVisible();
  const periods = page.getByRole("group", { name: "Período" });
  for (const name of ["Hoje", "Semana", "Março", "Personalizado"])
    await expect(periods.getByRole("button", { name })).toBeVisible();
  expect(summaries.some((item) => !item.from || !item.to)).toBe(false);
  expect(errors).toEqual([]);
}

test("De vazio mostra o aviso sem quebrar a página", async ({ page }) => {
  const { summaries, errors } = await openFinance(page);
  await clearAndExpectHandled(page, summaries, errors, () =>
    dateFrom(page).fill(""),
  );
});

test("Até vazio mostra o aviso sem quebrar a página", async ({ page }) => {
  const { summaries, errors } = await openFinance(page);
  await clearAndExpectHandled(page, summaries, errors, () =>
    dateTo(page).fill(""),
  );
});

test("ano com cinco dígitos em Até não quebra a página", async ({ page }) => {
  const { errors } = await openFinance(page);
  await dateTo(page).evaluate((input: HTMLInputElement) => {
    const setter = Object.getOwnPropertyDescriptor(
      HTMLInputElement.prototype,
      "value",
    )!.set!;
    setter.call(input, "20261-12-03");
    input.dispatchEvent(new Event("input", { bubbles: true }));
    input.dispatchEvent(new Event("change", { bubbles: true }));
  });
  await expect(dateTo(page)).toHaveValue("20261-12-03");
  await expect(
    page.getByRole("heading", { name: "Financeiro" }).first(),
  ).toBeVisible();
  await expect(dateFrom(page)).toBeVisible();
  await expect(dateTo(page)).toBeVisible();
  const periods = page.getByRole("group", { name: "Período" });
  for (const name of ["Hoje", "Semana", "Março", "Personalizado"])
    await expect(periods.getByRole("button", { name })).toBeVisible();
  expect(errors).toEqual([]);
});

test("intervalo válido consulta o resumo e mostra o balanço", async ({
  page,
}) => {
  const { summaries, errors } = await openFinance(page);
  await dateFrom(page).fill("");
  await expect(page.getByRole("alert")).toHaveText("Escolha as duas datas.");
  await dateFrom(page).fill("2026-03-01");
  await dateTo(page).fill("2026-03-10");
  await expect(
    page.getByRole("region", { name: "Balanço de 01/03 a 10/03" }),
  ).toBeVisible();
  await expect
    .poll(() => summaries.at(-1))
    .toEqual({ from: "2026-03-01", to: "2026-03-10" });
  await expect(page.getByRole("alert")).toHaveCount(0);
  expect(errors).toEqual([]);
});
