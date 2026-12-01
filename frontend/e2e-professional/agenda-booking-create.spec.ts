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

type Seed = {
  id: string;
  customerId: string;
  customerName: string;
  start: string;
  end: string;
};

const booking = (item: Seed) => ({
  id: item.id,
  customerId: item.customerId,
  customerName: item.customerName,
  serviceId: "s1",
  serviceName: "Corte",
  durationMinutes: 30,
  price: 50,
  date: day,
  startTime: `${item.start}:00`,
  endTime: `${item.end}:00`,
  status: "Agendado",
  note: null as string | null,
  confirmedAtUtc: null,
  arrivedAtUtc: null,
});

const bruno = booking({
  id: "b2",
  customerId: "c2",
  customerName: "Bruno Lima",
  start: "10:00",
  end: "10:30",
});

async function agenda(
  page: Page,
  options: {
    create?: (
      route: Route,
      stored: ReturnType<typeof booking>[],
    ) => Promise<unknown>;
  } = {},
) {
  const sent: { method: string; path: string; body: unknown }[] = [];
  const stored = [bruno];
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
        { id: "c1", name: "Ana Souza", mobile: "", active: true },
        { id: "c2", name: "Bruno Lima", mobile: "", active: true },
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
      return respond(
        route,
        stored.filter((item) => item.date >= from && item.date <= to),
      );
    }
    if (path === "/api/v2/particular/agendamentos" && method === "POST") {
      sent.push({ method, path, body: route.request().postDataJSON() });
      return options.create?.(route, stored);
    }
    return undefined;
  });
  await page.goto("/#/agenda");
  await expect(page.getByRole("heading", { name: "Agenda" })).toBeVisible();
  await page.getByRole("button", { name: "Próximo" }).first().click();
  await expect(page.getByText("Lista do dia")).toBeVisible();
  return { sent, stored };
}

test("agenda a partir de um horário livre e mostra o atendimento na agenda", async ({
  page,
}) => {
  const state = await agenda(page, {
    create: async (route, stored) => {
      const created = booking({
        id: "b9",
        customerId: "c1",
        customerName: "Ana Souza",
        start: "08:00",
        end: "08:30",
      });
      stored.push({ ...created, note: "Trazer referência" });
      return respond(route, created, 201);
    },
  });

  await page.getByRole("button", { name: /^08:00.*Horário livre/ }).click();
  const dialog = page.getByRole("dialog", { name: "Novo agendamento" });
  await expect(dialog.getByLabel("Dia")).toHaveValue(day);
  await expect(dialog.getByLabel("Horário")).toHaveValue("08:00");

  await dialog.getByLabel("Cliente").selectOption("c1");
  await dialog.getByLabel("Serviço").selectOption("s1");
  await expect(dialog.getByText(/Livre: .*08:00–08:30/)).toBeVisible();
  await dialog.getByLabel(/Observação/).fill("  Trazer referência  ");
  await dialog.getByRole("button", { name: "Agendar", exact: true }).click();

  await expect(page.getByRole("dialog")).toHaveCount(0);
  expect(state.sent).toEqual([
    {
      method: "POST",
      path: "/api/v2/particular/agendamentos",
      body: {
        customerId: "c1",
        serviceId: "s1",
        date: day,
        startTime: "08:00",
        note: "Trazer referência",
      },
    },
  ]);
  await expect(
    page
      .getByRole("status")
      .filter({ hasText: /^Agendado: Ana Souza, .* às 08:00\.$/ }),
  ).toBeVisible();
  await expect(
    page.getByRole("button", { name: "08:00, Ana Souza, Corte, Agendado" }),
  ).toBeVisible();
});

test("envia o agendamento sem observação quando o campo fica vazio", async ({
  page,
}) => {
  const state = await agenda(page, {
    create: (route) =>
      respond(
        route,
        booking({
          id: "b9",
          customerId: "c1",
          customerName: "Ana Souza",
          start: "15:00",
          end: "15:30",
        }),
        201,
      ),
  });

  await page.getByRole("button", { name: "Novo agendamento" }).click();
  const dialog = page.getByRole("dialog", { name: "Novo agendamento" });
  await dialog.getByLabel("Cliente").selectOption("c1");
  await dialog.getByLabel("Serviço").selectOption("s1");
  await dialog.getByLabel("Dia").fill(day);
  await dialog.getByLabel("Horário").selectOption("15:00");
  await dialog.getByLabel(/Observação/).fill("   ");
  await dialog.getByRole("button", { name: "Agendar", exact: true }).click();

  await expect(page.getByRole("dialog")).toHaveCount(0);
  expect(state.sent).toHaveLength(1);
  expect(state.sent[0].body).toEqual({
    customerId: "c1",
    serviceId: "s1",
    date: day,
    startTime: "15:00",
  });
});

test("pede os campos obrigatórios sem chamar o servidor", async ({ page }) => {
  const state = await agenda(page);

  await page.getByRole("button", { name: "Novo agendamento" }).click();
  const dialog = page.getByRole("dialog", { name: "Novo agendamento" });
  await dialog.getByLabel("Cliente").selectOption("c1");
  await dialog.getByRole("button", { name: "Agendar", exact: true }).click();

  await expect(
    dialog.getByText("Escolha o cliente, o serviço, o dia e o horário."),
  ).toBeVisible();
  expect(state.sent).toHaveLength(0);
});

test("bloqueia na tela um horário já ocupado e não envia", async ({ page }) => {
  const state = await agenda(page);

  await page.getByRole("button", { name: "Novo agendamento" }).click();
  const dialog = page.getByRole("dialog", { name: "Novo agendamento" });
  await dialog.getByLabel("Cliente").selectOption("c1");
  await dialog.getByLabel("Serviço").selectOption("s1");
  await dialog.getByLabel("Dia").fill(day);
  await dialog.getByLabel("Horário").selectOption("10:00");

  await expect(
    dialog.getByText("Conflita com Bruno Lima às 10:00."),
  ).toBeVisible();
  await expect(
    dialog.getByRole("button", { name: "Agendar", exact: true }),
  ).toBeDisabled();
  expect(state.sent).toHaveLength(0);
});

test("mostra a recusa de conflito do servidor sem fechar o painel", async ({
  page,
}) => {
  const state = await agenda(page, {
    create: (route) =>
      respond(
        route,
        {
          codigo: "CONFLITO_HORARIO",
          mensagem: "Esse horário acabou de ser ocupado por outro atendimento.",
        },
        409,
      ),
  });

  await page.getByRole("button", { name: "Novo agendamento" }).click();
  const dialog = page.getByRole("dialog", { name: "Novo agendamento" });
  await dialog.getByLabel("Cliente").selectOption("c1");
  await dialog.getByLabel("Serviço").selectOption("s1");
  await dialog.getByLabel("Dia").fill(day);
  await dialog.getByLabel("Horário").selectOption("16:00");
  await dialog.getByLabel(/Observação/).fill("Primeira vez");
  await dialog.getByRole("button", { name: "Agendar", exact: true }).click();

  await expect(
    dialog
      .getByRole("alert")
      .getByText("Esse horário acabou de ser ocupado por outro atendimento."),
  ).toBeVisible();
  expect(state.sent).toEqual([
    {
      method: "POST",
      path: "/api/v2/particular/agendamentos",
      body: {
        customerId: "c1",
        serviceId: "s1",
        date: day,
        startTime: "16:00",
        note: "Primeira vez",
      },
    },
  ]);
  await expect(dialog).toBeVisible();
  await expect(dialog.getByLabel("Cliente")).toHaveValue("c1");
  await expect(dialog.getByLabel("Horário")).toHaveValue("16:00");
  await expect(dialog.getByLabel(/Observação/)).toHaveValue("Primeira vez");
  await expect(
    dialog.getByRole("button", { name: "Agendar", exact: true }),
  ).toBeEnabled();
  await expect(
    page.getByRole("status").filter({ hasText: /^Agendado:/ }),
  ).toHaveCount(0);
});

test("trata falha do servidor como resultado incerto e mantém o painel", async ({
  page,
}) => {
  const state = await agenda(page, {
    create: (route) =>
      respond(route, { codigo: "ERRO", mensagem: "Falha interna." }, 500),
  });

  await page.getByRole("button", { name: "Novo agendamento" }).click();
  const dialog = page.getByRole("dialog", { name: "Novo agendamento" });
  await dialog.getByLabel("Cliente").selectOption("c2");
  await dialog.getByLabel("Serviço").selectOption("s1");
  await dialog.getByLabel("Dia").fill(day);
  await dialog.getByLabel("Horário").selectOption("12:00");
  await dialog.getByRole("button", { name: "Agendar", exact: true }).click();

  await expect(
    dialog.getByText(
      "Não conseguimos confirmar o resultado. Confira os dados atualizados antes de tentar novamente.",
    ),
  ).toBeVisible();
  expect(state.sent).toHaveLength(1);
  expect(state.sent[0].body).toEqual({
    customerId: "c2",
    serviceId: "s1",
    date: day,
    startTime: "12:00",
  });
  await expect(dialog).toBeVisible();
});
