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

const refusal = {
  codigo: "AGENDAMENTO_INDISPONIVEL",
  mensagem: "Este agendamento mudou em outro aparelho.",
};

async function app(page: Page, fail: boolean) {
  const state = { reads: 0, confirmed: false };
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
      state.reads += 1;
      if (state.reads > 2) await new Promise((r) => setTimeout(r, 600));
      await respond(route, [
        {
          id: "b1",
          customerId: "c-b1",
          customerName: "Ana Souza",
          serviceId: "s1",
          serviceName: "Corte",
          durationMinutes: 30,
          price: 50,
          date: day,
          startTime: "10:00:00",
          endTime: "10:30:00",
          status: "Agendado",
          note: null,
          confirmedAtUtc: state.confirmed ? "2026-01-01T00:00:00Z" : null,
          arrivedAtUtc: null,
        },
      ]);
    } else if (
      path === "/api/v2/particular/agendamentos/b1/confirmar" ||
      path === "/api/v2/particular/agendamentos/b1/cancelar"
    ) {
      if (fail) await respond(route, refusal, 409);
      else {
        state.confirmed = true;
        await respond(route, {});
      }
    } else if (path === "/api/v2/particular/clientes") {
      await respond(route, [
        { id: "c-b1", name: "Ana Souza", mobile: "", active: true },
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
  await expect(
    page.getByRole("button", { name: "Marcar confirmado" }),
  ).toBeVisible();
  return state;
}

test("mantém o painel aberto com o erro ao falhar marcar confirmado", async ({
  page,
}) => {
  const state = await app(page, true);
  const before = state.reads;

  await page.getByRole("button", { name: "Marcar confirmado" }).click();

  await expect.poll(() => state.reads).toBeGreaterThan(before);
  await expect(page.getByText(refusal.mensagem)).toBeVisible();
  await expect(
    page.getByRole("button", { name: "Marcar confirmado" }),
  ).toBeVisible();
  await page.waitForTimeout(1000);
  await expect(page.getByText(refusal.mensagem)).toBeVisible();
  await expect(page.locator(".ag-detail .ag-chip")).toHaveText("Agendado");
});

test("mantém a confirmação de cancelamento e o erro ao falhar cancelar", async ({
  page,
}) => {
  const state = await app(page, true);
  const before = state.reads;

  await page.getByRole("button", { name: "Cancelar agendamento" }).click();
  await page.getByRole("button", { name: "Confirmar cancelamento" }).click();

  await expect.poll(() => state.reads).toBeGreaterThan(before);
  await expect(page.getByText(refusal.mensagem)).toBeVisible();
  await page.waitForTimeout(1000);
  await expect(page.getByText(refusal.mensagem)).toBeVisible();
  await expect(
    page.getByRole("button", { name: "Confirmar cancelamento" }),
  ).toBeVisible();
});

test("no sucesso o painel recarrega e mostra o novo status", async ({
  page,
}) => {
  await app(page, false);

  await page.getByRole("button", { name: "Marcar confirmado" }).click();

  await expect(page.getByText("Marcado como confirmado.")).toBeVisible();
  await expect(page.locator(".ag-detail .ag-chip")).toHaveText("Confirmado");
  await expect(
    page.getByRole("button", { name: "Marcar confirmado" }),
  ).toHaveCount(0);
});
