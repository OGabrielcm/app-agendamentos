import { test, expect, type Page } from "@playwright/test";
import { mockApi, respond } from "./mockApi";

const now = new Date();
const today = new Date(
  Date.UTC(now.getUTCFullYear(), now.getUTCMonth(), now.getUTCDate()),
)
  .toISOString()
  .slice(0, 10);
const noon = new Date(`${today}T12:00:00Z`);

type Row = {
  id: string;
  customerId: string;
  customerName: string;
  serviceId: string;
  serviceName: string;
  durationMinutes: number;
  price: number;
  date: string;
  startTime: string;
  endTime: string;
  status: string;
  note: string | null;
  confirmedAtUtc: string | null;
  arrivedAtUtc: string | null;
};

const seed = (start: string, end: string, patch: Partial<Row> = {}): Row => ({
  id: "b1",
  customerId: "c1",
  customerName: "Ana Souza",
  serviceId: "s1",
  serviceName: "Corte",
  durationMinutes: 30,
  price: 50,
  date: today,
  startTime: `${start}:00`,
  endTime: `${end}:00`,
  status: "Agendado",
  note: null,
  confirmedAtUtc: null,
  arrivedAtUtc: null,
  ...patch,
});

const moment = "2026-01-01T09:00:00Z";

async function agenda(
  page: Page,
  row: Row,
  actions: Record<string, (row: Row) => Row> = {},
) {
  const sent: { method: string; path: string; body: string | null }[] = [];
  let current: Row | null = row;
  const lists = { total: 0, afterPut: 0 };
  await page.clock.setFixedTime(noon);
  await mockApi(page, (route, url) => {
    const method = route.request().method();
    const path = url.pathname;
    if (path === "/api/auth/session")
      return respond(route, {
        accessToken: "synthetic-interface-session",
        expiresAt: new Date(noon.getTime() + 86400000).toISOString(),
        usuario: {
          id: "00000000-0000-0000-0000-000000000001",
          nome: "Conta sintética",
        },
      });
    if (path === "/api/v2/particular/horario-atendimento")
      return respond(route, {
        configured: true,
        days: [0, 1, 2, 3, 4, 5, 6].map((dayOfWeek) => ({
          dayOfWeek,
          intervals: [{ startTime: "08:00:00", endTime: "18:00:00" }],
        })),
      });
    if (path === "/api/v2/particular/clientes")
      return respond(route, [
        {
          id: "c1",
          name: "Ana Souza",
          mobile: "(11) 98888-7777",
          active: true,
        },
      ]);
    if (path === "/api/v2/particular/servicos")
      return respond(route, [
        {
          id: "s1",
          name: "Corte",
          durationMinutes: 30,
          price: 50,
          active: true,
        },
      ]);
    if (path === "/api/v2/particular/agendamentos" && method === "GET") {
      const from = url.searchParams.get("from") ?? "";
      const to = url.searchParams.get("to") ?? "";
      lists.total += 1;
      if (sent.length) lists.afterPut += 1;
      return respond(
        route,
        current && current.date >= from && current.date <= to ? [current] : [],
      );
    }
    const match = /^\/api\/v2\/particular\/agendamentos\/b1\/([a-z-]+)$/.exec(
      path,
    );
    if (match && method === "PUT") {
      sent.push({ method, path, body: route.request().postData() });
      current = actions[match[1]](current!);
      return respond(route, {});
    }
    return undefined;
  });
  await page.goto("/#/agenda");
  await expect(page.getByRole("heading", { name: "Agenda" })).toBeVisible();
  await page
    .getByRole("button", {
      name: new RegExp(`${row.startTime.slice(0, 5)}, Ana Souza`),
    })
    .first()
    .click();
  const dialog = page.getByRole("dialog", { name: "Ana Souza" });
  await expect(dialog).toBeVisible();
  return { sent, dialog, lists };
}

test("confirma, registra a chegada e finaliza o atendimento em sequência", async ({
  page,
}) => {
  const { sent, dialog } = await agenda(page, seed("14:00", "14:30"), {
    confirmar: (row) => ({ ...row, confirmedAtUtc: moment }),
    chegou: (row) => ({ ...row, arrivedAtUtc: moment }),
    concluir: (row) => ({ ...row, status: "Concluido" }),
  });
  await expect(dialog.getByText("Agendado", { exact: true })).toBeVisible();
  await expect(
    dialog.getByRole("button", { name: "Finalizar atendimento" }),
  ).toHaveCount(0);

  await dialog.getByRole("button", { name: "Marcar confirmado" }).click();
  await expect(
    page.getByRole("status").filter({ hasText: "Marcado como confirmado." }),
  ).toBeVisible();
  await expect(dialog.getByText("Confirmado", { exact: true })).toBeVisible();
  await expect(
    dialog.getByRole("button", { name: "Marcar confirmado" }),
  ).toHaveCount(0);

  await dialog.getByRole("button", { name: "Cliente chegou" }).click();
  await expect(
    page.getByRole("status").filter({ hasText: "Ana em atendimento." }),
  ).toBeVisible();
  await expect(
    dialog.getByText("Em atendimento", { exact: true }),
  ).toBeVisible();

  await dialog.getByRole("button", { name: "Finalizar atendimento" }).click();
  await expect(
    page.getByRole("status").filter({
      hasText: 'Atendimento finalizado. Aparece em "A receber" no Financeiro.',
    }),
  ).toBeVisible();
  await expect(dialog.getByText("Finalizado", { exact: true })).toBeVisible();
  await expect(
    dialog.getByRole("button", { name: "Registrar pagamento" }),
  ).toBeVisible();

  const base = "/api/v2/particular/agendamentos/b1";
  expect(sent).toEqual([
    { method: "PUT", path: `${base}/confirmar`, body: null },
    { method: "PUT", path: `${base}/chegou`, body: null },
    { method: "PUT", path: `${base}/concluir`, body: null },
  ]);
});

test("marca não compareceu num atendimento que já começou", async ({
  page,
}) => {
  const { sent, dialog } = await agenda(page, seed("10:00", "10:30"), {
    "nao-compareceu": (row) => ({ ...row, status: "NaoCompareceu" }),
  });
  await expect(dialog.getByRole("button", { name: "Remarcar" })).toHaveCount(0);

  await dialog.getByRole("button", { name: "Não compareceu" }).click();
  await expect(
    page
      .getByRole("status")
      .filter({ hasText: "Marcado como não compareceu." }),
  ).toBeVisible();
  await expect(
    dialog.getByText("Não compareceu", { exact: true }).first(),
  ).toBeVisible();
  await expect(
    dialog.getByRole("button", { name: "Agendar de novo" }),
  ).toBeVisible();
  await expect(
    dialog.getByRole("button", { name: "Não compareceu" }),
  ).toHaveCount(0);
  expect(sent).toEqual([
    {
      method: "PUT",
      path: "/api/v2/particular/agendamentos/b1/nao-compareceu",
      body: null,
    },
  ]);
});

test("cancela só depois da confirmação e remove o atendimento da agenda", async ({
  page,
}) => {
  const { sent, dialog, lists } = await agenda(page, seed("15:00", "15:30"), {
    cancelar: (row) => ({ ...row, status: "Cancelado" }),
  });

  await dialog.getByRole("button", { name: "Cancelar agendamento" }).click();
  await expect(
    dialog.getByText(
      "Cancelar o atendimento de Ana libera o horário. O cliente não é avisado automaticamente.",
    ),
  ).toBeVisible();
  expect(sent).toHaveLength(0);

  await dialog.getByRole("button", { name: "Confirmar cancelamento" }).click();
  await expect(page.getByRole("dialog")).toHaveCount(0);
  await expect(
    page.getByRole("status").filter({ hasText: "Agendamento cancelado." }),
  ).toBeVisible();
  await expect.poll(() => lists.afterPut).toBeGreaterThan(0);
  await expect(
    page.getByRole("button", { name: /^12:00.*até 18:00.*Horário livre/ }),
  ).toBeVisible();
  await expect(
    page.getByRole("button", { name: /15:00, Ana Souza/ }),
  ).toHaveCount(0);
  expect(sent).toEqual([
    {
      method: "PUT",
      path: "/api/v2/particular/agendamentos/b1/cancelar",
      body: null,
    },
  ]);
});
