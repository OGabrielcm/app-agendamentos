import { test, expect, type Page } from "@playwright/test";
import { mockApi, respond } from "./mockApi";

const iso = (date: Date) => date.toISOString().slice(0, 10);
const now = new Date();
const day = iso(
  new Date(
    Date.UTC(now.getUTCFullYear(), now.getUTCMonth(), now.getUTCDate() + 1),
  ),
);

type Block = {
  id: string;
  date: string;
  startTime: string;
  endTime: string;
  reason: string;
};

function server(
  page: Page,
  options: { failCreate?: number[]; failDelete?: string[] },
) {
  const blocks: Block[] = [
    {
      id: "k1",
      date: day,
      startTime: "10:00:00",
      endTime: "11:00:00",
      reason: "Almoço",
    },
  ];
  const calls: string[] = [];
  let creates = 0;
  let next = 2;
  const ready = mockApi(page, (route, url) => {
    const method = route.request().method();
    if (url.pathname === "/api/v2/particular/bloqueios" && method === "GET")
      return respond(route, blocks);
    if (url.pathname === "/api/v2/particular/bloqueios" && method === "POST") {
      creates++;
      const body = route.request().postDataJSON();
      calls.push(`POST ${body.startTime}-${body.endTime}`);
      if (options.failCreate?.includes(creates))
        return respond(
          route,
          { codigo: "CONFLITO", mensagem: "Horário indisponível." },
          409,
        );
      const created = {
        id: `k${next++}`,
        date: body.date,
        startTime: `${body.startTime}:00`,
        endTime: `${body.endTime}:00`,
        reason: body.reason,
      };
      blocks.push(created);
      return respond(route, created);
    }
    const remove = /^\/api\/v2\/particular\/bloqueios\/(.+)$/.exec(
      url.pathname,
    );
    if (remove && method === "DELETE") {
      calls.push(`DELETE ${remove[1]}`);
      const index = blocks.findIndex((item) => item.id === remove[1]);
      if (options.failDelete?.includes(`${remove[1]}:${calls.length}`))
        return respond(route, { codigo: "FALHA", mensagem: "Falha" }, 503);
      if (index < 0)
        return respond(
          route,
          { codigo: "NAO_ENCONTRADO", mensagem: "Bloqueio não encontrado." },
          404,
        );
      blocks.splice(index, 1);
      return route.fulfill({ status: 204 });
    }
    return undefined;
  });
  return { ready, calls, blocks };
}

async function editAlmoco(page: Page) {
  await page.goto("/#/agenda");
  await page.getByRole("button", { name: "Próximo" }).first().click();
  await page
    .getByRole("button", { name: /Almoço/ })
    .first()
    .click();
  await page.getByRole("button", { name: "Editar bloqueio" }).click();
}

test("depois de restaurar o bloqueio, um novo salvar edita o bloqueio restaurado", async ({
  page,
}) => {
  const api = server(page, { failCreate: [1] });
  await api.ready;
  await editAlmoco(page);
  await page.getByLabel("Fim").selectOption("11:30");
  await page.getByRole("button", { name: "Salvar" }).click();
  await expect(page.getByRole("alert")).toContainText(
    "O bloqueio anterior foi mantido.",
  );
  await page.getByLabel("Fim").selectOption("11:15");
  await page.getByRole("button", { name: "Salvar" }).click();
  await expect(page.getByText(/Bloqueio alterado/)).toBeVisible();
  expect(api.calls).toEqual([
    "DELETE k1",
    "POST 10:00-11:30",
    "POST 10:00-11:00",
    "DELETE k2",
    "POST 10:00-11:15",
  ]);
  expect(api.blocks.map((item) => item.id)).toEqual(["k3"]);
});

test("depois de mover sem apagar o antigo, um novo salvar apaga o antigo sem duplicar", async ({
  page,
}) => {
  const api = server(page, { failDelete: ["k1:2"] });
  await api.ready;
  await editAlmoco(page);
  await page.getByLabel("Início").selectOption("16:00");
  await page.getByLabel("Fim").selectOption("17:00");
  await page.getByRole("button", { name: "Salvar" }).click();
  await expect(page.getByRole("alert")).toContainText(
    "O novo horário foi bloqueado, mas o bloqueio antigo continua.",
  );
  await page.getByRole("button", { name: "Salvar" }).click();
  await expect(page.getByText(/Bloqueio alterado/)).toBeVisible();
  expect(api.calls).toEqual(["POST 16:00-17:00", "DELETE k1", "DELETE k1"]);
  expect(api.blocks.map((item) => item.id)).toEqual(["k2"]);
});

test("não salva o bloqueio antes de carregar os atendimentos do dia", async ({
  page,
}) => {
  let release = () => {};
  const loaded = new Promise<void>((resolve) => (release = resolve));
  const posts: unknown[] = [];
  await mockApi(page, (route, url) => {
    if (
      url.pathname === "/api/v2/particular/agendamentos" &&
      url.searchParams.get("from") === day
    )
      return loaded.then(() =>
        respond(route, [
          {
            id: "b1",
            customerId: "c1",
            customerName: "Ana Souza",
            serviceId: "s1",
            serviceName: "Corte",
            durationMinutes: 30,
            price: 50,
            date: day,
            startTime: "12:00:00",
            endTime: "12:30:00",
            status: "Agendado",
            note: null,
            confirmedAtUtc: null,
            arrivedAtUtc: null,
          },
        ]),
      );
    if (
      url.pathname === "/api/v2/particular/bloqueios" &&
      route.request().method() === "POST"
    ) {
      posts.push(route.request().postDataJSON());
      return respond(route, { id: "k9", ...route.request().postDataJSON() });
    }
    return undefined;
  });
  await page.goto("/#/agenda?bloquear=1");
  await page.getByRole("dialog").getByLabel("Dia").fill(day);
  await expect(
    page.getByRole("button", { name: "Bloquear", exact: true }),
  ).toBeDisabled();
  expect(posts).toEqual([]);
  release();
  await expect(page.getByText(/Há atendimentos nesse intervalo/)).toBeVisible();
  expect(posts).toEqual([]);
});

test("bloqueio antigo removido pela agenda não trava o novo salvar", async ({
  page,
}) => {
  const api = server(page, { failDelete: ["k1:2"] });
  await api.ready;
  await editAlmoco(page);
  await page.getByLabel("Início").selectOption("16:00");
  await page.getByLabel("Fim").selectOption("17:00");
  await page.getByRole("button", { name: "Salvar" }).click();
  await expect(page.getByRole("alert")).toContainText(
    "o bloqueio antigo continua",
  );
  api.blocks.splice(
    api.blocks.findIndex((item) => item.id === "k1"),
    1,
  );
  await page.getByRole("button", { name: "Salvar" }).click();
  await expect(page.getByText(/Bloqueio alterado/)).toBeVisible();
  expect(api.blocks.map((item) => item.id)).toEqual(["k2"]);
});
