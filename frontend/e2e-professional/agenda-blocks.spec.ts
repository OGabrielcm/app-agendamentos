import { test, expect, type Page, type Route } from "@playwright/test";
import { mockApi, respond } from "./mockApi";

const now = new Date();
const noon = new Date(
  Date.UTC(now.getUTCFullYear(), now.getUTCMonth(), now.getUTCDate(), 12),
);
const day = new Date(
  Date.UTC(now.getUTCFullYear(), now.getUTCMonth(), now.getUTCDate() + 1),
)
  .toISOString()
  .slice(0, 10);

type Block = {
  id: string;
  date: string;
  startTime: string;
  endTime: string;
  reason: string;
};

const ana = {
  id: "b1",
  customerId: "c1",
  customerName: "Ana Souza",
  serviceId: "s1",
  serviceName: "Corte",
  durationMinutes: 30,
  price: 50,
  date: day,
  startTime: "14:00:00",
  endTime: "14:30:00",
  status: "Agendado",
  note: null,
  confirmedAtUtc: null,
  arrivedAtUtc: null,
};

const lunch: Block = {
  id: "k1",
  date: day,
  startTime: "12:00:00",
  endTime: "13:00:00",
  reason: "Almoço",
};

type Sent = { method: string; path: string; body: unknown };

async function agenda(
  page: Page,
  handlers: {
    create?: (route: Route, blocks: Block[]) => Promise<unknown>;
    remove?: (route: Route, blocks: Block[]) => Promise<unknown>;
  } = {},
) {
  const sent: Sent[] = [];
  const blocks: Block[] = [{ ...lunch }];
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
    if (path === "/api/v2/particular/agendamentos" && method === "GET") {
      const from = url.searchParams.get("from") ?? "";
      const to = url.searchParams.get("to") ?? "";
      return respond(route, ana.date >= from && ana.date <= to ? [ana] : []);
    }
    if (path === "/api/v2/particular/bloqueios" && method === "GET") {
      const from = url.searchParams.get("from") ?? "";
      const to = url.searchParams.get("to") ?? "";
      return respond(
        route,
        blocks.filter((item) => item.date >= from && item.date <= to),
      );
    }
    if (path === "/api/v2/particular/bloqueios" && method === "POST") {
      sent.push({ method, path, body: route.request().postDataJSON() });
      return handlers.create?.(route, blocks);
    }
    if (
      path.startsWith("/api/v2/particular/bloqueios/") &&
      method === "DELETE"
    ) {
      sent.push({ method, path, body: route.request().postData() });
      return handlers.remove?.(route, blocks);
    }
    return undefined;
  });
  await page.goto("/#/agenda");
  await expect(page.getByRole("heading", { name: "Agenda" })).toBeVisible();
  await page.getByRole("button", { name: "Próximo" }).first().click();
  await expect(page.getByText("Lista do dia")).toBeVisible();
  return { sent, blocks };
}

test("bloqueia um horário e mostra o bloqueio na agenda", async ({ page }) => {
  const state = await agenda(page, {
    create: async (route, blocks) => {
      const created = {
        id: "k2",
        date: day,
        startTime: "15:00:00",
        endTime: "16:30:00",
        reason: "Curso",
      };
      blocks.push(created);
      return respond(route, created, 201);
    },
  });

  await page.getByRole("button", { name: "Bloquear horário" }).click();
  const dialog = page.getByRole("dialog", { name: "Bloquear horário" });
  await expect(dialog.getByLabel("Dia")).toHaveValue(day);
  await expect(dialog.getByLabel("Início")).toHaveValue("12:00");
  await expect(dialog.getByLabel("Fim")).toHaveValue("13:00");
  await expect(dialog.getByRole("textbox", { name: "Motivo" })).toHaveValue(
    "Almoço",
  );

  await dialog.getByLabel("Início").selectOption("15:00");
  await dialog.getByLabel("Fim").selectOption("16:30");
  await dialog.getByRole("button", { name: "Curso", exact: true }).click();
  await expect(dialog.getByRole("textbox", { name: "Motivo" })).toHaveValue(
    "Curso",
  );
  await dialog.getByRole("button", { name: "Bloquear", exact: true }).click();

  await expect(page.getByRole("dialog")).toHaveCount(0);
  expect(state.sent).toEqual([
    {
      method: "POST",
      path: "/api/v2/particular/bloqueios",
      body: {
        date: day,
        startTime: "15:00",
        endTime: "16:30",
        reason: "Curso",
      },
    },
  ]);
  await expect(
    page.getByRole("status").filter({
      hasText: /^Horário bloqueado: .*, 15:00–16:30\.$/,
    }),
  ).toBeVisible();
  await expect(
    page.locator(".ag-list").getByRole("button", { name: /Curso/ }),
  ).toContainText("Horário bloqueado");
  await expect(
    page.locator(".agenda-week-block").filter({ hasText: "Curso" }),
  ).toBeVisible();
});

test("envia o motivo digitado sem espaços nas pontas", async ({ page }) => {
  const state = await agenda(page, {
    create: (route) =>
      respond(
        route,
        {
          id: "k3",
          date: day,
          startTime: "09:00:00",
          endTime: "10:00:00",
          reason: "Consulta médica",
        },
        201,
      ),
  });

  await page.getByRole("button", { name: "Bloquear horário" }).click();
  const dialog = page.getByRole("dialog", { name: "Bloquear horário" });
  await dialog.getByLabel("Início").selectOption("09:00");
  await dialog.getByLabel("Fim").selectOption("10:00");
  await dialog
    .getByRole("textbox", { name: "Motivo" })
    .fill("  Consulta médica  ");
  await dialog.getByRole("button", { name: "Bloquear", exact: true }).click();

  await expect(page.getByRole("dialog")).toHaveCount(0);
  expect(state.sent).toHaveLength(1);
  expect(state.sent[0].body).toEqual({
    date: day,
    startTime: "09:00",
    endTime: "10:00",
    reason: "Consulta médica",
  });
});

test("recusa na tela o bloqueio sobre um atendimento e não envia", async ({
  page,
}) => {
  const state = await agenda(page);

  await page.getByRole("button", { name: "Bloquear horário" }).click();
  const dialog = page.getByRole("dialog", { name: "Bloquear horário" });
  await dialog.getByLabel("Início").selectOption("13:45");
  await dialog.getByLabel("Fim").selectOption("14:15");

  await expect(
    dialog.getByText(
      "Há atendimentos nesse intervalo: Ana Souza às 14:00. Remarque antes de bloquear.",
    ),
  ).toBeVisible();
  await expect(
    dialog.getByRole("button", { name: "Bloquear", exact: true }),
  ).toBeDisabled();

  await dialog.getByLabel("Início").selectOption("14:30");
  await dialog.getByLabel("Fim").selectOption("15:00");
  await expect(dialog.getByRole("alert")).toHaveCount(0);
  await expect(dialog.getByRole("status")).toHaveCount(0);
  await expect(
    dialog.getByRole("button", { name: "Bloquear", exact: true }),
  ).toBeEnabled();
  expect(state.sent).toHaveLength(0);
});

test("recusa na tela o bloqueio sobre outro bloqueio e a ordem invertida", async ({
  page,
}) => {
  const state = await agenda(page);

  await page.getByRole("button", { name: "Bloquear horário" }).click();
  const dialog = page.getByRole("dialog", { name: "Bloquear horário" });
  await dialog.getByLabel("Início").selectOption("12:30");
  await dialog.getByLabel("Fim").selectOption("13:30");
  await expect(
    dialog.getByText("Já existe um bloqueio nesse intervalo."),
  ).toBeVisible();
  await expect(
    dialog.getByRole("button", { name: "Bloquear", exact: true }),
  ).toBeDisabled();

  await dialog.getByLabel("Início").selectOption("16:00");
  await dialog.getByLabel("Fim").selectOption("15:00");
  await expect(
    dialog.getByText("O fim precisa ser depois do início."),
  ).toBeVisible();
  expect(state.sent).toHaveLength(0);
});

test("mostra a recusa do servidor ao bloquear sem fechar o painel", async ({
  page,
}) => {
  const state = await agenda(page, {
    create: (route) =>
      respond(
        route,
        {
          codigo: "CONFLITO_HORARIO",
          mensagem: "Já existe um atendimento ou bloqueio nesse horário.",
        },
        409,
      ),
  });

  await page.getByRole("button", { name: "Bloquear horário" }).click();
  const dialog = page.getByRole("dialog", { name: "Bloquear horário" });
  await dialog.getByLabel("Início").selectOption("16:00");
  await dialog.getByLabel("Fim").selectOption("17:00");
  await dialog.getByRole("button", { name: "Folga" }).click();
  await dialog.getByRole("button", { name: "Bloquear", exact: true }).click();

  await expect(
    dialog
      .getByRole("alert")
      .getByText("Já existe um atendimento ou bloqueio nesse horário."),
  ).toBeVisible();
  expect(state.sent).toEqual([
    {
      method: "POST",
      path: "/api/v2/particular/bloqueios",
      body: {
        date: day,
        startTime: "16:00",
        endTime: "17:00",
        reason: "Folga",
      },
    },
  ]);
  await expect(dialog).toBeVisible();
  await expect(dialog.getByLabel("Início")).toHaveValue("16:00");
  await expect(dialog.getByRole("textbox", { name: "Motivo" })).toHaveValue(
    "Folga",
  );
  await expect(
    dialog.getByRole("button", { name: "Bloquear", exact: true }),
  ).toBeEnabled();
});

test("remove um bloqueio e libera o horário na agenda", async ({ page }) => {
  const state = await agenda(page, {
    remove: async (route, blocks) => {
      blocks.splice(0, blocks.length);
      return respond(route, null, 204);
    },
  });

  await page
    .locator(".ag-list")
    .getByRole("button", { name: /Almoço/ })
    .click();
  const dialog = page.getByRole("dialog", { name: "Almoço" });
  await expect(dialog.getByText("12:00–13:00")).toBeVisible();
  await dialog.getByRole("button", { name: "Remover bloqueio" }).click();

  await expect(page.getByRole("dialog")).toHaveCount(0);
  expect(state.sent).toEqual([
    {
      method: "DELETE",
      path: "/api/v2/particular/bloqueios/k1",
      body: null,
    },
  ]);
  await expect(
    page.getByRole("status").filter({ hasText: "Bloqueio removido." }),
  ).toBeVisible();
  await expect(
    page.locator(".ag-list").getByRole("button", { name: /Almoço/ }),
  ).toHaveCount(0);
  await expect(page.locator(".agenda-week-block")).toHaveCount(0);
});

test("mostra a recusa do servidor ao remover e mantém o bloqueio", async ({
  page,
}) => {
  const state = await agenda(page, {
    remove: (route) =>
      respond(
        route,
        {
          codigo: "BLOQUEIO_NAO_ENCONTRADO",
          mensagem: "Esse bloqueio não existe mais.",
        },
        404,
      ),
  });

  await page
    .locator(".ag-list")
    .getByRole("button", { name: /Almoço/ })
    .click();
  const dialog = page.getByRole("dialog", { name: "Almoço" });
  await dialog.getByRole("button", { name: "Remover bloqueio" }).click();

  await expect(
    dialog.getByRole("alert").getByText("Esse bloqueio não existe mais."),
  ).toBeVisible();
  await expect(
    dialog.getByRole("button", { name: "Remover bloqueio" }),
  ).toBeEnabled();
  expect(state.sent).toHaveLength(1);
  expect(state.sent[0].path).toBe("/api/v2/particular/bloqueios/k1");
  await expect(
    page.getByRole("status").filter({ hasText: "Bloqueio removido." }),
  ).toHaveCount(0);
});
