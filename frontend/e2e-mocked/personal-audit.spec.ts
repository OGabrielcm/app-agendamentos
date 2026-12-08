import { test, expect, type Page, type Route } from "@playwright/test";

const endpoint = "/api/v2/particular/auditoria";
const account = {
  id: "00000000-0000-0000-0000-000000000c01",
  nome: "Conta Sintética Auditoria",
};
const cursor = "cursor-particular+primeira/pagina=";
const entries = ["c11", "c12", "c13"].map((suffix, index) => ({
  id: `00000000-0000-0000-0000-000000000${suffix}`,
  autorId: account.id,
  autor: account.nome,
  acao: "Agendamento.Criado",
  recursoTipo: "atendimento",
  recursoId: `${index + 1}0000000-0000-0000-0000-000000000c21`,
  ocorridoEm: `2030-10-07T1${3 - index}:45:00Z`,
}));

function result(items = [entries[0]], nextCursor: string | null = null) {
  return {
    scope: "personal-operational",
    timeZoneId: "Etc/UTC",
    queriedAtUtc: "2030-10-07T14:00:00Z",
    items,
    nextCursor,
  };
}

function respond(route: Route, body: unknown, status = 200) {
  return route.fulfill({
    status,
    contentType: "application/json",
    body: JSON.stringify(body),
  });
}

async function app(page: Page, query: (route: Route) => Promise<void>) {
  await page.route("**/api/**", async (route) => {
    const path = new URL(route.request().url()).pathname;
    if (path === "/api/auth/session")
      return respond(route, {
        accessToken: `synthetic-session-${account.id}`,
        expiresAt: new Date(Date.now() + 3600000).toISOString(),
        usuario: account,
      });
    if (path === endpoint) {
      expect(route.request().method()).toBe("GET");
      return query(route);
    }
    if (path === "/api/acesso/recursos")
      return respond(route, { cadastro: false, recuperacaoSenha: false });
    return respond(route, { codigo: "NAO_PREVISTO", mensagem: path }, 404);
  });
  await page.goto("/#/conta");
  await expect(
    page.getByRole("heading", { name: "Minha conta" }),
  ).toBeVisible();
}

const panel = (page: Page) =>
  page.getByRole("region", { name: "Auditoria particular", exact: true });

const invalid = {
  "fuso inválido": { ...result(), timeZoneId: "Fuso/Inexistente" },
  "data da consulta inválida": { ...result(), queriedAtUtc: "não é data" },
  "data do registro inválida": result([
    { ...entries[0], ocorridoEm: "não é data" },
  ]),
  "registro sem referência": result([{ ...entries[0], recursoId: null }]),
  "registro nulo": result([null as never]),
};

for (const [name, body] of Object.entries(invalid)) {
  test(`resposta com ${name} mostra erro sem apagar a página`, async ({
    page,
  }) => {
    const errors: Error[] = [];
    page.on("pageerror", (error) => errors.push(error));
    let calls = 0;
    await app(page, async (route) => {
      calls += 1;
      await respond(route, calls === 1 ? body : result());
    });
    await panel(page)
      .getByRole("button", { name: "Consultar auditoria" })
      .click();
    await expect(panel(page).getByRole("alert")).toContainText(
      "Não foi possível confirmar o contexto particular.",
    );
    await expect(panel(page).locator("article")).toHaveCount(0);
    await expect(
      page.getByRole("heading", { name: "Minha conta" }),
    ).toBeVisible();
    await panel(page).getByRole("button", { name: "Tentar novamente" }).click();
    await expect(panel(page).locator("article")).toHaveCount(1);
    await expect(panel(page).getByRole("alert")).toHaveCount(0);
    expect(calls).toBe(2);
    expect(errors).toEqual([]);
  });
}

function gate() {
  let resolve!: () => void;
  const promise = new Promise<void>((done) => {
    resolve = done;
  });
  return { promise, resolve };
}

test("atualização em andamento mantém a lista anterior até a resposta", async ({
  page,
}) => {
  const release = gate();
  const refreshing = gate();
  let calls = 0;
  await app(page, async (route) => {
    calls += 1;
    if (calls === 1) await respond(route, result([entries[0]]));
    else {
      refreshing.resolve();
      await release.promise;
      await respond(route, result([entries[1]]));
    }
  });
  await panel(page)
    .getByRole("button", { name: "Consultar auditoria" })
    .click();
  await expect(panel(page).locator("article")).toHaveCount(1);
  await panel(page)
    .getByRole("button", { name: "Atualizar auditoria" })
    .click();
  await refreshing.promise;
  await expect(panel(page).getByRole("status")).toHaveText(
    "Consultando registros…",
  );
  await expect(panel(page).locator("article")).toHaveCount(1);
  await expect(panel(page)).toContainText(entries[0].recursoId.slice(0, 8));
  release.resolve();
  await expect(panel(page).getByRole("status")).toHaveCount(0);
  await expect(panel(page).locator("article")).toHaveCount(1);
  await expect(panel(page)).toContainText(entries[1].recursoId.slice(0, 8));
  await expect(panel(page)).not.toContainText(entries[0].recursoId.slice(0, 8));
});

test("falha ao carregar mais mantém os registros e repete o cursor", async ({
  page,
}) => {
  const cursors: (string | null)[] = [];
  await app(page, async (route) => {
    cursors.push(new URL(route.request().url()).searchParams.get("cursor"));
    if (cursors.length === 1)
      await respond(route, result([entries[0]], cursor));
    else if (cursors.length === 2)
      await respond(
        route,
        {
          codigo: "FALHA",
          mensagem: "Auditoria temporariamente indisponível.",
        },
        503,
      );
    else await respond(route, result([entries[1]], null));
  });
  await panel(page)
    .getByRole("button", { name: "Consultar auditoria" })
    .click();
  await panel(page).getByRole("button", { name: "Mostrar mais" }).click();
  await expect(panel(page).getByRole("alert")).toContainText(
    "Auditoria temporariamente indisponível.",
  );
  await expect(panel(page).locator("article")).toHaveCount(1);
  await panel(page).getByRole("button", { name: "Tentar novamente" }).click();
  await expect(panel(page).locator("article")).toHaveCount(2);
  await expect(panel(page).getByRole("alert")).toHaveCount(0);
  expect(cursors).toEqual([null, cursor, cursor]);
});

const refreshFailures = {
  "409 de dados inconsistentes": {
    status: 409,
    body: {
      codigo: "AUDITORIA_DADOS_INCONSISTENTES",
      mensagem: "Auditoria com dados inconsistentes.",
    },
  },
  "503 temporário": {
    status: 503,
    body: {
      codigo: "FALHA",
      mensagem: "Auditoria temporariamente indisponível.",
    },
  },
};

for (const [name, failure] of Object.entries(refreshFailures)) {
  test(`atualização com ${name} retira os registros e repete a consulta inicial`, async ({
    page,
  }) => {
    const cursors: (string | null)[] = [];
    await app(page, async (route) => {
      cursors.push(new URL(route.request().url()).searchParams.get("cursor"));
      if (cursors.length === 1)
        await respond(route, result([entries[0]], cursor));
      else if (cursors.length === 2)
        await respond(route, result([entries[1]], null));
      else if (cursors.length === 3)
        await respond(route, failure.body, failure.status);
      else await respond(route, result([entries[2]], null));
    });
    await panel(page)
      .getByRole("button", { name: "Consultar auditoria" })
      .click();
    await panel(page).getByRole("button", { name: "Mostrar mais" }).click();
    await expect(panel(page).locator("article")).toHaveCount(2);
    await panel(page)
      .getByRole("button", { name: "Atualizar auditoria" })
      .click();
    await expect(panel(page).getByRole("alert")).toContainText(
      failure.body.mensagem,
    );
    await expect(panel(page).locator("article")).toHaveCount(0);
    await expect(panel(page)).not.toContainText(
      entries[0].recursoId.slice(0, 8),
    );
    await expect(
      panel(page).getByRole("button", { name: "Consultar auditoria" }),
    ).toBeVisible();
    await panel(page).getByRole("button", { name: "Tentar novamente" }).click();
    await expect(panel(page).locator("article")).toHaveCount(1);
    await expect(panel(page)).toContainText(entries[2].recursoId.slice(0, 8));
    await expect(panel(page).getByRole("alert")).toHaveCount(0);
    expect(cursors).toEqual([null, cursor, null, null]);
  });
}
