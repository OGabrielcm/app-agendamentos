import { test, expect, type Page, type Route } from "@playwright/test";

function respond(route: Route, body: unknown, status = 200) {
  return route.fulfill({
    status,
    contentType: "application/json",
    body: JSON.stringify(body),
  });
}

const today = new Date().toISOString().slice(0, 10);
const bookings = (count: number) =>
  Array.from({ length: count }, (_, index) => ({
    id: `b${index}`,
    customerId: "c1",
    customerName: "Ana Souza",
    serviceId: "s1",
    serviceName: "Corte",
    durationMinutes: 30,
    price: 50,
    date: today,
    startTime: "08:00:00",
    endTime: "08:30:00",
    status: index === 0 ? "Cancelado" : "Agendado",
    note: null,
    confirmedAtUtc: null,
    arrivedAtUtc: null,
  }));

async function app(
  page: Page,
  limit: number | null,
  count: number,
  create?: (route: Route) => Promise<void>,
) {
  await page.route("**/api/**", async (route) => {
    const url = new URL(route.request().url());
    const path = url.pathname;
    if (path === "/api/auth/session") {
      await respond(route, {
        accessToken: "synthetic-interface-session",
        expiresAt: new Date(Date.now() + 3600000).toISOString(),
        usuario: {
          id: "00000000-0000-0000-0000-000000000001",
          nome: "Conta sintética",
        },
      });
    } else if (path === "/api/v2/fuso-horario") {
      await respond(route, { timeZoneId: "Etc/UTC" });
    } else if (path === "/api/v2/particular/horario-atendimento") {
      await respond(route, {
        configured: true,
        days: [0, 1, 2, 3, 4, 5, 6].map((dayOfWeek) => ({
          dayOfWeek,
          intervals: [{ startTime: "08:00:00", endTime: "18:00:00" }],
        })),
      });
    } else if (path === "/api/v2/particular/direitos") {
      await respond(route, {
        state: limit ? "Free" : "Paid",
        paidCycle: null,
        monthlyBookingLimit: limit,
      });
    } else if (
      path === "/api/v2/particular/agendamentos" &&
      route.request().method() === "POST"
    ) {
      await create?.(route);
    } else if (path === "/api/v2/particular/agendamentos") {
      const monthQuery = url.searchParams.get("from")?.endsWith("-01");
      await respond(route, monthQuery ? bookings(count + 1) : []);
    } else if (path === "/api/v2/particular/clientes") {
      await respond(route, [
        { id: "c1", name: "Ana Souza", mobile: "", active: true },
      ]);
    } else if (path === "/api/v2/particular/servicos") {
      await respond(route, [
        {
          id: "s1",
          name: "Corte",
          durationMinutes: 30,
          price: 50,
          active: true,
        },
      ]);
    } else {
      await respond(route, []);
    }
  });
  await page.goto("/#/agenda");
  await expect(page.getByRole("heading", { name: "Agenda" })).toBeVisible();
}

test("avisa quando faltam 5 atendimentos do plano grátis", async ({ page }) => {
  await app(page, 30, 25);
  await expect(
    page.getByText("Faltam 5 atendimentos do plano grátis neste mês."),
  ).toBeVisible();
});

test("não avisa antes dos 25 nem no plano pago", async ({ page }) => {
  await app(page, 30, 24);
  await expect(page.locator(".ag-quota")).toHaveCount(0);
  await page.unrouteAll({ behavior: "ignoreErrors" });
  await page.goto("about:blank");
  await app(page, null, 40);
  await expect(page.locator(".ag-quota")).toHaveCount(0);
});

test("explica o limite ao tentar marcar o 31º", async ({ page }) => {
  await app(page, 30, 30, (route) =>
    respond(
      route,
      {
        codigo: "LIMITE_AGENDAMENTOS",
        mensagem:
          "O plano gratuito permite 30 atendimentos particulares por mês.",
      },
      409,
    ),
  );
  const text =
    "Você chegou aos 30 atendimentos do plano grátis deste mês. Os já marcados continuam valendo. Para marcar mais, assine o plano pago ou aguarde o dia 1º.";
  await expect(page.locator(".ag-quota")).toHaveText(text);

  await page.getByRole("button", { name: "Novo agendamento" }).click();
  await page.getByRole("dialog").getByLabel("Cliente").selectOption("c1");
  await page.getByRole("dialog").getByLabel("Serviço").selectOption("s1");
  const tomorrow = new Date(Date.now() + 86400000).toISOString().slice(0, 10);
  await page.getByRole("dialog").getByLabel("Dia").fill(tomorrow);
  await page.getByRole("dialog").getByLabel("Horário").selectOption("10:00");
  await page.getByRole("button", { name: "Agendar", exact: true }).click();
  await expect(page.getByRole("dialog").getByText(text)).toBeVisible();
});
