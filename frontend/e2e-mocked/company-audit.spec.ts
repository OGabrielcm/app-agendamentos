import { test, expect, type Page, type Route } from "@playwright/test";

const companies = ["961", "962", "963", "964"].map((suffix, index) => ({
  id: `00000000-0000-0000-0000-000000000${suffix}`,
  nome: `Empresa sintética auditoria ${index + 1}`,
  acesso:
    index < 2 ? "Proprietario" : index === 2 ? "Profissional" : "Atendente",
  limiteEspacos: 5,
  assinaturaAtiva: false,
  pilotoAtivo: false,
  operacaoHabilitada: false,
  modoCatalogo: "Centralizado",
  podeGerirEspacos: false,
  podeGerirCatalogo: false,
  podeGerirAgenda: true,
  vinculoProfissional: index === 2,
}));
const events = ["971", "972", "973"].map((suffix, index) => ({
  id: `00000000-0000-0000-0000-000000000${suffix}`,
  autorId: index === 1 ? null : "00000000-0000-0000-0000-000000000960",
  autor: index === 1 ? "Procedimento do sistema" : "Dono sintético auditoria",
  acao:
    index === 1 ? "AgendamentoEmpresa.Cancelado" : "ClienteContextual.Criado",
  motivo: `Motivo sintético do evento ${index + 1}`,
  recursoId: `00000000-0000-0000-0000-00000000098${index}`,
  ocorridoEm: `2030-10-01T1${3 - index}:45:00Z`,
}));
function response(
  companyId: string,
  items = [events[0]],
  nextCursor: string | null = "cursor-sintetico+primeira/pagina=",
) {
  return {
    companyId,
    companyName: companies.find((company) => company.id === companyId)!.nome,
    timeZoneId: "Etc/UTC",
    queriedAtUtc: "2030-10-01T14:00:00Z",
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
        accessToken: "synthetic-audit-session",
        expiresAt: new Date(Date.now() + 3600000).toISOString(),
        usuario: {
          id: "00000000-0000-0000-0000-000000000960",
          nome: "Dono sintético auditoria",
          gerenciaContas: false,
        },
      });
    if (path === "/api/v2/empresas") return respond(route, companies);
    const company = companies.find(
      (item) => path === `/api/v2/empresas/${item.id}/direitos`,
    );
    if (company)
      return respond(route, {
        context: "Company",
        state: "Inactive",
        evaluatedAtUtc: "2030-10-01T14:00:00Z",
        paidCycle: null,
        monthlyBookingLimit: null,
        spaceLimit: company.limiteEspacos,
        canCreateBookings: false,
        canCreateInvitations: company.acesso === "Proprietario",
        canCreateFinancialEntries: false,
        canReadFinancialHistory: company.acesso === "Proprietario",
        canExportFinancialData: company.acesso === "Proprietario",
        canGeneratePaidFinancialReport: false,
        debtState: "Unknown",
        pendingReasons: ["PAYMENT_INTEGRATION_PENDING", "DEBT_STATUS_UNKNOWN"],
        benefitFromCompanyId: null,
      });
    if (path === "/api/v2/fuso-horario")
      return respond(route, { timeZoneId: "Etc/UTC" });
    if (path.endsWith("/auditoria")) return query(route);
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
  await expect(
    page.getByText("Empresa sem operação habilitada", { exact: true }),
  ).toBeVisible();
  await expect(
    page.getByRole("heading", { name: "Auditoria da empresa", exact: true }),
  ).toBeVisible();
}
const panel = (page: Page) =>
  page
    .getByRole("heading", { name: "Auditoria da empresa", exact: true })
    .locator("..");

for (const width of [1440, 390]) {
  test(`consulta explícita, paginação completa e atualização readonly em ${width}px`, async ({
    page,
  }) => {
    await page.setViewportSize({ width, height: 1000 });
    const cursors: (string | null)[] = [];
    await app(page, async (route) => {
      expect(route.request().method()).toBe("GET");
      const url = new URL(route.request().url());
      expect(url.pathname).toBe(
        `/api/v2/empresas/${companies[0].id}/auditoria`,
      );
      expect(url.searchParams.get("limit")).toBe("50");
      const cursor = url.searchParams.get("cursor");
      cursors.push(cursor);
      if (cursor) {
        expect(cursor).toBe("cursor-sintetico+primeira/pagina=");
        await respond(route, response(companies[0].id, [events[1]], null));
      } else {
        await respond(
          route,
          response(companies[0].id, [
            cursors.length === 1 ? events[0] : events[2],
          ]),
        );
      }
    });
    expect(cursors).toEqual([]);
    await panel(page)
      .getByRole("button", { name: "Consultar auditoria", exact: true })
      .click();
    await expect(panel(page)).toContainText(events[0].motivo);
    await expect(panel(page)).toContainText(events[0].autor);
    await expect(panel(page)).toContainText("Etc/UTC");
    await expect(
      panel(page).getByText(
        "Todos os registros disponíveis foram consultados.",
      ),
    ).toHaveCount(0);
    await panel(page)
      .getByRole("button", { name: "Mostrar mais", exact: true })
      .click();
    await expect(panel(page)).toContainText(events[0].motivo);
    await expect(panel(page)).toContainText(events[1].motivo);
    await expect(panel(page)).toContainText("Procedimento do sistema");
    await expect(
      panel(page).getByText(
        "Todos os registros disponíveis foram consultados.",
      ),
    ).toBeVisible();
    await expect(
      panel(page).getByRole("button", { name: "Mostrar mais", exact: true }),
    ).toHaveCount(0);
    await page.screenshot({
      path: `../work/evidence/morning-audit-${width}.png`,
      fullPage: true,
      animations: "disabled",
    });
    await panel(page)
      .getByRole("button", { name: "Atualizar auditoria", exact: true })
      .click();
    await expect(panel(page)).toContainText(events[2].motivo);
    await expect(panel(page).getByText(events[0].motivo)).toHaveCount(0);
    await expect(panel(page).getByText(events[1].motivo)).toHaveCount(0);
    expect(cursors).toEqual([null, "cursor-sintetico+primeira/pagina=", null]);
    await expect(
      panel(page).getByRole("button", { name: /Editar|Excluir/ }),
    ).toHaveCount(0);
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    ).toBe(true);
  });
}

test("ação sem etiqueta e sem motivo permanece identificável na auditoria", async ({
  page,
}) => {
  const action = "Permissao.Concedida.AgendaGerir";
  await app(page, async (route) =>
    respond(route, {
      ...response(companies[0].id, [], null),
      items: [{ ...events[0], acao: action, motivo: null }],
    }),
  );
  await panel(page)
    .getByRole("button", { name: "Consultar auditoria", exact: true })
    .click();
  await expect(
    panel(page).getByRole("heading", { name: action, exact: true }),
  ).toBeVisible();
  await expect(
    panel(page).getByText("Alteração registrada", { exact: true }),
  ).toHaveCount(0);
});

test("falha inicial permite tentar novamente e consultar lista vazia", async ({
  page,
}) => {
  let calls = 0;
  await app(page, async (route) => {
    calls++;
    if (calls === 1)
      await respond(
        route,
        { codigo: "FALHA", mensagem: "Falha sintética na consulta." },
        503,
      );
    else await respond(route, response(companies[0].id, [], null));
  });
  await panel(page)
    .getByRole("button", { name: "Consultar auditoria", exact: true })
    .click();
  await expect(panel(page).getByRole("alert")).toContainText(
    "Falha sintética na consulta.",
  );
  await panel(page)
    .getByRole("button", { name: "Tentar novamente", exact: true })
    .click();
  await expect(
    panel(page).getByText("Nenhuma alteração registrada nesta empresa."),
  ).toBeVisible();
  await expect(panel(page).getByRole("alert")).toHaveCount(0);
  await expect(
    panel(page).getByRole("button", { name: "Mostrar mais", exact: true }),
  ).toHaveCount(0);
  expect(calls).toBe(2);
});

test("falha ao carregar mais preserva registros e repete o mesmo cursor", async ({
  page,
}) => {
  let calls = 0;
  const cursors: (string | null)[] = [];
  await app(page, async (route) => {
    calls++;
    cursors.push(new URL(route.request().url()).searchParams.get("cursor"));
    if (calls === 1) await respond(route, response(companies[0].id));
    else if (calls === 2)
      await respond(
        route,
        { codigo: "FALHA", mensagem: "Falha sintética na próxima página." },
        503,
      );
    else await respond(route, response(companies[0].id, [events[1]], null));
  });
  await panel(page)
    .getByRole("button", { name: "Consultar auditoria", exact: true })
    .click();
  await expect(panel(page)).toContainText(events[0].motivo);
  await panel(page)
    .getByRole("button", { name: "Mostrar mais", exact: true })
    .click();
  await expect(panel(page).getByRole("alert")).toContainText(
    "Falha sintética na próxima página.",
  );
  await expect(panel(page)).toContainText(events[0].motivo);
  await expect(
    panel(page).getByText("Todos os registros disponíveis foram consultados."),
  ).toHaveCount(0);
  await panel(page)
    .getByRole("button", { name: "Tentar novamente", exact: true })
    .click();
  await expect(panel(page)).toContainText(events[0].motivo);
  await expect(panel(page)).toContainText(events[1].motivo);
  await expect(panel(page).getByRole("alert")).toHaveCount(0);
  expect(cursors).toEqual([
    null,
    "cursor-sintetico+primeira/pagina=",
    "cursor-sintetico+primeira/pagina=",
  ]);
});

test("resposta atrasada da empresa anterior não reaparece na empresa atual", async ({
  page,
}) => {
  let release!: () => void;
  const gate = new Promise<void>((resolve) => {
    release = resolve;
  });
  let reached!: () => void;
  const ready = new Promise<void>((resolve) => {
    reached = resolve;
  });
  await app(page, async (route) => {
    const id = new URL(route.request().url()).pathname.split("/")[4];
    if (id === companies[0].id) {
      reached();
      await gate;
      await respond(route, response(id)).catch(() => {});
    } else await respond(route, response(id, [events[2]], null));
  });
  await panel(page)
    .getByRole("button", { name: "Consultar auditoria", exact: true })
    .click();
  await ready;
  await page
    .getByRole("combobox", { name: "Empresa", exact: true })
    .selectOption(companies[1].id);
  release();
  await panel(page)
    .getByRole("button", { name: "Consultar auditoria", exact: true })
    .click();
  await expect(panel(page)).toContainText(events[2].motivo);
  await expect(panel(page)).toContainText(companies[1].nome);
  await expect(panel(page).getByText(events[0].motivo)).toHaveCount(0);
  await expect(panel(page).getByText(companies[0].nome)).toHaveCount(0);
});

for (const member of companies.slice(2)) {
  test(`${member.acesso} com gestão de agenda não recebe painel de auditoria`, async ({
    page,
  }) => {
    let reads = 0;
    await app(page, async (route) => {
      reads++;
      await respond(route, response(companies[0].id));
    });
    await page
      .getByRole("combobox", { name: "Empresa", exact: true })
      .selectOption(member.id);
    await expect(
      page.getByRole("heading", { name: "Auditoria da empresa", exact: true }),
    ).toHaveCount(0);
    await expect(
      page.getByRole("button", { name: "Consultar auditoria", exact: true }),
    ).toHaveCount(0);
    expect(reads).toBe(0);
  });
}
