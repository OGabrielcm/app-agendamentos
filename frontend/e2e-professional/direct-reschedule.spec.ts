import { test, expect, type Page, type Route } from "@playwright/test";

function respond(route: Route, body: unknown, status = 200) {
  return route.fulfill({
    status,
    contentType: "application/json",
    body: JSON.stringify(body),
  });
}

const iso = (date: Date) => date.toISOString().slice(0, 10);
const now = new Date();
const tomorrow = new Date(
  Date.UTC(now.getUTCFullYear(), now.getUTCMonth(), now.getUTCDate() + 1),
);
const day = iso(tomorrow);

const booking = (
  id: string,
  customerName: string,
  start: string,
  end: string,
) => ({
  id,
  customerId: `c-${id}`,
  customerName,
  serviceId: "s1",
  serviceName: "Corte",
  durationMinutes: 30,
  price: 50,
  date: day,
  startTime: `${start}:00`,
  endTime: `${end}:00`,
  status: "Agendado",
  note: null,
  confirmedAtUtc: null,
  arrivedAtUtc: null,
});

async function app(
  page: Page,
  reschedule: (route: Route) => Promise<void>,
  sent: unknown[],
) {
  await page.route("**/api/**", async (route) => {
    const path = new URL(route.request().url()).pathname;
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
    } else if (path === "/api/v2/particular/agendamentos") {
      await respond(route, [
        booking("b1", "Ana Souza", "10:00", "10:30"),
        booking("b2", "Bruno Lima", "14:00", "14:30"),
      ]);
    } else if (path === "/api/v2/particular/agendamentos/b1/remarcar") {
      sent.push(route.request().postDataJSON());
      await reschedule(route);
    } else if (path === "/api/v2/particular/clientes") {
      await respond(route, [
        {
          id: "c-b1",
          name: "Ana Souza",
          mobile: "(11) 98888-7777",
          active: true,
        },
        { id: "c-b2", name: "Bruno Lima", mobile: "", active: true },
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
  await page.getByRole("button", { name: "Próximo" }).first().click();
  await page
    .getByRole("button", { name: /Ana Souza, Corte/ })
    .first()
    .click();
  await page.getByRole("button", { name: "Remarcar" }).click();
}

test("muda o horário direto e oferece a mensagem pronta no WhatsApp", async ({
  page,
}) => {
  const sent: unknown[] = [];
  await app(page, (route) => respond(route, {}), sent);

  const time = page.getByLabel("Novo horário");
  await time.selectOption("14:15");
  await expect(
    page.getByText("Conflita com Bruno Lima às 14:00."),
  ).toBeVisible();
  await expect(
    page.getByRole("button", { name: "Mudar horário" }),
  ).toBeDisabled();

  await time.selectOption("15:00");
  await expect(page.getByText(/Livre: .*15:00–15:30/)).toBeVisible();
  await page.getByRole("button", { name: "Mudar horário" }).click();

  expect(sent).toEqual([{ date: day, startTime: "15:00" }]);
  await expect(
    page.getByText(/Horário mudado para .* às 15:00\./).first(),
  ).toBeVisible();
  const whatsapp = page.getByRole("link", { name: "Avisar Ana no WhatsApp" });
  const href = decodeURIComponent((await whatsapp.getAttribute("href")) ?? "");
  expect(href).toContain("https://wa.me/5511988887777?text=");
  expect(href).toContain("Olá, Ana! Seu horário de Corte mudou para");
  expect(href).toContain("às 15:00.");
  await expect(
    page.getByText("Prefere que o cliente aceite antes?"),
  ).toHaveCount(0);

  await page
    .locator(".ag-moved")
    .getByRole("button", { name: "Fechar" })
    .click();
  await expect(page.getByRole("button", { name: "Mudar horário" })).toHaveCount(
    0,
  );
});

test("mostra a recusa do servidor e mantém a proposta como alternativa", async ({
  page,
}) => {
  const sent: unknown[] = [];
  await app(
    page,
    (route) =>
      respond(
        route,
        {
          codigo: "LIMITE_AGENDAMENTOS",
          mensagem:
            "Você chegou aos 30 atendimentos do plano grátis deste mês.",
        },
        409,
      ),
    sent,
  );

  await page.getByLabel("Novo horário").selectOption("16:00");
  await page.getByRole("button", { name: "Mudar horário" }).click();
  await expect(
    page.getByText(
      "Você chegou aos 30 atendimentos do plano grátis deste mês.",
    ),
  ).toBeVisible();
  await expect(
    page.getByRole("link", { name: "Avisar Ana no WhatsApp" }),
  ).toHaveCount(0);

  await page.getByRole("button", { name: /Enviar como proposta/ }).click();
  await expect(
    page.getByText(
      "Pela proposta, o horário só muda na agenda quando o cliente aceitar",
    ),
  ).toBeVisible();
});
