import { test, expect, type Page, type Route } from "@playwright/test";

const company = {
  id: "00000000-0000-0000-0000-000000000a61",
  nome: "Empresa sintética permissões",
  acesso: "Proprietario",
  limiteEspacos: 5,
  assinaturaAtiva: false,
  pilotoAtivo: false,
  operacaoHabilitada: false,
  modoCatalogo: "Centralizado",
  podeGerirEspacos: true,
  podeGerirCatalogo: true,
  podeGerirAgenda: true,
  vinculoProfissional: false,
};
const active = {
  id: "00000000-0000-0000-0000-000000000a62",
  usuarioId: "00000000-0000-0000-0000-000000000a63",
  nome: "Atendente sintético",
  papel: "Atendente",
  estado: "Ativo",
  funcoes: ["AgendaCompletaLer", "AgendaGerir", "ClientesGerir"],
};
const ended = {
  id: "00000000-0000-0000-0000-000000000a64",
  usuarioId: "00000000-0000-0000-0000-000000000a65",
  nome: "Profissional sintético encerrado",
  papel: "Profissional",
  estado: "Encerrado",
  funcoes: [],
};
const groups = {
  "Agenda e cadastros": [
    "Consultar agenda da equipe",
    "Gerenciar agenda",
    "Gerenciar clientes",
    "Gerenciar espaços",
    "Gerenciar catálogo",
  ],
  Financeiro: [
    "Consultar resultados financeiros da empresa",
    "Confirmar pagamentos no caixa da empresa",
    "Gerenciar despesas da empresa",
    "Exportar relatórios financeiros da empresa",
  ],
};
function respond(route: Route, body: unknown, status = 200) {
  return route.fulfill({
    status,
    contentType: "application/json",
    body: JSON.stringify(body),
  });
}
async function app(
  page: Page,
  grant: (route: Route, path: string) => Promise<void>,
) {
  await page.route("**/api/**", async (route) => {
    const path = new URL(route.request().url()).pathname;
    if (path === "/api/auth/session")
      return respond(route, {
        accessToken: "synthetic-permissions-session",
        expiresAt: new Date(Date.now() + 3600000).toISOString(),
        usuario: {
          id: "00000000-0000-0000-0000-000000000a60",
          nome: "Dono sintético permissões",
          gerenciaContas: false,
        },
      });
    if (path === "/api/v2/empresas") return respond(route, [company]);
    if (path === `/api/v2/empresas/${company.id}/direitos`)
      return respond(route, {
        context: "Company",
        state: "Inactive",
        evaluatedAtUtc: "2030-10-01T14:00:00Z",
        paidCycle: null,
        monthlyBookingLimit: null,
        spaceLimit: company.limiteEspacos,
        canCreateBookings: false,
        canCreateInvitations: true,
        canCreateFinancialEntries: false,
        canReadFinancialHistory: true,
        canExportFinancialData: true,
        canGeneratePaidFinancialReport: false,
        debtState: "Unknown",
        pendingReasons: ["PAYMENT_INTEGRATION_PENDING", "DEBT_STATUS_UNKNOWN"],
        benefitFromCompanyId: null,
      });
    if (path === `/api/v2/empresas/${company.id}/vinculos`)
      return respond(route, [active, ended]);
    if (path.includes("/funcoes/")) return grant(route, path);
    if (path === "/api/v2/fuso-horario")
      return respond(route, { timeZoneId: "Etc/UTC" });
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
    .selectOption(company.id);
  await expect(
    page.getByRole("heading", { name: "Equipe e permissões", exact: true }),
  ).toBeVisible();
}
const member = (page: Page, person: typeof active) =>
  page.getByRole("group", {
    name: `${person.nome} · ${person.papel} · ${person.estado}`,
    exact: true,
  });

for (const width of [1440, 390]) {
  test(`proprietário vê as nove funções agrupadas e altera uma financeira em ${width}px`, async ({
    page,
  }) => {
    await page.setViewportSize({ width, height: 1000 });
    const requests: { method: string; path: string; body: unknown }[] = [];
    let current = [...active.funcoes];
    await app(page, async (route, path) => {
      const body = route.request().postDataJSON();
      requests.push({ method: route.request().method(), path, body });
      const key = path.split("/").at(-1)!;
      current = body.conceder
        ? [...current, key]
        : current.filter((item) => item !== key);
      await respond(route, { ...active, funcoes: current });
    });
    const group = member(page, active);
    await expect(
      group.getByText(
        "A gestão de despesas e a exportação de relatórios empresariais ainda estão em preparação.",
        { exact: true },
      ),
    ).toBeVisible();
    await expect(group.getByRole("checkbox")).toHaveCount(9);
    for (const [title, labels] of Object.entries(groups)) {
      const section = group.getByRole("group", { name: title, exact: true });
      await expect(section.getByRole("checkbox")).toHaveCount(labels.length);
      for (const label of labels)
        await expect(section.getByLabel(label, { exact: true })).toBeVisible();
    }
    for (const label of groups["Agenda e cadastros"].slice(0, 3))
      await expect(group.getByLabel(label, { exact: true })).toBeChecked();
    for (const label of [
      ...groups["Agenda e cadastros"].slice(3),
      ...groups.Financeiro,
    ])
      await expect(group.getByLabel(label, { exact: true })).not.toBeChecked();
    const payments = group.getByLabel(
      "Confirmar pagamentos no caixa da empresa",
      { exact: true },
    );
    await payments.check();
    await expect(payments).toBeChecked();
    await payments.uncheck();
    await expect(payments).not.toBeChecked();
    expect(requests).toEqual([
      {
        method: "PUT",
        path: `/api/v2/empresas/${company.id}/vinculos/${active.id}/funcoes/FinanceiroPagamentosConfirmar`,
        body: { conceder: true },
      },
      {
        method: "PUT",
        path: `/api/v2/empresas/${company.id}/vinculos/${active.id}/funcoes/FinanceiroPagamentosConfirmar`,
        body: { conceder: false },
      },
    ]);
    for (const label of groups.Financeiro.filter(
      (item) => item !== "Confirmar pagamentos no caixa da empresa",
    ))
      await expect(group.getByLabel(label, { exact: true })).not.toBeChecked();
    await expect(member(page, ended).getByRole("checkbox")).toHaveCount(9);
    for (const box of await member(page, ended).getByRole("checkbox").all())
      await expect(box).toBeDisabled();
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    ).toBe(true);
  });
}

test("recusa do servidor desfaz a marcação financeira e mostra o erro", async ({
  page,
}) => {
  await app(page, (route) =>
    respond(
      route,
      { codigo: "NAO_ENCONTRADO", mensagem: "Vínculo sintético indisponível." },
      404,
    ),
  );
  const group = member(page, active);
  const dashboard = group.getByLabel(
    "Consultar resultados financeiros da empresa",
    {
      exact: true,
    },
  );
  await dashboard.click();
  await expect(
    page
      .getByRole("alert")
      .filter({ hasText: "Vínculo sintético indisponível." }),
  ).toBeVisible();
  await expect(dashboard).not.toBeChecked();
});
