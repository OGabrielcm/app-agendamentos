import { test, expect, type Page, type Route } from "@playwright/test";

const user = { id: "00000000-0000-0000-0000-000000000a01", nome: "Titular QA" };
const otherUser = {
  id: "00000000-0000-0000-0000-000000000a02",
  nome: "Outra conta QA",
};
const root = "00000000-0000-0000-0000-000000000a03";
const cursor = "cursor-profissional+primeira/pagina=";
const companies = ["a11", "a12", "a13", "a14"].map((suffix, index) => ({
  id: `00000000-0000-0000-0000-000000000${suffix}`,
  nome: `Empresa profissional QA ${index + 1}`,
  acesso:
    index < 2 ? "Profissional" : index === 2 ? "Atendente" : "Proprietario",
  vinculoProfissional: index < 2,
  limiteEspacos: 5,
  assinaturaAtiva: false,
  pilotoAtivo: false,
  operacaoHabilitada: false,
  modoCatalogo: "Centralizado",
  podeGerirEspacos: false,
  podeGerirCatalogo: false,
  podeGerirAgenda: true,
}));
const entries = ["a21", "a22", "a23"].map((suffix, index) => ({
  id: `00000000-0000-0000-0000-000000000${suffix}`,
  acao: index === 1 ? "ConviteEmpresa.Accepted" : "AgendamentoEmpresa.Criado",
  recursoTipo: index === 1 ? "convite" : "atendimento",
  recursoId: `${index + 1}0000000-0000-0000-0000-000000000a31`,
  pessoaAfetadaId: user.id,
  agreementInvitationId: root,
  ocorridoEm: `2030-10-07T1${3 - index}:45:00Z`,
  categoriaAutor: index === 1 ? "titular" : "outra pessoa",
}));

function result(
  companyId = companies[0].id,
  items = [entries[0]],
  nextCursor: string | null = cursor,
) {
  return {
    scope: "professional-operational-partial",
    empresaId: companyId,
    agreementInvitationId: root,
    timeZoneId: "Etc/UTC",
    queriedAtUtc: "2030-10-07T14:00:00Z",
    coverage: {
      included: [
        "convites_e_alteracoes_do_acordo_atual",
        "criacao_de_atendimentos_com_snapshot_da_raiz_atual",
      ],
      excluded: ["propostas_transferencias_e_transicoes"],
    },
    items,
    nextCursor,
  };
}

function respond(route: Route, body: unknown, status = 200) {
  return route.fulfill({
    status,
    contentType: "application/json",
    headers: { "Cache-Control": "no-store", Pragma: "no-cache" },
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

async function app(page: Page, query: (route: Route) => Promise<void>) {
  await page.route("**/api/**", async (route) => {
    const path = new URL(route.request().url()).pathname;
    const session = (account: typeof user) => ({
      accessToken: `professional-session-${account.id}`,
      expiresAt: new Date(Date.now() + 3600000).toISOString(),
      usuario: { ...account, gerenciaContas: false },
    });
    if (path === "/api/auth/session") return respond(route, session(user));
    if (path === "/api/auth/login") return respond(route, session(otherUser));
    if (path === "/api/auth/logout") return route.fulfill({ status: 204 });
    if (path === "/api/v2/empresas") return respond(route, companies);
    if (path === "/api/v2/fuso-horario")
      return respond(route, { timeZoneId: "Etc/UTC" });
    if (path.endsWith("/auditoria-profissional")) return query(route);
    if (path.endsWith("/direitos"))
      return respond(route, {
        context: "Company",
        state: "Inactive",
        evaluatedAtUtc: "2030-10-07T14:00:00Z",
        paidCycle: null,
        monthlyBookingLimit: null,
        spaceLimit: 5,
        canCreateBookings: false,
        canCreateInvitations: false,
        canCreateFinancialEntries: false,
        canReadFinancialHistory: false,
        canExportFinancialData: false,
        canGeneratePaidFinancialReport: false,
        debtState: "Unknown",
        pendingReasons: ["PAYMENT_INTEGRATION_PENDING", "DEBT_STATUS_UNKNOWN"],
        benefitFromCompanyId: null,
      });
    if (path.endsWith("/agenda/configuracao"))
      return respond(route, {
        cancellationNoticeHours: 12,
        allowCustomerOverlap: false,
      });
    return respond(route, []);
  });
  await page.goto("/#/empresas");
  await page
    .getByRole("combobox", { name: "Empresa", exact: true })
    .selectOption(companies[0].id);
  await expect(panel(page)).toBeVisible();
}

const panel = (page: Page) =>
  page.getByRole("region", { name: "Auditoria profissional", exact: true });

for (const width of [1440, 390]) {
  test(`consulta profissional explícita parcial, paginação e atualização readonly em ${width}px`, async ({
    page,
  }, testInfo) => {
    await page.setViewportSize({ width, height: 1000 });
    const cursors: (string | null)[] = [];
    await app(page, async (route) => {
      expect(route.request().method()).toBe("GET");
      const url = new URL(route.request().url());
      expect(url.pathname).toBe(
        `/api/v2/empresas/${companies[0].id}/auditoria-profissional`,
      );
      expect(url.searchParams.get("limit")).toBe("50");
      cursors.push(url.searchParams.get("cursor"));
      await respond(
        route,
        cursors.at(-1)
          ? result(companies[0].id, [entries[1]], null)
          : result(companies[0].id, [
              cursors.length === 1 ? entries[0] : entries[2],
            ]),
      );
    });
    expect(cursors).toEqual([]);
    await expect(panel(page)).toContainText("Cobertura parcial");
    await expect(panel(page)).toContainText(
      "Uma lista vazia não indica ausência de operações históricas",
    );
    await panel(page)
      .getByRole("button", { name: "Consultar auditoria profissional" })
      .click();
    await expect(panel(page).locator("article")).toHaveCount(1);
    await expect(panel(page)).toContainText("Outra pessoa");
    await expect(panel(page)).toContainText("Etc/UTC");
    await panel(page).getByRole("button", { name: "Mostrar mais" }).click();
    await expect(panel(page).locator("article")).toHaveCount(2);
    await expect(panel(page)).toContainText("Você");
    await expect(panel(page)).toContainText(
      "Todos os registros disponíveis nesta cobertura foram consultados.",
    );
    await expect(
      panel(page).getByRole("button", { name: "Mostrar mais" }),
    ).toHaveCount(0);
    await panel(page)
      .getByRole("button", { name: "Atualizar auditoria" })
      .click();
    await expect(panel(page).locator("article")).toHaveCount(1);
    await expect(panel(page)).toContainText(entries[2].recursoId.slice(0, 8));
    await expect(panel(page)).not.toContainText(
      entries[0].recursoId.slice(0, 8),
    );
    expect(cursors).toEqual([null, cursor, null]);
    await expect(
      panel(page).getByRole("button", { name: /Editar|Excluir|Cancelar/ }),
    ).toHaveCount(0);
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    ).toBe(true);
    await page.screenshot({
      path: testInfo.outputPath(`professional-audit-${width}.png`),
      fullPage: true,
      animations: "disabled",
    });
  });
}

test("erro inicial recupera lista vazia sem inferir ausência de histórico", async ({
  page,
}) => {
  let calls = 0;
  await app(page, async (route) => {
    calls += 1;
    await respond(
      route,
      calls === 1
        ? { codigo: "FALHA", mensagem: "Falha sintética profissional." }
        : result(companies[0].id, [], null),
      calls === 1 ? 503 : 200,
    );
  });
  await panel(page)
    .getByRole("button", { name: "Consultar auditoria profissional" })
    .click();
  await expect(panel(page).getByRole("alert")).toContainText(
    "Falha sintética profissional.",
  );
  await panel(page).getByRole("button", { name: "Tentar novamente" }).click();
  await expect(panel(page)).toContainText(
    "Nenhum registro com associação comprovada ao acordo atual.",
  );
  await expect(panel(page).getByRole("alert")).toHaveCount(0);
  expect(calls).toBe(2);
});

test("falha recuperável da próxima página preserva lista e repete cursor", async ({
  page,
}) => {
  const cursors: (string | null)[] = [];
  await app(page, async (route) => {
    cursors.push(new URL(route.request().url()).searchParams.get("cursor"));
    await respond(
      route,
      cursors.length === 2
        ? { codigo: "FALHA", mensagem: "Página temporariamente indisponível." }
        : result(
            companies[0].id,
            [cursors.length === 1 ? entries[0] : entries[1]],
            cursors.length === 1 ? cursor : null,
          ),
      cursors.length === 2 ? 503 : 200,
    );
  });
  await panel(page)
    .getByRole("button", { name: "Consultar auditoria profissional" })
    .click();
  await expect(panel(page).locator("article")).toHaveCount(1);
  await panel(page).getByRole("button", { name: "Mostrar mais" }).click();
  await expect(panel(page).getByRole("alert")).toContainText(
    "Página temporariamente indisponível.",
  );
  await expect(panel(page).locator("article")).toHaveCount(1);
  await panel(page).getByRole("button", { name: "Tentar novamente" }).click();
  await expect(panel(page).locator("article")).toHaveCount(2);
  expect(cursors).toEqual([null, cursor, cursor]);
});

test("400 de cursor anterior à reentrada retira o acordo antigo e repete sem cursor", async ({
  page,
}) => {
  const cursors: (string | null)[] = [];
  const nextRoot = "00000000-0000-0000-0000-000000000a04";
  await app(page, async (route) => {
    cursors.push(new URL(route.request().url()).searchParams.get("cursor"));
    if (cursors.length === 2)
      await respond(
        route,
        {
          codigo: "DADOS_INVALIDOS",
          mensagem: "Dados inválidos. Confira os campos informados.",
        },
        400,
      );
    else if (cursors.length === 1) await respond(route, result());
    else
      await respond(route, {
        ...result(companies[0].id, [], null),
        agreementInvitationId: nextRoot,
        items: [{ ...entries[2], agreementInvitationId: nextRoot }],
      });
  });
  await panel(page)
    .getByRole("button", { name: "Consultar auditoria profissional" })
    .click();
  await expect(panel(page)).toContainText(entries[0].recursoId.slice(0, 8));
  await panel(page).getByRole("button", { name: "Mostrar mais" }).click();
  await expect(panel(page).getByRole("alert")).toContainText(
    "Dados inválidos. Confira os campos informados.",
  );
  await expect(panel(page).locator("article")).toHaveCount(0);
  await expect(panel(page)).not.toContainText(entries[0].recursoId.slice(0, 8));
  await expect(
    panel(page).getByRole("button", { name: "Mostrar mais" }),
  ).toHaveCount(0);
  await panel(page).getByRole("button", { name: "Tentar novamente" }).click();
  await expect(panel(page).locator("article")).toHaveCount(1);
  await expect(panel(page)).toContainText(entries[2].recursoId.slice(0, 8));
  await expect(panel(page)).not.toContainText(entries[0].recursoId.slice(0, 8));
  expect(cursors).toEqual([null, cursor, null]);
});

for (const status of [403, 404, 409]) {
  test(`${status} na próxima página retira registros e permite consulta nova`, async ({
    page,
  }) => {
    const cursors: (string | null)[] = [];
    await app(page, async (route) => {
      cursors.push(new URL(route.request().url()).searchParams.get("cursor"));
      await respond(
        route,
        cursors.length === 2
          ? { codigo: "SEM_ACESSO", mensagem: "Acesso atual não confirmado." }
          : result(
              companies[0].id,
              cursors.length === 1 ? [entries[0]] : [],
              cursors.length === 1 ? cursor : null,
            ),
        cursors.length === 2 ? status : 200,
      );
    });
    await panel(page)
      .getByRole("button", { name: "Consultar auditoria profissional" })
      .click();
    await expect(panel(page).locator("article")).toHaveCount(1);
    await panel(page).getByRole("button", { name: "Mostrar mais" }).click();
    await expect(panel(page).getByRole("alert")).toContainText(
      "Acesso atual não confirmado.",
    );
    await expect(panel(page).locator("article")).toHaveCount(0);
    await expect(
      panel(page).getByRole("button", { name: "Mostrar mais" }),
    ).toHaveCount(0);
    await panel(page).getByRole("button", { name: "Tentar novamente" }).click();
    await expect(panel(page)).toContainText(
      "Nenhum registro com associação comprovada ao acordo atual.",
    );
    expect(cursors).toEqual([null, cursor, null]);
  });
}

for (const invalid of ["empresa", "pessoa", "acordo"] as const) {
  test(`resposta com ${invalid} incompatível não exibe registros`, async ({
    page,
  }) => {
    let calls = 0;
    await app(page, async (route) => {
      calls += 1;
      const body = result();
      if (calls === 2) {
        if (invalid === "empresa") body.empresaId = companies[1].id;
        else if (invalid === "pessoa")
          body.items = [{ ...entries[1], pessoaAfetadaId: otherUser.id }];
        else {
          body.agreementInvitationId = companies[1].id;
          body.items = [
            { ...entries[1], agreementInvitationId: companies[1].id },
          ];
        }
      }
      await respond(route, body);
    });
    await panel(page)
      .getByRole("button", { name: "Consultar auditoria profissional" })
      .click();
    await expect(panel(page).locator("article")).toHaveCount(1);
    await panel(page).getByRole("button", { name: "Mostrar mais" }).click();
    await expect(panel(page).getByRole("alert")).toBeVisible();
    await expect(panel(page).locator("article")).toHaveCount(0);
    await expect(
      panel(page).getByRole("button", {
        name: "Consultar auditoria profissional",
      }),
    ).toBeVisible();
  });
}

test("resposta atrasada não cruza empresa nem volta após trocar para atendente", async ({
  page,
}) => {
  const started = gate();
  const release = gate();
  const completed = gate();
  await app(page, async (route) => {
    const companyId = new URL(route.request().url()).pathname.split("/")[4];
    if (companyId === companies[0].id) {
      started.resolve();
      await release.promise;
      await respond(route, result(companyId)).catch(() => {});
      completed.resolve();
    } else await respond(route, result(companyId, [entries[2]], null));
  });
  await panel(page)
    .getByRole("button", { name: "Consultar auditoria profissional" })
    .click();
  await started.promise;
  await page
    .getByRole("combobox", { name: "Empresa", exact: true })
    .selectOption(companies[1].id);
  await panel(page)
    .getByRole("button", { name: "Consultar auditoria profissional" })
    .click();
  await expect(panel(page)).toContainText(entries[2].recursoId.slice(0, 8));
  release.resolve();
  await completed.promise;
  await expect(panel(page)).not.toContainText(entries[0].recursoId.slice(0, 8));
  await page
    .getByRole("combobox", { name: "Empresa", exact: true })
    .selectOption(companies[2].id);
  await expect(panel(page)).toHaveCount(0);
  await page
    .getByRole("combobox", { name: "Empresa", exact: true })
    .selectOption(companies[1].id);
  await expect(panel(page).locator("article")).toHaveCount(0);
});

test("resposta da sessão anterior não reaparece depois de sair e entrar em outra conta", async ({
  page,
}) => {
  const started = gate();
  const release = gate();
  const completed = gate();
  let calls = 0;
  await app(page, async (route) => {
    calls += 1;
    if (calls === 1) {
      started.resolve();
      await release.promise;
      await respond(route, result()).catch(() => {});
      completed.resolve();
    } else
      await respond(
        route,
        result(
          companies[0].id,
          [{ ...entries[2], pessoaAfetadaId: otherUser.id }],
          null,
        ),
      );
  });
  await panel(page)
    .getByRole("button", { name: "Consultar auditoria profissional" })
    .click();
  await started.promise;
  await page.getByRole("button", { name: "Sair", exact: true }).click();
  await page
    .getByLabel("E-mail", { exact: true })
    .fill("outra-conta@example.test");
  await page.getByLabel("Senha", { exact: true }).fill("Senha!Sintetica1");
  await page
    .getByRole("button", { name: "Entrar na agenda", exact: true })
    .click();
  await page
    .getByRole("combobox", { name: "Empresa", exact: true })
    .selectOption(companies[0].id);
  release.resolve();
  await completed.promise;
  await expect(panel(page).locator("article")).toHaveCount(0);
  await panel(page)
    .getByRole("button", { name: "Consultar auditoria profissional" })
    .click();
  await expect(panel(page)).toContainText(entries[2].recursoId.slice(0, 8));
  await expect(panel(page)).not.toContainText(entries[0].recursoId.slice(0, 8));
});

for (const company of companies.slice(2)) {
  test(`${company.acesso} sem vínculo profissional não recebe auditoria profissional apesar da gestão de agenda`, async ({
    page,
  }) => {
    let calls = 0;
    await app(page, async (route) => {
      calls += 1;
      await respond(route, result());
    });
    await page
      .getByRole("combobox", { name: "Empresa", exact: true })
      .selectOption(company.id);
    await expect(panel(page)).toHaveCount(0);
    expect(calls).toBe(0);
  });
}

test("atualização em andamento mantém a lista anterior até a resposta", async ({
  page,
}) => {
  const release = gate();
  const refreshing = gate();
  let calls = 0;
  await app(page, async (route) => {
    calls += 1;
    if (calls === 1)
      await respond(route, result(companies[0].id, [entries[0]], null));
    else {
      refreshing.resolve();
      await release.promise;
      await respond(route, result(companies[0].id, [entries[2]], null));
    }
  });
  await panel(page)
    .getByRole("button", { name: "Consultar auditoria profissional" })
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
  await expect(panel(page)).toContainText(entries[2].recursoId.slice(0, 8));
  await expect(panel(page)).not.toContainText(entries[0].recursoId.slice(0, 8));
});

test("503 ao atualizar retira a lista anterior e repete a consulta inicial", async ({
  page,
}) => {
  const cursors: (string | null)[] = [];
  await app(page, async (route) => {
    cursors.push(new URL(route.request().url()).searchParams.get("cursor"));
    await respond(
      route,
      cursors.length === 2
        ? {
            codigo: "FALHA",
            mensagem: "Auditoria temporariamente indisponível.",
          }
        : result(
            companies[0].id,
            [cursors.length === 1 ? entries[0] : entries[2]],
            null,
          ),
      cursors.length === 2 ? 503 : 200,
    );
  });
  await panel(page)
    .getByRole("button", { name: "Consultar auditoria profissional" })
    .click();
  await expect(panel(page).locator("article")).toHaveCount(1);
  await panel(page)
    .getByRole("button", { name: "Atualizar auditoria" })
    .click();
  await expect(panel(page).getByRole("alert")).toContainText(
    "Auditoria temporariamente indisponível.",
  );
  await expect(panel(page).locator("article")).toHaveCount(0);
  await expect(panel(page)).not.toContainText(entries[0].recursoId.slice(0, 8));
  await expect(
    panel(page).getByRole("button", {
      name: "Consultar auditoria profissional",
    }),
  ).toBeVisible();
  await panel(page).getByRole("button", { name: "Tentar novamente" }).click();
  await expect(panel(page)).toContainText(entries[2].recursoId.slice(0, 8));
  await expect(panel(page)).not.toContainText(entries[0].recursoId.slice(0, 8));
  await expect(panel(page).getByRole("alert")).toHaveCount(0);
  expect(cursors).toEqual([null, null, null]);
});

for (const failure of ["403", "resposta incompatível"] as const) {
  test(`${failure} ao atualizar retira a lista anterior`, async ({ page }) => {
    let calls = 0;
    await app(page, async (route) => {
      calls += 1;
      if (calls === 1)
        await respond(route, result(companies[0].id, [entries[0]], null));
      else if (failure === "403")
        await respond(
          route,
          { codigo: "SEM_ACESSO", mensagem: "Acesso atual não confirmado." },
          403,
        );
      else await respond(route, result(companies[1].id, [entries[1]], null));
    });
    await panel(page)
      .getByRole("button", { name: "Consultar auditoria profissional" })
      .click();
    await expect(panel(page).locator("article")).toHaveCount(1);
    await panel(page)
      .getByRole("button", { name: "Atualizar auditoria" })
      .click();
    await expect(panel(page).getByRole("alert")).toBeVisible();
    await expect(panel(page).locator("article")).toHaveCount(0);
    await expect(
      panel(page).getByRole("button", {
        name: "Consultar auditoria profissional",
      }),
    ).toBeVisible();
    expect(calls).toBe(2);
  });
}
