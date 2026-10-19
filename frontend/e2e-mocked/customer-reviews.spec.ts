import { test, expect, type Page, type Route } from "@playwright/test";
import { writeFileSync } from "node:fs";

const basePath = "/api/v2/particular/clientes";
const endpoint = `${basePath}/revisoes`;
const ids = ["851", "852", "853", "854", "855", "856"].map(
  (id) => `00000000-0000-0000-0000-000000000${id}`,
);
const customers = [
  {
    id: ids[0],
    name: "Ana sintética da revisão",
    email: "contato@example.test",
    mobile: "85999990001",
    active: true,
  },
  {
    id: ids[1],
    name: "Bia sintética da revisão",
    email: "contato@example.test",
    mobile: "85999990001",
    active: false,
  },
];
const companies = [
  {
    id: ids[3],
    nome: "Empresa sintética dona",
    acesso: "Proprietario",
    podeGerirClientes: true,
  },
  {
    id: ids[4],
    nome: "Empresa sintética delegada",
    acesso: "Atendente",
    podeGerirClientes: true,
  },
  {
    id: ids[5],
    nome: "Empresa sintética profissional",
    acesso: "Profissional",
    podeGerirClientes: false,
  },
].map((company) => ({
  ...company,
  assinaturaAtiva: true,
  pilotoAtivo: false,
  operacaoHabilitada: true,
  modoCatalogo: "Centralizado",
}));
const review = {
  id: ids[2],
  status: "Pending",
  createdAtUtc: "2026-10-02T12:30:00Z",
  decidedAtUtc: null as string | null,
  emailMatches: true,
  mobileMatches: true,
  firstCustomer: customers[0],
  secondCustomer: customers[1],
  reviewFingerprint: "A".repeat(64),
  survivorCustomerId: null,
  nameSourceCustomerId: null,
  emailSourceCustomerId: null,
  mobileSourceCustomerId: null,
  activeSourceCustomerId: null,
};
const panel = (page: Page) =>
  page.getByRole("region", {
    name: "Revisão de clientes semelhantes",
    exact: true,
  });
const entries = (page: Page) =>
  panel(page)
    .getByRole("list", { name: "Revisões de clientes" })
    .getByRole("listitem");
function respond(route: Route, body: unknown, status = 200) {
  return route.fulfill({
    status,
    contentType: "application/json",
    body: JSON.stringify(body),
  });
}
function gate() {
  let resolve!: () => void;
  const promise = new Promise<void>((done) => {
    resolve = done;
  });
  return { promise, resolve };
}
type Record = {
  method: string;
  path: string;
  status: string | null;
  cursor: string | null;
  body: unknown;
};
type Handlers = {
  list?: (route: Route, url: URL) => Promise<void>;
  decide?: (route: Route) => Promise<void>;
};
async function app(page: Page, handlers: Handlers = {}) {
  const requests: Record[] = [];
  const errors: string[] = [];
  const assets: { path: string; status?: number; failure?: string }[] = [];
  page.on("pageerror", (error) => errors.push(error.message));
  page.on("response", (response) => {
    const path = new URL(response.url()).pathname;
    if (!path.startsWith("/api/") && response.status() >= 400)
      assets.push({ path, status: response.status() });
  });
  page.on("requestfailed", (request) => {
    const path = new URL(request.url()).pathname;
    if (!path.startsWith("/api/"))
      assets.push({ path, failure: request.failure()?.errorText });
  });
  let decided = false;
  await page.route("**/api/**", async (route) => {
    const request = route.request();
    const url = new URL(request.url());
    const path = url.pathname;
    const method = request.method();
    requests.push({
      method,
      path,
      status: url.searchParams.get("status"),
      cursor: url.searchParams.get("cursor"),
      body: request.postData() ? request.postDataJSON() : null,
    });
    if (path === "/api/auth/session")
      return respond(route, {
        accessToken: "synthetic-reviews-session",
        expiresAt: new Date(Date.now() + 3600000).toISOString(),
        usuario: {
          id: "00000000-0000-0000-0000-000000000857",
          nome: "Conta sintética",
        },
      });
    if (path === "/api/auth/logout") return route.fulfill({ status: 204 });
    if (path === "/api/v2/empresas") return respond(route, companies);
    if (path.endsWith("/clientes/revisoes")) {
      expect(method).toBe("GET");
      if (handlers.list) return handlers.list(route, url);
      const wanted = url.searchParams.get("status");
      return respond(route, {
        items:
          (wanted === "Different") === decided
            ? [
                {
                  ...review,
                  status: decided ? "Different" : "Pending",
                  decidedAtUtc: decided ? "2026-10-02T12:45:00Z" : null,
                },
              ]
            : [],
        nextCursor: null,
      });
    }
    if (path.endsWith("/pessoas-diferentes")) {
      expect(method).toBe("POST");
      if (handlers.decide) return handlers.decide(route);
      decided = true;
      return respond(route, {
        ...review,
        status: "Different",
        decidedAtUtc: "2026-10-02T12:45:00Z",
      });
    }
    expect(method).toBe("GET");
    if (path.endsWith("/clientes")) return respond(route, customers);
    if (path.endsWith("/clientes/acesso")) {
      const company = companies.find((item) => path.includes(item.id));
      return respond(route, {
        canManage: company?.podeGerirClientes ?? true,
        canManageAny: company?.podeGerirClientes ?? true,
        canReviewDuplicates: company?.podeGerirClientes ?? true,
      });
    }
    if (path.endsWith("/servicos/acesso"))
      return respond(route, {
        mode: "Centralizado",
        canCreate: false,
        canManageAny: false,
        canChangeMode: false,
      });
    return respond(route, []);
  });
  await page.goto("/#/atuacao");
  try {
    await expect(
      page.getByRole("heading", { name: "Atuação", exact: true }),
    ).toBeVisible();
  } catch (failure) {
    const diagnosticsPath = test
      .info()
      .outputPath("bootstrap-diagnostics.json");
    writeFileSync(
      diagnosticsPath,
      JSON.stringify({
        errors,
        assets,
        requests: requests.map(({ method, path }) => ({ method, path })),
      }),
    );
    await test.info().attach("bootstrap-diagnostics", {
      contentType: "application/json",
      path: diagnosticsPath,
    });
    throw failure;
  }
  await expect(panel(page)).toBeVisible();
  return {
    requests,
    reviews: () =>
      requests.filter((item) => item.path.includes("/clientes/revisoes")),
    writes: () =>
      requests.filter(
        (item) => item.method === "POST" && !item.path.startsWith("/api/auth/"),
      ),
  };
}
async function consult(page: Page) {
  await panel(page)
    .getByRole("button", { name: "Consultar revisões", exact: true })
    .click();
  await expect(entries(page)).toHaveCount(1);
}
async function select(page: Page) {
  await entries(page)
    .first()
    .getByRole("button", {
      name: "Marcar como pessoas diferentes",
      exact: true,
    })
    .click();
  await expect(
    panel(page).getByRole("group", {
      name: "Confirmação de pessoas diferentes",
    }),
  ).toBeVisible();
}
async function confirm(page: Page) {
  await select(page);
  await panel(page)
    .getByRole("button", { name: "Confirmar pessoas diferentes", exact: true })
    .click();
}
const success =
  "Revisão registrada como pessoas diferentes. Os clientes e seus atendimentos foram preservados.";

for (const width of [1440, 390]) {
  test(`consulta, decisão explícita e histórico preservado em ${width}px`, async ({
    page,
  }) => {
    await page.setViewportSize({ width, height: 1000 });
    const audit = await app(page);
    await expect(panel(page)).toContainText(
      "Contatos coincidentes não confirmam",
    );
    await expect(panel(page)).toContainText(
      "A unificação exige escolhas explícitas",
    );
    expect(audit.reviews()).toEqual([]);
    await consult(page);
    await expect(entries(page)).toContainText(customers[0].name);
    await expect(entries(page)).toContainText(customers[1].name);
    await expect(entries(page)).toContainText("e-mail e celular");
    await expect(entries(page)).toContainText("cadastro inativo");
    await expect(panel(page)).toContainText("Até 50 revisões por página");
    await expect(panel(page)).toContainText("UTC");
    await expect(panel(page)).not.toContainText(customers[0].email);
    await expect(panel(page)).not.toContainText(customers[0].mobile);
    await select(page);
    await expect(panel(page)).toContainText("não apaga nem unifica");
    await panel(page)
      .getByRole("button", { name: "Voltar", exact: true })
      .click();
    expect(audit.writes()).toEqual([]);
    await confirm(page);
    await expect(panel(page).getByRole("status")).toHaveText(success);
    expect(audit.writes()).toEqual([
      {
        method: "POST",
        path: `${endpoint}/${review.id}/pessoas-diferentes`,
        status: null,
        cursor: null,
        body: { fingerprint: review.reviewFingerprint },
      },
    ]);
    await expect(entries(page)).toHaveCount(0);
    await panel(page)
      .getByLabel("Estado das revisões", { exact: true })
      .selectOption("Different");
    await panel(page)
      .getByRole("button", { name: "Consultar revisões", exact: true })
      .click();
    await expect(entries(page)).toHaveCount(1);
    await expect(entries(page)).toContainText("Pessoas diferentes");
    await expect(entries(page)).toContainText("Decisão em");
    await expect(
      panel(page).getByRole("button", {
        name: "Marcar como pessoas diferentes",
      }),
    ).toHaveCount(0);
    await expect(
      page.locator("#visible-context-customers").locator(".."),
    ).toContainText(customers[0].name);
    await expect(
      page.locator("#visible-context-customers").locator(".."),
    ).toContainText(customers[1].name);
    expect(audit.writes()).toHaveLength(1);
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    ).toBe(true);
  });
}

test("cursor é contextual, página de 50 e carregamento seguinte explícito sem escritas", async ({
  page,
}) => {
  const cursor = "synthetic+/=&page2";
  const firstPage = Array.from({ length: 50 }, (_, index) => ({
    ...review,
    id: `synthetic-review-${index}`,
    firstCustomer: { ...customers[0], name: `Cliente sintético ${index}` },
  }));
  const audit = await app(page, {
    list: (route, url) => {
      expect(url.searchParams.get("status")).toBe("Pending");
      return respond(
        route,
        url.searchParams.has("cursor")
          ? {
              items: [{ ...review, id: "synthetic-review-last" }],
              nextCursor: null,
            }
          : { items: firstPage, nextCursor: cursor },
      );
    },
  });
  await panel(page)
    .getByRole("button", { name: "Consultar revisões", exact: true })
    .click();
  await expect(entries(page)).toHaveCount(50);
  expect(audit.reviews()).toHaveLength(1);
  await panel(page)
    .getByRole("button", { name: "Mostrar mais revisões", exact: true })
    .click();
  await expect(entries(page)).toHaveCount(51);
  await expect(panel(page)).toContainText(
    "Todas as revisões disponíveis foram consultadas",
  );
  expect(
    audit
      .reviews()
      .map((item) => ({ status: item.status, cursor: item.cursor })),
  ).toEqual([
    { status: "Pending", cursor: null },
    { status: "Pending", cursor },
  ]);
  expect(audit.writes()).toEqual([]);
});

test("409 descarta decisão antiga e exige leitura nova com fingerprint atual", async ({
  page,
}) => {
  let reads = 0;
  let writes = 0;
  const audit = await app(page, {
    list: (route) =>
      respond(route, {
        items: [
          {
            ...review,
            reviewFingerprint: (++reads === 1 ? "A" : "B").repeat(64),
          },
        ],
        nextCursor: null,
      }),
    decide: (route) =>
      ++writes === 1
        ? respond(
            route,
            {
              codigo: "REVISAO_ALTERADA",
              mensagem: "Os clientes mudaram. Revise novamente.",
            },
            409,
          )
        : respond(route, { ...review, status: "Different" }),
  });
  await consult(page);
  await confirm(page);
  await expect(panel(page).getByRole("alert")).toContainText(
    "Consulte as revisões novamente antes de confirmar",
  );
  await expect(
    panel(page).getByRole("button", { name: "Confirmar pessoas diferentes" }),
  ).toHaveCount(0);
  await expect(entries(page)).toHaveCount(0);
  expect(audit.writes()).toHaveLength(1);
  await consult(page);
  await confirm(page);
  await expect(panel(page).getByRole("status")).toHaveText(success);
  expect(audit.writes().map((item) => item.body)).toEqual([
    { fingerprint: "A".repeat(64) },
    { fingerprint: "B".repeat(64) },
  ]);
});

for (const failure of ["rede", "500", "JSON inválido"] as const) {
  test(`resultado incerto por ${failure} bloqueia repetir até consulta bem-sucedida`, async ({
    page,
  }) => {
    let reads = 0;
    const audit = await app(page, {
      list: (route) =>
        ++reads === 2
          ? respond(route, { mensagem: "Consulta indisponível." }, 500)
          : respond(route, { items: [review], nextCursor: null }),
      decide: (route) =>
        failure === "rede"
          ? route.abort("failed")
          : failure === "500"
            ? respond(route, { mensagem: "Resultado desconhecido." }, 500)
            : route.fulfill({
                status: 200,
                contentType: "application/json",
                body: "invalid-json",
              }),
    });
    await consult(page);
    await confirm(page);
    await expect(panel(page).getByRole("alert")).toContainText(
      "Não conseguimos confirmar o resultado",
    );
    await expect(
      panel(page).getByRole("button", {
        name: "Marcar como pessoas diferentes",
      }),
    ).toBeDisabled();
    await expect(panel(page).getByLabel("Estado das revisões")).toBeDisabled();
    expect(audit.reviews()).toHaveLength(2);
    await panel(page)
      .getByRole("button", {
        name: "Conferir revisões atualizadas",
        exact: true,
      })
      .click();
    await expect(panel(page).getByRole("alert")).toContainText(
      "Consulta indisponível",
    );
    await expect(panel(page).getByLabel("Estado das revisões")).toBeDisabled();
    expect(audit.writes()).toHaveLength(1);
    await panel(page)
      .getByRole("button", {
        name: "Conferir revisões atualizadas",
        exact: true,
      })
      .click();
    await expect(entries(page)).toHaveCount(1);
    await expect(panel(page).getByRole("status")).toContainText(
      "Revisões consultadas novamente",
    );
    await expect(
      panel(page).getByRole("button", {
        name: "Marcar como pessoas diferentes",
      }),
    ).toBeEnabled();
    expect(audit.writes()).toHaveLength(1);
  });
}

test("404 remove snapshot anterior após revogação sem nova decisão", async ({
  page,
}) => {
  let reads = 0;
  const audit = await app(page, {
    list: (route) =>
      ++reads === 1
        ? respond(route, { items: [review], nextCursor: null })
        : respond(route, { mensagem: "Recurso indisponível." }, 404),
  });
  await consult(page);
  await panel(page)
    .getByRole("button", { name: "Atualizar revisões", exact: true })
    .click();
  await expect(panel(page).getByRole("alert")).toContainText(
    "Recurso indisponível",
  );
  await expect(panel(page)).not.toContainText(customers[0].name);
  await expect(
    panel(page).getByRole("button", { name: "Marcar como pessoas diferentes" }),
  ).toHaveCount(0);
  expect(audit.writes()).toEqual([]);
});

test("função profissional não recebe painel nem consulta de revisões", async ({
  page,
}) => {
  const audit = await app(page);
  await page
    .getByRole("combobox", { name: "Atuação", exact: true })
    .selectOption(companies[2].id);
  await expect(panel(page)).toHaveCount(0);
  expect(audit.reviews()).toEqual([]);
  await page
    .getByRole("combobox", { name: "Atuação", exact: true })
    .selectOption(companies[1].id);
  await expect(panel(page)).toBeVisible();
  await consult(page);
  expect(audit.reviews()[0].path).toBe(
    `/api/v2/empresas/${companies[1].id}/clientes/revisoes`,
  );
  expect(audit.writes()).toEqual([]);
});

for (const leave of ["contexto", "estado", "logout"] as const) {
  test(`resposta atrasada de leitura descartada após ${leave}`, async ({
    page,
  }) => {
    const started = gate();
    const release = gate();
    const done = gate();
    const audit = await app(page, {
      list: async (route) => {
        started.resolve();
        await release.promise;
        try {
          await respond(route, {
            items: [
              {
                ...review,
                firstCustomer: {
                  ...customers[0],
                  name: "Nome atrasado proibido",
                },
              },
            ],
            nextCursor: null,
          }).catch(() => {});
        } finally {
          done.resolve();
        }
      },
    });
    await panel(page)
      .getByRole("button", { name: "Consultar revisões", exact: true })
      .click();
    await started.promise;
    try {
      if (leave === "contexto")
        await page
          .getByRole("combobox", { name: "Atuação", exact: true })
          .selectOption(companies[0].id);
      else if (leave === "estado")
        await panel(page)
          .getByLabel("Estado das revisões")
          .selectOption("Different");
      else
        await page.getByRole("button", { name: "Sair", exact: true }).click();
    } finally {
      release.resolve();
    }
    await done.promise;
    await page.evaluate(
      () =>
        new Promise<void>((resolve) =>
          requestAnimationFrame(() => requestAnimationFrame(() => resolve())),
        ),
    );
    await expect(page.getByText("Nome atrasado proibido")).toHaveCount(0);
    expect(audit.writes()).toEqual([]);
  });
}

test("confirmação em andamento não repete e sua resposta não retorna após trocar contexto", async ({
  page,
}) => {
  const started = gate();
  const release = gate();
  const done = gate();
  const audit = await app(page, {
    decide: async (route) => {
      started.resolve();
      await release.promise;
      try {
        await respond(route, { ...review, status: "Different" }).catch(
          () => {},
        );
      } finally {
        done.resolve();
      }
    },
  });
  await consult(page);
  await confirm(page);
  await started.promise;
  try {
    await expect(
      panel(page).getByRole("button", {
        name: "Registrando decisão…",
        exact: true,
      }),
    ).toBeDisabled();
    await expect(panel(page).getByLabel("Estado das revisões")).toBeDisabled();
    await page
      .getByRole("combobox", { name: "Atuação", exact: true })
      .selectOption(companies[0].id);
  } finally {
    release.resolve();
  }
  await done.promise;
  await expect(panel(page).getByRole("status")).toHaveCount(0);
  await expect(
    panel(page).getByRole("button", {
      name: "Consultar revisões",
      exact: true,
    }),
  ).toBeEnabled();
  expect(audit.writes()).toHaveLength(1);
});
