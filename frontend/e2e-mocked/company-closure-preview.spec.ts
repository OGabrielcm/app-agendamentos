import { test, expect, type Page, type Route } from "@playwright/test";

const companies = ["951", "952", "953"].map((suffix, index) => ({
  id: `00000000-0000-0000-0000-000000000${suffix}`,
  nome: `Empresa sintética ${index + 1}`,
  acesso: index === 2 ? "Profissional" : "Proprietario",
  limiteEspacos: 5,
  assinaturaAtiva: false,
  pilotoAtivo: false,
  operacaoHabilitada: false,
  modoCatalogo: "Centralizado",
  podeGerirEspacos: false,
  podeGerirCatalogo: false,
  vinculoProfissional: false,
}));
const date = "2000-01-01";
const preview = {
  companyName: companies[0].nome,
  date,
  timeZoneId: "Etc/UTC",
  queriedAtUtc: "2000-01-01T13:45:00Z",
  bookings: [
    {
      id: "booking",
      customerName: "Cliente sintético agendado",
      serviceName: "Snapshot combinado",
      durationMinutes: 30,
      price: 55,
      date,
      startTime: "10:00:00",
      endTime: "10:30:00",
      professionalName: "Profissional sintético",
      spaceName: "Cadeira sintética",
      seriesId: "serie",
      seriesIndex: 2,
      hasStarted: true,
    },
  ],
  bookingProposals: [
    {
      id: "out",
      bookingId: "booking",
      customerName: "Cliente sintético agendado",
      originalDate: date,
      originalStartTime: "10:00:00",
      proposedDate: "2000-01-02",
      proposedStartTime: "11:00:00",
      proposedEndTime: "11:30:00",
      professionalName: "Profissional sintético",
      spaceName: "Cadeira sintética",
    },
  ],
  incomingProposals: [
    {
      id: "in",
      bookingId: "other",
      customerName: "Cliente sintético de outra data",
      originalDate: "2000-01-03",
      originalStartTime: "10:00:00",
      proposedDate: date,
      proposedStartTime: "12:00:00",
      proposedEndTime: "12:30:00",
      professionalName: "Profissional sintético",
      spaceName: "Cadeira sintética",
    },
  ],
};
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
        accessToken: "synthetic-session",
        expiresAt: new Date(Date.now() + 3600000).toISOString(),
        usuario: {
          id: "00000000-0000-0000-0000-000000000950",
          nome: "Dono sintético",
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
        evaluatedAtUtc: "2000-01-01T13:45:00Z",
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
    if (path.endsWith("/fechamentos/previa")) return query(route);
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
    page.getByRole("heading", { name: "Consultar impacto de uma data" }),
  ).toBeVisible();
}

for (const width of [1440, 390]) {
  test(`inventário de data sem escrita em ${width}px`, async ({ page }) => {
    await page.setViewportSize({ width, height: 1000 });
    let reads = 0;
    await app(page, async (route) => {
      expect(route.request().method()).toBe("GET");
      expect(new URL(route.request().url()).searchParams.get("date")).toBe(
        date,
      );
      reads++;
      await respond(route, preview);
    });
    await page.getByLabel("Data para consultar fechamento").fill(date);
    await page
      .getByRole("button", { name: "Consultar prévia da data" })
      .click();
    const result = page.getByRole("region", {
      name: "Impacto da data consultada",
    });
    await expect(result).toContainText("Atendimentos agendados: 1");
    await expect(result).toContainText("Consulta em 01/01/2000, 13:45");
    await expect(result).toContainText("Já iniciado; permanece agendado.");
    await expect(result).toContainText("Ocorrência 2 de uma série");
    await expect(result).toContainText("Propostas dos atendimentos da data: 1");
    await expect(result).toContainText("Propostas entrando nesta data: 1");
    await expect(result).toContainText("Cliente sintético de outra data");
    expect(reads).toBe(1);
    await expect(
      page.getByRole("button", { name: /Confirmar.*fechamento/ }),
    ).toHaveCount(0);
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    ).toBe(true);
  });
}

test("vazio e falha permitem consultar novamente sem guardar inventário antigo", async ({
  page,
}) => {
  let calls = 0;
  await app(page, async (route) => {
    calls++;
    if (calls === 1) await respond(route, preview);
    else if (calls === 2)
      await respond(
        route,
        { codigo: "PREVIA_INCONSISTENTE", mensagem: "Confira os registros." },
        409,
      );
    else
      await respond(route, {
        ...preview,
        bookings: [],
        bookingProposals: [],
        incomingProposals: [],
      });
  });
  await page.getByLabel("Data para consultar fechamento").fill(date);
  await page.getByRole("button", { name: "Consultar prévia da data" }).click();
  await expect(page.getByText("Cliente sintético de outra data")).toBeVisible();
  await page.getByRole("button", { name: "Consultar prévia da data" }).click();
  await expect(page.getByRole("alert")).toContainText("Confira os registros.");
  await expect(
    page.getByRole("region", { name: "Impacto da data consultada" }),
  ).toHaveCount(0);
  await page.getByRole("button", { name: "Consultar prévia da data" }).click();
  await expect(
    page.getByText("Nenhum atendimento agendado nesta data."),
  ).toBeVisible();
});

test("troca de data aborta consulta anterior e descarta resultado atrasado", async ({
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
    reached();
    await gate;
    await respond(route, preview).catch(() => {});
  });
  await page.getByLabel("Data para consultar fechamento").fill(date);
  await page.getByRole("button", { name: "Consultar prévia da data" }).click();
  await ready;
  await page.getByLabel("Data para consultar fechamento").fill("2000-01-04");
  release();
  await expect(
    page.getByRole("region", { name: "Impacto da data consultada" }),
  ).toHaveCount(0);
  await expect(
    page.getByRole("button", { name: "Consultar prévia da data" }),
  ).toBeEnabled();
});

test("troca de empresa descarta a resposta e reseta a data", async ({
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
    reached();
    await gate;
    await respond(route, preview).catch(() => {});
  });
  await page.getByLabel("Data para consultar fechamento").fill(date);
  await page.getByRole("button", { name: "Consultar prévia da data" }).click();
  await ready;
  await page
    .getByRole("combobox", { name: "Empresa", exact: true })
    .selectOption(companies[1].id);
  release();
  await expect(page.getByLabel("Data para consultar fechamento")).toHaveValue(
    "",
  );
  await expect(
    page.getByRole("region", { name: "Impacto da data consultada" }),
  ).toHaveCount(0);
});

test("profissional não recebe controle de prévia do proprietário", async ({
  page,
}) => {
  let reads = 0;
  await app(page, async (route) => {
    reads++;
    await respond(route, preview);
  });
  await page
    .getByRole("combobox", { name: "Empresa", exact: true })
    .selectOption(companies[2].id);
  await expect(page.getByLabel("Data para consultar fechamento")).toHaveCount(
    0,
  );
  expect(reads).toBe(0);
});
