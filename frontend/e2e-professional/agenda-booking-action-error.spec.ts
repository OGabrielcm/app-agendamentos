import { test, expect, type Page } from "@playwright/test";
import { mockApi, respond, type Handler } from "./mockApi";

const day = "2026-03-03";
const refusal = {
  codigo: "AGENDAMENTO_INDISPONIVEL",
  mensagem: "Este agendamento mudou em outro aparelho.",
};

async function app(
  page: Page,
  options: { fail: boolean; reloadStatus?: number; cancelled?: boolean },
) {
  const state = { acted: false, delivered: 0, confirmed: false };
  const handler: Handler = (route, url) => {
    const path = url.pathname;
    if (path === "/api/auth/session")
      return respond(route, {
        accessToken: "synthetic-interface-session",
        expiresAt: "2026-03-02T23:00:00Z",
        usuario: {
          id: "00000000-0000-0000-0000-000000000001",
          nome: "Conta sintética",
        },
      });
    if (path === "/api/v2/particular/agendamentos")
      return (async () => {
        const reload = state.acted;
        if (reload) await new Promise((resolve) => setTimeout(resolve, 600));
        if (reload && options.reloadStatus)
          await respond(route, {}, options.reloadStatus);
        else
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
              status: reload && options.cancelled ? "Cancelado" : "Agendado",
              note: null,
              confirmedAtUtc: state.confirmed ? "2026-03-02T09:00:00Z" : null,
              arrivedAtUtc: null,
            },
          ]);
        state.delivered += 1;
      })();
    if (
      path === "/api/v2/particular/agendamentos/b1/confirmar" ||
      path === "/api/v2/particular/agendamentos/b1/cancelar"
    ) {
      state.acted = true;
      if (options.fail) return respond(route, refusal, 409);
      state.confirmed = true;
      return respond(route, {});
    }
    if (path === "/api/v2/particular/clientes")
      return respond(route, [
        { id: "c-b1", name: "Ana Souza", mobile: "", active: true },
      ]);
  };
  await page.clock.setFixedTime(new Date("2026-03-02T09:00:00Z"));
  await mockApi(page, handler);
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
  const state = await app(page, { fail: true });
  const before = state.delivered;

  await page.getByRole("button", { name: "Marcar confirmado" }).click();

  await expect(page.getByText(refusal.mensagem)).toBeVisible();
  await expect(
    page.getByRole("button", { name: "Marcar confirmado" }),
  ).toBeDisabled();
  await expect.poll(() => state.delivered).toBeGreaterThan(before);
  await expect(
    page.getByRole("button", { name: "Marcar confirmado" }),
  ).toBeEnabled();
  await expect(page.getByText(refusal.mensagem)).toBeVisible();
  await expect(
    page.getByRole("button", { name: "Marcar confirmado" }),
  ).toBeVisible();
  await expect(page.locator(".ag-detail .ag-chip")).toHaveText("Agendado");
});

test("mantém a confirmação de cancelamento e o erro ao falhar cancelar", async ({
  page,
}) => {
  const state = await app(page, { fail: true, cancelled: true });
  const before = state.delivered;

  await page.getByRole("button", { name: "Cancelar agendamento" }).click();
  await page.getByRole("button", { name: "Confirmar cancelamento" }).click();

  await expect.poll(() => state.delivered).toBeGreaterThan(before);
  await expect(page.getByText(refusal.mensagem)).toBeVisible();
  await expect(
    page.getByRole("button", { name: "Confirmar cancelamento" }),
  ).toHaveCount(0);
  await expect(page.getByText(refusal.mensagem)).toBeVisible();
});

test("fecha o painel quando a recarga depois da falha também falha", async ({
  page,
}) => {
  const state = await app(page, { fail: true, reloadStatus: 500 });
  const before = state.delivered;

  await page.getByRole("button", { name: "Marcar confirmado" }).click();

  await expect.poll(() => state.delivered).toBeGreaterThan(before);
  await expect(
    page.getByRole("button", { name: "Marcar confirmado" }),
  ).toHaveCount(0);
  await expect(
    page.getByRole("alert").filter({
      hasText: "Não foi possível concluir a solicitação.",
    }),
  ).toBeVisible();
});

test("no sucesso o painel recarrega e mostra o novo status", async ({
  page,
}) => {
  await app(page, { fail: false });

  await page.getByRole("button", { name: "Marcar confirmado" }).click();

  await expect(page.getByText("Marcado como confirmado.")).toBeVisible();
  await expect(page.locator(".ag-detail .ag-chip")).toHaveText("Confirmado");
  await expect(
    page.getByRole("button", { name: "Marcar confirmado" }),
  ).toHaveCount(0);
});
