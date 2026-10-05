import { expect, test, type Page, type Route } from "@playwright/test";

const basePath = "/api/v2/particular/clientes";
const ids = ["861", "862", "863", "864", "865"].map(
  (id) => `00000000-0000-0000-0000-000000000${id}`,
);
const customers = [
  {
    id: ids[0],
    name: "Ana sintética da prévia",
    email: "ana@example.test",
    mobile: "85999990001",
    active: true,
  },
  {
    id: ids[1],
    name: "Bia sintética da prévia",
    email: "bia@example.test",
    mobile: "85999990001",
    active: false,
  },
];
const review = {
  id: ids[2],
  status: "Pending",
  createdAtUtc: "2026-10-05T12:30:00Z",
  decidedAtUtc: null,
  emailMatches: false,
  mobileMatches: true,
  firstCustomer: customers[0],
  secondCustomer: customers[1],
  fingerprint: "A".repeat(64),
};
const otherReview = {
  ...review,
  id: ids[4],
  firstCustomer: { ...customers[0], name: "Outro par sintético" },
};
type Source = "First" | "Second";
type Input = {
  fingerprint: string;
  survivorCustomerId: string;
  fields: { name: Source; email: Source; mobile: Source; active: Source };
};
type Record = { method: string; path: string; body: unknown };
type Handlers = {
  preview?: (route: Route, input: Input) => Promise<void>;
  list?: (route: Route) => Promise<void>;
};
function respond(route: Route, body: unknown, status = 200) {
  return route.fulfill({
    status,
    contentType: "application/json",
    body: JSON.stringify(body),
  });
}
function preview(input: Input) {
  const customer = (source: Source) =>
    source === "First" ? customers[0] : customers[1];
  return {
    contractVersion: "0.1",
    reviewId: review.id,
    survivorCustomerId: input.survivorCustomerId,
    sourceCustomerId: customers.find(
      (item) => item.id !== input.survivorCustomerId,
    )!.id,
    result: {
      id: input.survivorCustomerId,
      name: customer(input.fields.name).name,
      email: customer(input.fields.email).email,
      mobile: customer(input.fields.mobile).mobile,
      active: customer(input.fields.active).active,
    },
    differingFields: ["name", "email", "active"],
    associations: customers.map((item, index) => ({
      customerId: item.id,
      bookings: index + 1,
      proposals: index,
      links: index + 1,
      notifications: 3,
      failedNotifications: 1,
      inboxEntries: 2,
      reviews: 1,
    })),
    conflicts: [
      {
        code: "ACTIVE_BOOKINGS_OVERLAP",
        count: 1,
        message: "Há atendimentos ativos sobrepostos entre os cadastros.",
      },
    ],
    fingerprint: "B".repeat(64),
  };
}
const panel = (page: Page) =>
  page.getByRole("region", {
    name: "Revisão de clientes semelhantes",
    exact: true,
  });
const choices = (page: Page) =>
  panel(page).getByRole("group", {
    name: "Escolhas para prévia de unificação",
  });
const result = (page: Page) =>
  panel(page).getByRole("region", {
    name: "Resultado da prévia de unificação",
  });
const query = (page: Page) =>
  choices(page).getByRole("button", {
    name: "Consultar prévia de unificação",
    exact: true,
  });
function gate() {
  let resolve!: () => void;
  const promise = new Promise<void>((done) => {
    resolve = done;
  });
  return { promise, resolve };
}
async function app(page: Page, handlers: Handlers = {}) {
  const requests: Record[] = [];
  await page.route("**/api/**", async (route) => {
    const request = route.request();
    const path = new URL(request.url()).pathname;
    const method = request.method();
    const body = request.postData() ? request.postDataJSON() : null;
    requests.push({ method, path, body });
    if (path === "/api/auth/session")
      return respond(route, {
        accessToken: "synthetic-merge-preview-session",
        expiresAt: new Date(Date.now() + 3600000).toISOString(),
        usuario: { id: ids[3], nome: "Conta sintética" },
      });
    if (path === "/api/auth/logout") return route.fulfill({ status: 204 });
    if (path === "/api/v2/empresas")
      return respond(route, [
        {
          id: ids[3],
          nome: "Empresa sintética profissional",
          assinaturaAtiva: true,
          pilotoAtivo: false,
          operacaoHabilitada: true,
          modoCatalogo: "Centralizado",
          podeGerirClientes: false,
        },
      ]);
    if (path.endsWith("/previa-unificacao")) {
      expect(method).toBe("POST");
      return handlers.preview
        ? handlers.preview(route, body as Input)
        : respond(route, preview(body as Input));
    }
    if (path.endsWith("/clientes/revisoes")) {
      expect(method).toBe("GET");
      return handlers.list
        ? handlers.list(route)
        : respond(route, { items: [review, otherReview], nextCursor: null });
    }
    expect(method).toBe("GET");
    if (path.endsWith("/clientes")) return respond(route, customers);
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
  await expect(
    page.getByRole("heading", { name: "Atuação", exact: true }),
  ).toBeVisible();
  return {
    previews: () =>
      requests.filter((item) => item.path.endsWith("/previa-unificacao")),
    writes: () =>
      requests.filter(
        (item) =>
          item.method !== "GET" &&
          !item.path.startsWith("/api/auth/") &&
          !item.path.endsWith("/previa-unificacao"),
      ),
  };
}
async function open(page: Page) {
  await panel(page)
    .getByRole("button", { name: "Consultar revisões", exact: true })
    .click();
  await panel(page)
    .getByRole("listitem")
    .first()
    .getByRole("button", { name: "Prévia de unificação", exact: true })
    .click();
  await expect(choices(page)).toBeVisible();
}
async function choose(page: Page) {
  await choices(page).getByLabel("Cadastro sobrevivente").selectOption(ids[1]);
  for (const [field, source] of [
    ["Nome", "First"],
    ["E-mail", "Second"],
    ["Celular", "First"],
    ["Situação do cadastro", "Second"],
  ])
    await choices(page).getByLabel(`Origem de ${field}`).selectOption(source);
}

for (const width of [1440, 390]) {
  test(`escolhas explícitas, associações e conflitos sem escrita em ${width}px`, async ({
    page,
  }) => {
    await page.setViewportSize({ width, height: 1000 });
    const audit = await app(page);
    await open(page);
    for (const select of await choices(page).getByRole("combobox").all())
      await expect(select).toHaveValue("");
    await expect(query(page)).toBeDisabled();
    await choices(page)
      .getByLabel("Cadastro sobrevivente")
      .selectOption(ids[1]);
    await expect(query(page)).toBeDisabled();
    expect(audit.previews()).toHaveLength(0);
    await choose(page);
    await query(page).click();
    await expect(result(page)).toContainText("Cadastro resultante proposto");
    await expect(result(page)).toContainText("bia@example.test");
    await expect(result(page)).toContainText("Inativo");
    await expect(result(page)).toContainText(
      "Campos divergentes: Nome, E-mail, Situação do cadastro",
    );
    await expect(result(page)).toContainText(
      "atendimentos 1; propostas 0; links 1; avisos 3; avisos falhos 1; entradas na caixa local 2; revisões 1",
    );
    await expect(result(page)).toContainText("atendimentos ativos sobrepostos");
    await expect(result(page)).toContainText("Quantidade: 1");
    await expect(result(page)).toContainText("Nenhum dado foi alterado");
    await expect(
      panel(page).getByRole("button", { name: /Confirmar.*unificação/ }),
    ).toHaveCount(0);
    expect(audit.previews()).toEqual([
      {
        method: "POST",
        path: `${basePath}/revisoes/${review.id}/previa-unificacao`,
        body: {
          fingerprint: review.fingerprint,
          survivorCustomerId: ids[1],
          fields: {
            name: "First",
            email: "Second",
            mobile: "First",
            active: "Second",
          },
        },
      },
    ]);
    await choices(page).getByLabel("Origem de Nome").selectOption("Second");
    await expect(result(page)).toHaveCount(0);
    await query(page).click();
    await expect(result(page)).toBeVisible();
    await choices(page)
      .getByLabel("Cadastro sobrevivente")
      .selectOption(ids[0]);
    await expect(result(page)).toHaveCount(0);
    expect(audit.writes()).toEqual([]);
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    ).toBe(true);
  });
}

test("e-mail longo válido preservado na prévia sem overflow em 390px", async ({
  page,
}) => {
  await page.setViewportSize({ width: 390, height: 1000 });
  const email = `${"a".repeat(64)}@example.test`;
  const audit = await app(page, {
    list: (route) =>
      respond(route, {
        items: [{ ...review, secondCustomer: { ...customers[1], email } }],
        nextCursor: null,
      }),
    preview: (route, input) => {
      const response = preview(input);
      return respond(route, {
        ...response,
        result: { ...response.result, email },
      });
    },
  });
  await open(page);
  await choose(page);
  await query(page).click();
  await expect(result(page).getByText(email, { exact: true })).toHaveText(
    email,
  );
  expect(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= innerWidth,
    ),
  ).toBe(true);
  expect(audit.previews()).toHaveLength(1);
  expect(audit.writes()).toEqual([]);
});

for (const leave of [
  "campo",
  "sobrevivente",
  "par",
  "contexto",
  "estado",
  "logout",
  "voltar",
  "reconsulta",
] as const) {
  test(`resposta tardia da prévia descartada após ${leave}`, async ({
    page,
  }) => {
    const started = gate();
    const release = gate();
    const done = gate();
    const audit = await app(page, {
      preview: async (route, input) => {
        started.resolve();
        await release.promise;
        try {
          const response = preview(input);
          await respond(route, {
            ...response,
            result: { ...response.result, name: "Nome tardio proibido" },
          }).catch(() => {});
        } finally {
          done.resolve();
        }
      },
    });
    await open(page);
    await choose(page);
    await query(page).click();
    await started.promise;
    try {
      await expect(
        choices(page).getByRole("button", {
          name: "Consultando prévia…",
          exact: true,
        }),
      ).toBeDisabled();
      if (leave === "campo")
        await choices(page).getByLabel("Origem de Nome").selectOption("Second");
      else if (leave === "sobrevivente")
        await choices(page)
          .getByLabel("Cadastro sobrevivente")
          .selectOption(ids[0]);
      else if (leave === "par")
        await panel(page)
          .getByRole("listitem")
          .nth(1)
          .getByRole("button", { name: "Prévia de unificação", exact: true })
          .click();
      else if (leave === "contexto")
        await page
          .getByRole("combobox", { name: "Atuação", exact: true })
          .selectOption(ids[3]);
      else if (leave === "estado")
        await panel(page)
          .getByLabel("Estado das revisões")
          .selectOption("Different");
      else if (leave === "logout")
        await page.getByRole("button", { name: "Sair", exact: true }).click();
      else if (leave === "voltar")
        await choices(page)
          .getByRole("button", { name: "Voltar às revisões", exact: true })
          .click();
      else
        await panel(page)
          .getByRole("button", { name: "Atualizar revisões", exact: true })
          .click();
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
    await expect(page.getByText("Nome tardio proibido")).toHaveCount(0);
    expect(audit.previews()).toHaveLength(1);
    expect(audit.writes()).toEqual([]);
    if (leave === "par")
      for (const select of await choices(page).getByRole("combobox").all())
        await expect(select).toHaveValue("");
  });
}

for (const status of [404, 409]) {
  test(`${status} limpa par e exige reconsulta com fingerprint atualizado`, async ({
    page,
  }) => {
    let reads = 0;
    let calls = 0;
    const audit = await app(page, {
      list: (route) =>
        respond(route, {
          items: [
            { ...review, fingerprint: (++reads === 1 ? "A" : "C").repeat(64) },
          ],
          nextCursor: null,
        }),
      preview: (route, input) =>
        ++calls === 1
          ? respond(
              route,
              { mensagem: "Revisão indisponível ou alterada." },
              status,
            )
          : respond(route, preview(input)),
    });
    await open(page);
    await choose(page);
    await query(page).click();
    await expect(panel(page).getByRole("alert")).toContainText(
      "Consulte as revisões novamente",
    );
    await expect(choices(page)).toHaveCount(0);
    await expect(panel(page).getByRole("listitem")).toHaveCount(0);
    expect(audit.previews()).toHaveLength(1);
    await open(page);
    await choose(page);
    await query(page).click();
    await expect(result(page)).toBeVisible();
    expect(
      audit.previews().map((item) => (item.body as Input).fingerprint),
    ).toEqual(["A".repeat(64), "C".repeat(64)]);
    expect(audit.writes()).toEqual([]);
  });
}

for (const failure of ["400", "500", "rede", "JSON inválido"] as const) {
  test(`falha de leitura ${failure} permite reconsultar prévia sem decisão incerta`, async ({
    page,
  }) => {
    let calls = 0;
    const audit = await app(page, {
      preview: (route, input) => {
        if (++calls > 1) return respond(route, preview(input));
        if (failure === "rede") return route.abort("failed");
        if (failure === "JSON inválido")
          return route.fulfill({
            status: 200,
            contentType: "application/json",
            body: "invalid-json",
          });
        return respond(
          route,
          { mensagem: "Prévia indisponível." },
          Number(failure),
        );
      },
    });
    await open(page);
    await choose(page);
    await query(page).click();
    await expect(choices(page).getByRole("alert")).toBeVisible();
    await expect(result(page)).toHaveCount(0);
    await expect(query(page)).toBeEnabled();
    await expect(panel(page).getByLabel("Estado das revisões")).toBeEnabled();
    await query(page).click();
    await expect(result(page)).toBeVisible();
    expect(audit.previews()).toHaveLength(2);
    expect(audit.writes()).toEqual([]);
  });
}

test("profissional sem ClientesGerir não vê controle nem consulta prévia", async ({
  page,
}) => {
  const audit = await app(page);
  await page
    .getByRole("combobox", { name: "Atuação", exact: true })
    .selectOption(ids[3]);
  await expect(panel(page)).toHaveCount(0);
  expect(audit.previews()).toEqual([]);
  expect(audit.writes()).toEqual([]);
});
