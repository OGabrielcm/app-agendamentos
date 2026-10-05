import { test, expect, type Page, type Route } from "@playwright/test";
import { writeFileSync } from "node:fs";

const bookingIds = ["971", "972", "973", "974"].map(
  (suffix) => `00000000-0000-0000-0000-000000000${suffix}`,
);
const anchorId = bookingIds[0];
const seriesId = "00000000-0000-0000-0000-000000000975";
const professionalId = "00000000-0000-0000-0000-000000000976";
const personalPath = "/api/v2/particular/agendamentos";
const timeZoneId = "America/Sao_Paulo";
const date = new Date(Date.now() + 7 * 86400000).toISOString().slice(0, 10);
const expiresAtUtc = new Date(Date.now() + 20 * 3600000).toISOString();
const companies = ["977", "978"].map((suffix, index) => ({
  id: `00000000-0000-0000-0000-000000000${suffix}`,
  nome: `Empresa sintética ${index + 1}`,
  acesso: "Proprietario",
  modoCatalogo: "Centralizado",
  podeGerirAgenda: false,
}));
const companyPath = (id: string) => `/api/v2/empresas/${id}/agendamentos`;
const seriesEndpoint = (basePath = personalPath) =>
  `${basePath}/${anchorId}/serie/propostas`;
const successMessage =
  "Propostas criadas. Cada cliente decide cada atendimento separadamente; os horários originais permanecem confirmados.";
const reviewMessage =
  "Situação consultada. Confira as propostas de cada atendimento; nenhum horário original é alterado sem o aceite individual.";
const uncertainMessage =
  "Não conseguimos confirmar o resultado. Confira os dados atualizados antes de tentar novamente.";

function moveDate(value: string, days: number) {
  const result = new Date(`${value}T12:00:00Z`);
  result.setUTCDate(result.getUTCDate() + days);
  return result.toISOString().slice(0, 10);
}
const proposedDate = moveDate(date, 8);
type Choice = {
  bookingId: string;
  action: "keep" | "propose";
  date?: string;
  startTime?: string;
};
const choices: Choice[] = [
  { bookingId: bookingIds[0], action: "keep" },
  {
    bookingId: bookingIds[1],
    action: "propose",
    date: proposedDate,
    startTime: "15:30",
  },
  { bookingId: bookingIds[2], action: "keep" },
];

function snapshot(basePath = personalPath) {
  return {
    anchorId,
    seriesId,
    timeZoneId,
    fingerprint: "A".repeat(64),
    occurrences: bookingIds.slice(0, 3).map((id, index) => ({
      id,
      seriesIndex: index + 1,
      customerName: `Cliente sintético ${index + 1}`,
      serviceName: `Serviço combinado ${index + 1}`,
      durationMinutes: [30, 45, 60][index],
      price: [55.75, 87.5, 120][index],
      date: moveDate(date, index * 7),
      startTime: ["10:00:00", "11:00:00", "12:00:00"][index],
      endTime: ["10:30:00", "11:45:00", "13:00:00"][index],
      startsAtUtc: `${moveDate(date, index * 7)}T${["13:00", "14:00", "15:00"][index]}:00Z`,
      endsAtUtc: `${moveDate(date, index * 7)}T${["13:30", "14:45", "16:00"][index]}:00Z`,
      professionalId,
      professionalName: "Profissional sintético original",
      spaceId:
        basePath === personalPath
          ? null
          : "00000000-0000-0000-0000-000000000979",
      spaceName: basePath === personalPath ? null : "Sala sintética original",
      pendingProposalCount: 0,
    })),
  };
}

function preview(basePath = personalPath, selected = choices) {
  const current = snapshot(basePath);
  return {
    ...current,
    fingerprint: "B".repeat(64),
    canCreate: true,
    occurrences: current.occurrences.map((original) => {
      const choice = selected.find((item) => item.bookingId === original.id)!;
      return {
        original,
        action: choice.action,
        proposedDate: choice.action === "propose" ? choice.date! : null,
        proposedStartTime:
          choice.action === "propose" ? `${choice.startTime}:00` : null,
        proposedEndTime: choice.action === "propose" ? "16:15:00" : null,
        expiresAtUtc: choice.action === "propose" ? expiresAtUtc : null,
        problemCode: null as string | null,
        problem: null as string | null,
      };
    }),
  };
}

function proposal(bookingId = bookingIds[1]) {
  const original = snapshot().occurrences.find((item) => item.id === bookingId);
  return {
    id: "00000000-0000-0000-0000-000000000980",
    bookingId,
    originalDate: original?.date ?? moveDate(date, 21),
    originalStartTime: original?.startTime ?? "14:00:00",
    originalEndTime: original?.endTime ?? "14:30:00",
    proposedDate,
    proposedStartTime: "15:30:00",
    proposedEndTime: "16:15:00",
    expiresAtUtc,
    status: "Pending",
    originalProfessionalId: professionalId,
    originalSpaceId: null,
    professionalId,
    spaceId: null,
    originalProfessionalName: "Profissional sintético original",
    originalSpaceName: null,
    professionalName: "Profissional sintético original",
    spaceName: null,
  };
}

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
type RequestRecord = { method: string; path: string; body: unknown };
type Handler = (route: Route, basePath: string) => Promise<void>;
type Handlers = {
  occurrences?: Handler;
  preview?: Handler;
  confirm?: Handler;
  individual?: (route: Route, bookingId: string) => Promise<void>;
};
async function app(page: Page, handlers: Handlers = {}) {
  const requests: RequestRecord[] = [];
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
  let created = false;
  await page.route("**/api/**", async (route) => {
    const request = route.request();
    const url = new URL(request.url());
    const path = url.pathname;
    const method = request.method();
    requests.push({
      method,
      path,
      body: request.postData() ? request.postDataJSON() : null,
    });
    if (path === "/api/auth/session" || path === "/api/auth/login")
      return respond(route, {
        accessToken: "synthetic-series-session",
        expiresAt: new Date(Date.now() + 3600000).toISOString(),
        usuario: {
          id: "00000000-0000-0000-0000-000000000981",
          nome: "Conta sintética",
        },
      });
    if (path === "/api/auth/logout") return route.fulfill({ status: 204 });
    if (path === "/api/v2/fuso-horario") return respond(route, { timeZoneId });
    if (path === "/api/v2/empresas") return respond(route, companies);
    const series = path.match(
      /^(.*\/agendamentos)\/[^/]+\/serie\/propostas(\/ocorrencias|\/previa)?$/,
    );
    if (series) {
      const basePath = series[1];
      if (series[2] === "/ocorrencias") {
        expect(method).toBe("GET");
        expect(request.postData()).toBeNull();
        return handlers.occurrences
          ? handlers.occurrences(route, basePath)
          : respond(route, snapshot(basePath));
      }
      expect(method).toBe("POST");
      if (series[2] === "/previa")
        return handlers.preview
          ? handlers.preview(route, basePath)
          : respond(
              route,
              preview(basePath, request.postDataJSON().occurrences),
            );
      if (handlers.confirm) return handlers.confirm(route, basePath);
      created = true;
      return respond(route, {
        proposals: [proposal()],
        keptIds: [bookingIds[0], bookingIds[2]],
      });
    }
    const individual = path.match(/\/agendamentos\/([^/]+)\/propostas$/);
    if (individual) {
      expect(method).toBe("GET");
      return handlers.individual
        ? handlers.individual(route, individual[1])
        : respond(route, {
            proposal:
              created && individual[1] === bookingIds[1] ? proposal() : null,
          });
    }
    expect(method).toBe("GET");
    if (path === "/api/v2/minha-agenda") {
      const original = snapshot().occurrences[0];
      const from = url.searchParams.get("from")!;
      const to = url.searchParams.get("to")!;
      return respond(route, {
        bookings:
          date >= from && date <= to
            ? [
                {
                  ...original,
                  companyId: null,
                  companyName: null,
                  seriesId,
                  status: "Agendado",
                  cancelledByCustomer: false,
                  cancellationNote: null,
                },
              ]
            : [],
        contractedBlocks: [],
      });
    }
    const company = companies.find((item) => path === companyPath(item.id));
    if (company) {
      const original = snapshot(companyPath(company.id)).occurrences[0];
      const from = url.searchParams.get("from")!;
      const to = url.searchParams.get("to")!;
      return respond(
        route,
        date >= from && date <= to
          ? [
              {
                ...original,
                customerName: `${original.customerName} · ${company.nome}`,
                seriesId,
                status: "Agendado",
                canManage: true,
                cancelledByCustomer: false,
                cancellationNote: null,
              },
            ]
          : [],
      );
    }
    if (path.endsWith("/configuracao"))
      return respond(route, {
        cancellationNoticeHours: 12,
        allowCustomerOverlap: false,
      });
    if (path.endsWith("/agendamentos/opcoes"))
      return respond(route, {
        operationEnabled: false,
        canCreate: false,
        professionals: [],
      });
    return respond(route, []);
  });
  await page.goto("/#/agenda");
  try {
    await expect(
      page.getByRole("heading", { name: "Calendário de atendimentos" }),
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
  await page.getByLabel("Data de referência").fill(date);
  await page.getByRole("button", { name: "Dia", exact: true }).click();
  await expect(startButton(page)).toBeVisible();
  return {
    requests,
    seriesRequests: (basePath = personalPath) =>
      requests.filter((item) => item.path.startsWith(seriesEndpoint(basePath))),
    writes: () =>
      requests.filter(
        (item) =>
          item.method !== "GET" &&
          !item.path.startsWith("/api/auth/") &&
          !item.path.endsWith("/serie/propostas/previa"),
      ),
  };
}
const startButton = (page: Page) =>
  page.getByRole("button", { name: "Propor mudanças neste e nos próximos" });
const editor = (page: Page) =>
  page.getByRole("region", { name: "Ocorrências futuras da série" });
const previewPanel = (page: Page) =>
  page.getByRole("region", { name: "Prévia das propostas da série" });
const consultButton = (page: Page) =>
  editor(page).getByRole("button", { name: "Consultar prévia das propostas" });
const createButton = (page: Page) =>
  page.getByRole("button", { name: "Criar propostas da série", exact: true });
async function choose(page: Page, selected = choices) {
  for (let index = 0; index < selected.length; index++) {
    const item = selected[index];
    await editor(page)
      .getByLabel(`Decisão da ocorrência ${index + 1}`, { exact: true })
      .selectOption(item.action);
    if (item.action === "propose") {
      await editor(page)
        .getByLabel(`Nova data da ocorrência ${index + 1}`, { exact: true })
        .fill(item.date!);
      await editor(page)
        .getByLabel(`Novo início da ocorrência ${index + 1}`, { exact: true })
        .fill(item.startTime!);
    }
  }
}
async function openPreview(page: Page) {
  await startButton(page).click();
  await expect(editor(page)).toBeVisible();
  await choose(page);
  await consultButton(page).click();
  await expect(previewPanel(page)).toBeVisible();
}
async function expectSnapshots(page: Page, basePath = personalPath) {
  for (const [index, original] of snapshot(basePath).occurrences.entries()) {
    const row = editor(page).getByRole("group", {
      name: `Ocorrência ${index + 1}`,
      exact: true,
    });
    for (const text of [
      original.customerName,
      original.serviceName,
      original.professionalName,
      `${original.durationMinutes} min`,
      `${original.startTime.slice(0, 5)}–${original.endTime.slice(0, 5)}`,
    ])
      await expect(row).toContainText(text);
    await expect(row).toContainText(
      new Intl.NumberFormat("pt-BR", {
        style: "currency",
        currency: "BRL",
      }).format(original.price),
    );
    if (original.spaceName) await expect(row).toContainText(original.spaceName);
  }
}
function expectReviewRequests(
  requests: RequestRecord[],
  basePath: string,
  ids: string[],
) {
  expect(requests[0]).toEqual({
    method: "GET",
    path: `${seriesEndpoint(basePath)}/ocorrencias`,
    body: null,
  });
  expect(
    requests
      .slice(1)
      .sort((left, right) => left.path.localeCompare(right.path)),
  ).toEqual(
    ids
      .map((id) => ({
        method: "GET",
        path: `${basePath}/${id}/propostas`,
        body: null,
      }))
      .sort((left, right) => left.path.localeCompare(right.path)),
  );
}

for (const width of [1440, 390]) {
  test(`todas as decisões explícitas, snapshots e confirmação em ${width}px`, async ({
    page,
  }) => {
    await page.setViewportSize({ width, height: 1000 });
    const audit = await app(page);
    await startButton(page).click();
    await expect(editor(page).getByRole("group")).toHaveCount(3);
    await expectSnapshots(page);
    await expect(editor(page)).toContainText(timeZoneId);
    await expect(editor(page)).toContainText("aceite individual do cliente");
    await expect(consultButton(page)).toBeDisabled();
    for (let index = 1; index <= 3; index++) {
      const select = editor(page).getByLabel(`Decisão da ocorrência ${index}`, {
        exact: true,
      });
      await expect(select).toHaveValue("");
      await expect(select.locator("option")).toHaveText([
        "Escolha uma ação",
        "Manter horário atual",
        "Propor outro horário",
      ]);
    }
    await editor(page)
      .getByLabel("Decisão da ocorrência 1", { exact: true })
      .selectOption("keep");
    await editor(page)
      .getByLabel("Decisão da ocorrência 2", { exact: true })
      .selectOption("propose");
    await editor(page).getByLabel("Nova data da ocorrência 2").fill("");
    await editor(page).getByLabel("Novo início da ocorrência 2").fill("");
    await expect(consultButton(page)).toBeDisabled();
    await editor(page)
      .getByLabel("Nova data da ocorrência 2")
      .fill(proposedDate);
    await expect(consultButton(page)).toBeDisabled();
    await editor(page).getByLabel("Novo início da ocorrência 2").fill("15:30");
    await expect(consultButton(page)).toBeDisabled();
    await editor(page)
      .getByLabel("Decisão da ocorrência 3", { exact: true })
      .selectOption("keep");
    await expect(consultButton(page)).toBeEnabled();
    await editor(page)
      .getByLabel("Decisão da ocorrência 2", { exact: true })
      .selectOption("keep");
    await expect(consultButton(page)).toBeDisabled();
    await editor(page)
      .getByLabel("Decisão da ocorrência 2", { exact: true })
      .selectOption("propose");
    await consultButton(page).click();
    await expect(previewPanel(page).getByRole("listitem")).toHaveCount(3);
    await expect(previewPanel(page)).toContainText("15:30–16:15");
    await expect(previewPanel(page)).toContainText(timeZoneId);
    await expect(previewPanel(page)).toContainText(
      new Intl.DateTimeFormat("pt-BR", {
        timeZone: timeZoneId,
        dateStyle: "short",
        timeStyle: "short",
      }).format(new Date(expiresAtUtc)),
    );
    for (const original of snapshot().occurrences)
      await expect(previewPanel(page)).toContainText(original.serviceName);
    expect(audit.writes()).toEqual([]);
    expect(audit.seriesRequests()).toEqual([
      {
        method: "GET",
        path: `${seriesEndpoint()}/ocorrencias`,
        body: null,
      },
      {
        method: "POST",
        path: `${seriesEndpoint()}/previa`,
        body: { occurrences: choices },
      },
    ]);
    await editor(page)
      .getByRole("button", { name: "Voltar", exact: true })
      .click();
    await expect(editor(page)).toHaveCount(0);
    expect(audit.writes()).toEqual([]);
    await openPreview(page);
    await createButton(page).click();
    await expect(editor(page).getByRole("status")).toHaveText(successMessage);
    expect(audit.writes()).toEqual([
      {
        method: "POST",
        path: seriesEndpoint(),
        body: { occurrences: choices, fingerprint: "B".repeat(64) },
      },
    ]);
    await expectSnapshots(page);
    await expect(page.getByRole("article")).toContainText("10:00–10:30");
    await expect(page.getByRole("article")).toContainText("Agendado");
    await expect(createButton(page)).toHaveCount(0);
    await expect(consultButton(page)).toBeDisabled();
    const beforeReview = audit.requests.length;
    await editor(page)
      .getByRole("button", { name: "Conferir propostas atualizadas" })
      .click();
    await expect(editor(page).getByRole("status")).toHaveText(reviewMessage);
    expectReviewRequests(
      audit.requests.slice(beforeReview),
      personalPath,
      bookingIds.slice(0, 3),
    );
    await expect(editor(page)).toContainText("Aguardando resposta do cliente");
    expect(audit.writes()).toHaveLength(1);
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    ).toBe(true);
  });
}

for (const changed of ["ação", "data", "hora"] as const) {
  test(`editar ${changed} descarta a prévia sem escrita`, async ({ page }) => {
    const audit = await app(page);
    await openPreview(page);
    if (changed === "ação")
      await editor(page)
        .getByLabel("Decisão da ocorrência 2", { exact: true })
        .selectOption("keep");
    else if (changed === "data")
      await editor(page)
        .getByLabel("Nova data da ocorrência 2")
        .fill(moveDate(proposedDate, 1));
    else
      await editor(page)
        .getByLabel("Novo início da ocorrência 2")
        .fill("16:30");
    await expect(previewPanel(page)).toHaveCount(0);
    await expect(createButton(page)).toHaveCount(0);
    expect(audit.writes()).toEqual([]);
    expect(audit.seriesRequests()).toHaveLength(2);
    if (changed === "ação") await expect(consultButton(page)).toBeDisabled();
    else await expect(consultButton(page)).toBeEnabled();
    await editor(page)
      .getByRole("button", { name: "Voltar", exact: true })
      .click();
    await startButton(page).click();
    for (let index = 1; index <= 3; index++)
      await expect(
        editor(page).getByLabel(`Decisão da ocorrência ${index}`, {
          exact: true,
        }),
      ).toHaveValue("");
    expect(audit.writes()).toEqual([]);
  });
}

test("prévia exibe todos os problemas e canCreate false impede confirmação", async ({
  page,
}) => {
  const invalid = preview();
  invalid.canCreate = false;
  invalid.occurrences[0].original.pendingProposalCount = 1;
  invalid.occurrences[0].problemCode = "PROPOSTA_PENDENTE";
  invalid.occurrences[0].problem =
    "Resolva a proposta vigente da ocorrência 1.";
  invalid.occurrences[1].problemCode = "HORARIO_OCUPADO";
  invalid.occurrences[1].problem =
    "A alternativa da ocorrência 2 está ocupada.";
  invalid.occurrences[1].proposedDate = null;
  invalid.occurrences[1].proposedStartTime = null;
  invalid.occurrences[1].proposedEndTime = null;
  invalid.occurrences[1].expiresAtUtc = null;
  const audit = await app(page, {
    preview: (route) => respond(route, invalid),
  });
  await openPreview(page);
  await expect(previewPanel(page).getByRole("listitem")).toHaveCount(3);
  await expect(previewPanel(page).getByRole("alert")).toHaveText([
    "Resolva a proposta vigente da ocorrência 1.",
    "A alternativa da ocorrência 2 está ocupada.",
  ]);
  await expect(previewPanel(page)).toContainText(
    "Há registro de proposta pendente",
  );
  await expect(previewPanel(page)).toContainText("Nenhuma proposta foi criada");
  await expect(previewPanel(page)).not.toContainText("Alternativa:");
  await expect(createButton(page)).toHaveCount(0);
  expect(audit.writes()).toEqual([]);
});

test("canCreate false bloqueia criação mesmo com alternativas apresentadas", async ({
  page,
}) => {
  const audit = await app(page, {
    preview: (route) => respond(route, { ...preview(), canCreate: false }),
  });
  await openPreview(page);
  await expect(previewPanel(page)).toContainText("15:30–16:15");
  await expect(previewPanel(page)).toContainText("Nenhuma proposta foi criada");
  await expect(createButton(page)).toHaveCount(0);
  expect(audit.writes()).toEqual([]);
});

test("contexto empresarial conserva espaço e usa somente seus endpoints", async ({
  page,
}) => {
  const audit = await app(page);
  await page
    .getByRole("combobox", { name: "Agenda", exact: true })
    .selectOption(companies[0].id);
  await expect(page.getByRole("article")).toContainText(companies[0].nome);
  await openPreview(page);
  await expectSnapshots(page, companyPath(companies[0].id));
  await expect(previewPanel(page)).toContainText("Sala sintética original");
  await createButton(page).click();
  await expect(editor(page).getByRole("status")).toHaveText(successMessage);
  expect(audit.seriesRequests()).toEqual([]);
  expect(audit.seriesRequests(companyPath(companies[0].id))).toEqual([
    {
      method: "GET",
      path: `${seriesEndpoint(companyPath(companies[0].id))}/ocorrencias`,
      body: null,
    },
    {
      method: "POST",
      path: `${seriesEndpoint(companyPath(companies[0].id))}/previa`,
      body: { occurrences: choices },
    },
    {
      method: "POST",
      path: seriesEndpoint(companyPath(companies[0].id)),
      body: { occurrences: choices, fingerprint: "B".repeat(64) },
    },
  ]);
});

test("409 descarta fingerprint antigo e exige nova prévia antes da confirmação", async ({
  page,
}) => {
  let previews = 0;
  let attempts = 0;
  const audit = await app(page, {
    preview: (route, basePath) =>
      respond(route, {
        ...preview(basePath),
        fingerprint: (++previews === 1 ? "B" : "C").repeat(64),
      }),
    confirm: (route) => {
      attempts++;
      if (attempts === 1)
        return respond(
          route,
          {
            codigo: "SERIE_ALTERADA",
            mensagem: "A série mudou. Consulte as ocorrências atuais.",
          },
          409,
        );
      return respond(route, {
        proposals: [proposal()],
        keptIds: [bookingIds[0], bookingIds[2]],
      });
    },
  });
  await openPreview(page);
  await createButton(page).click();
  await expect(page.getByRole("alert")).toContainText(
    "A série mudou. Consulte as ocorrências atuais.",
  );
  await expect(page.getByRole("alert")).toContainText(
    "Consulte uma nova prévia antes de criar propostas.",
  );
  await expect(previewPanel(page)).toHaveCount(0);
  await expect(createButton(page)).toHaveCount(0);
  await expect(consultButton(page)).toBeEnabled();
  expect(attempts).toBe(1);
  await consultButton(page).click();
  await expect(createButton(page)).toBeVisible();
  await createButton(page).click();
  await expect(editor(page).getByRole("status")).toHaveText(successMessage);
  expect(audit.writes().map((item) => item.body)).toEqual([
    { occurrences: choices, fingerprint: "B".repeat(64) },
    { occurrences: choices, fingerprint: "C".repeat(64) },
  ]);
});

test("409 com conjunto alterado exige atualizar ocorrências e decidir todos os novos ids", async ({
  page,
}) => {
  let reads = 0;
  let previews = 0;
  let attempts = 0;
  const current = snapshot();
  current.fingerprint = "C".repeat(64);
  current.occurrences = [
    current.occurrences[0],
    {
      ...current.occurrences[2],
      id: bookingIds[3],
      seriesIndex: 4,
      customerName: "Cliente sintético da nova ocorrência",
    },
  ];
  const freshChoices: Choice[] = [
    { bookingId: bookingIds[0], action: "keep" },
    {
      bookingId: bookingIds[3],
      action: "propose",
      date: moveDate(proposedDate, 2),
      startTime: "16:30",
    },
  ];
  const freshPreview = {
    ...current,
    fingerprint: "D".repeat(64),
    canCreate: true,
    occurrences: current.occurrences.map((original, index) => ({
      original,
      action: freshChoices[index].action,
      proposedDate: index === 1 ? freshChoices[1].date : null,
      proposedStartTime: index === 1 ? "16:30:00" : null,
      proposedEndTime: index === 1 ? "17:30:00" : null,
      expiresAtUtc: index === 1 ? expiresAtUtc : null,
      problemCode: null,
      problem: null,
    })),
  };
  const audit = await app(page, {
    occurrences: (route) =>
      respond(route, ++reads === 1 ? snapshot() : current),
    preview: (route) =>
      respond(route, ++previews === 1 ? preview() : freshPreview),
    confirm: (route) => {
      if (++attempts === 1)
        return respond(
          route,
          {
            codigo: "SERIE_ALTERADA",
            mensagem: "O conjunto de ocorrências mudou. Atualize a consulta.",
          },
          409,
        );
      return respond(route, {
        proposals: [
          {
            ...proposal(bookingIds[3]),
            proposedDate: freshChoices[1].date,
            proposedStartTime: "16:30:00",
            proposedEndTime: "17:30:00",
          },
        ],
        keptIds: [bookingIds[0]],
      });
    },
  });
  await openPreview(page);
  await createButton(page).click();
  await expect(page.getByRole("alert")).toContainText(
    "O conjunto de ocorrências mudou. Atualize a consulta.",
  );
  await expect(previewPanel(page)).toHaveCount(0);
  await expect(createButton(page)).toHaveCount(0);
  await editor(page)
    .getByRole("button", { name: "Atualizar ocorrências", exact: true })
    .click();
  await expect(editor(page).getByRole("group")).toHaveCount(2);
  await expect(editor(page)).toContainText(current.occurrences[1].customerName);
  await expect(editor(page)).not.toContainText("Cliente sintético 2");
  await expect(editor(page)).not.toContainText("Cliente sintético 3");
  for (let index = 1; index <= 2; index++)
    await expect(
      editor(page).getByLabel(`Decisão da ocorrência ${index}`, {
        exact: true,
      }),
    ).toHaveValue("");
  await expect(consultButton(page)).toBeDisabled();
  expect(audit.writes()).toHaveLength(1);
  await editor(page)
    .getByLabel("Decisão da ocorrência 2", { exact: true })
    .selectOption("propose");
  await editor(page)
    .getByLabel("Nova data da ocorrência 2", { exact: true })
    .fill(freshChoices[1].date!);
  await editor(page)
    .getByLabel("Novo início da ocorrência 2", { exact: true })
    .fill(freshChoices[1].startTime!);
  await expect(consultButton(page)).toBeDisabled();
  await editor(page)
    .getByLabel("Decisão da ocorrência 1", { exact: true })
    .selectOption("keep");
  await expect(consultButton(page)).toBeEnabled();
  await consultButton(page).click();
  await expect(previewPanel(page).getByRole("listitem")).toHaveCount(2);
  await expect(previewPanel(page)).toContainText("16:30–17:30");
  expect(audit.writes()).toHaveLength(1);
  await createButton(page).click();
  await expect(editor(page).getByRole("status")).toHaveText(successMessage);
  expect(audit.seriesRequests()).toEqual([
    {
      method: "GET",
      path: `${seriesEndpoint()}/ocorrencias`,
      body: null,
    },
    {
      method: "POST",
      path: `${seriesEndpoint()}/previa`,
      body: { occurrences: choices },
    },
    {
      method: "POST",
      path: seriesEndpoint(),
      body: { occurrences: choices, fingerprint: "B".repeat(64) },
    },
    {
      method: "GET",
      path: `${seriesEndpoint()}/ocorrencias`,
      body: null,
    },
    {
      method: "POST",
      path: `${seriesEndpoint()}/previa`,
      body: { occurrences: freshChoices },
    },
    {
      method: "POST",
      path: seriesEndpoint(),
      body: { occurrences: freshChoices, fingerprint: "D".repeat(64) },
    },
  ]);
  expect(audit.writes()).toHaveLength(2);
});

for (const failure of ["rede", "500", "resposta inválida"] as const) {
  test(`resultado incerto por ${failure} não reenvia e confere todos os ids`, async ({
    page,
  }) => {
    let reads = 0;
    const current = snapshot();
    current.occurrences[2] = {
      ...current.occurrences[2],
      id: bookingIds[3],
      customerName: "Cliente sintético incluído após consulta",
    };
    const audit = await app(page, {
      occurrences: (route) =>
        respond(route, ++reads === 1 ? snapshot() : current),
      confirm: (route) => {
        if (failure === "rede") return route.abort("failed");
        if (failure === "500")
          return respond(route, { mensagem: "Falha sintética incerta." }, 500);
        return route.fulfill({
          status: 200,
          contentType: "application/json",
          body: "resposta sintética inválida",
        });
      },
      individual: (route, id) =>
        respond(route, {
          proposal: id === bookingIds[1] ? proposal(id) : null,
        }),
    });
    await openPreview(page);
    await createButton(page).click();
    await expect(page.getByRole("alert")).toHaveText(uncertainMessage);
    await expect(previewPanel(page)).toHaveCount(0);
    await expect(createButton(page)).toHaveCount(0);
    await expect(consultButton(page)).toBeDisabled();
    await expect(
      editor(page).getByRole("button", { name: "Voltar", exact: true }),
    ).toBeDisabled();
    for (let index = 1; index <= 3; index++)
      await expect(
        editor(page).getByLabel(`Decisão da ocorrência ${index}`, {
          exact: true,
        }),
      ).toBeDisabled();
    expect(reads).toBe(1);
    expect(audit.writes()).toHaveLength(1);
    expect(
      audit.requests.filter(
        (item) =>
          item.method === "GET" && /\/[^/]+\/propostas$/.test(item.path),
      ),
    ).toEqual([]);
    const beforeReview = audit.requests.length;
    await editor(page)
      .getByRole("button", { name: "Conferir propostas atualizadas" })
      .click();
    await expect(editor(page).getByRole("status")).toHaveText(reviewMessage);
    expectReviewRequests(
      audit.requests.slice(beforeReview),
      personalPath,
      bookingIds,
    );
    await expect(editor(page)).toContainText("Aguardando resposta do cliente");
    await expect(editor(page)).toContainText(
      current.occurrences[2].customerName,
    );
    await expect(consultButton(page)).toBeDisabled();
    await expect(createButton(page)).toHaveCount(0);
    for (let index = 1; index <= 3; index++)
      await expect(
        editor(page).getByLabel(`Decisão da ocorrência ${index}`, {
          exact: true,
        }),
      ).toBeDisabled();
    expect(audit.writes()).toHaveLength(1);
    await editor(page)
      .getByRole("button", { name: "Voltar", exact: true })
      .click();
    await startButton(page).click();
    await expect(
      editor(page).getByLabel("Decisão da ocorrência 1", { exact: true }),
    ).toBeEnabled();
    await expect(consultButton(page)).toBeDisabled();
    expect(audit.writes()).toHaveLength(1);
  });
}

test("conferência incompleta mantém bloqueio até todas as leituras terem sucesso", async ({
  page,
}) => {
  let rejectLookup = true;
  const audit = await app(page, {
    confirm: (route) => route.abort("failed"),
    individual: (route, id) =>
      rejectLookup && id === bookingIds[2]
        ? respond(route, { mensagem: "Consulta sintética indisponível." }, 503)
        : respond(route, { proposal: null }),
  });
  await openPreview(page);
  await createButton(page).click();
  await expect(page.getByRole("alert")).toHaveText(uncertainMessage);
  await editor(page)
    .getByRole("button", { name: "Conferir propostas atualizadas" })
    .click();
  await expect(page.getByRole("alert")).toContainText(
    "Consulta sintética indisponível.",
  );
  await expect(consultButton(page)).toBeDisabled();
  await expect(
    editor(page).getByRole("button", { name: "Voltar", exact: true }),
  ).toBeDisabled();
  await expect(createButton(page)).toHaveCount(0);
  expect(audit.writes()).toHaveLength(1);
  rejectLookup = false;
  await editor(page)
    .getByRole("button", { name: "Conferir propostas atualizadas" })
    .click();
  await expect(editor(page).getByRole("status")).toHaveText(reviewMessage);
  await expect(consultButton(page)).toBeDisabled();
  await expect(
    editor(page).getByRole("button", { name: "Voltar", exact: true }),
  ).toBeEnabled();
  expect(audit.writes()).toHaveLength(1);
});

for (const failure of ["500", "rede"] as const) {
  test(`resultado incerto por ${failure} consulta ids conhecidos após âncora deixar de estar disponível`, async ({
    page,
  }) => {
    let reads = 0;
    const audit = await app(page, {
      occurrences: (route) =>
        ++reads === 1
          ? respond(route, snapshot())
          : respond(
              route,
              {
                codigo: "SERIE_ALTERADA",
                mensagem: "A âncora não está mais disponível.",
              },
              409,
            ),
      confirm: (route) =>
        failure === "rede"
          ? route.abort("failed")
          : respond(route, { mensagem: "Resultado incerto." }, 500),
      individual: (route, id) =>
        respond(route, {
          proposal:
            id === bookingIds[1]
              ? { ...proposal(id), status: "Invalidated" }
              : null,
        }),
    });
    await openPreview(page);
    await createButton(page).click();
    await expect(page.getByRole("alert")).toHaveText(uncertainMessage);
    const beforeReview = audit.requests.length;
    await editor(page)
      .getByRole("button", { name: "Conferir propostas atualizadas" })
      .click();
    await expect(editor(page).getByRole("status")).toContainText(
      "Propostas individuais consultadas.",
    );
    await expect(editor(page)).toContainText(
      "Interrompida após mudança no atendimento",
    );
    await expect(editor(page)).toContainText(
      "Os dados abaixo são da última consulta",
    );
    await expect(editor(page)).not.toContainText("continuam confirmados");
    await expect(consultButton(page)).toBeDisabled();
    await expect(createButton(page)).toHaveCount(0);
    await expect(
      editor(page).getByLabel("Decisão da ocorrência 1", { exact: true }),
    ).toBeDisabled();
    expectReviewRequests(
      audit.requests.slice(beforeReview),
      personalPath,
      bookingIds.slice(0, 3),
    );
    expect(audit.writes()).toHaveLength(1);
    await editor(page)
      .getByRole("button", { name: "Voltar", exact: true })
      .click();
    await expect(editor(page)).toHaveCount(0);
    await startButton(page).click();
    await expect(page.getByRole("alert")).toContainText(
      "A âncora não está mais disponível",
    );
    await expect(editor(page)).toHaveCount(0);
    expect(audit.writes()).toHaveLength(1);
  });
}

test("perda de autorização na conferência não consulta ids nem libera nova escrita", async ({
  page,
}) => {
  let reads = 0;
  const audit = await app(page, {
    occurrences: (route) =>
      ++reads === 1
        ? respond(route, snapshot())
        : respond(route, { mensagem: "Recurso indisponível." }, 404),
    confirm: (route) => route.abort("failed"),
  });
  await openPreview(page);
  await createButton(page).click();
  await expect(page.getByRole("alert")).toHaveText(uncertainMessage);
  const beforeReview = audit.requests.length;
  await editor(page)
    .getByRole("button", { name: "Conferir propostas atualizadas" })
    .click();
  await expect(page.getByRole("alert")).toContainText("Recurso indisponível");
  expect(audit.requests.slice(beforeReview)).toEqual([
    { method: "GET", path: `${seriesEndpoint()}/ocorrencias`, body: null },
  ]);
  await expect(consultButton(page)).toBeDisabled();
  await expect(
    editor(page).getByRole("button", { name: "Voltar", exact: true }),
  ).toBeDisabled();
  expect(audit.writes()).toHaveLength(1);
});

async function monitorAbort(page: Page) {
  await page.addInitScript(() => {
    const originalFetch = window.fetch.bind(window);
    const state = window as Window & { seriesAborts: string[] };
    state.seriesAborts = [];
    window.fetch = (input, init) => {
      const url = input instanceof Request ? input.url : String(input);
      if (url.includes("/serie/propostas/") && init?.signal)
        init.signal.addEventListener(
          "abort",
          () => state.seriesAborts.push(new URL(url, location.href).pathname),
          { once: true },
        );
      return originalFetch(input, init);
    };
  });
}

for (const stage of ["ocorrencias", "previa"] as const) {
  for (const leave of ["navegação", "logout", "empresa"] as const) {
    test(`resposta antiga de ${stage} abortada após ${leave}`, async ({
      page,
    }) => {
      const started = gate();
      const release = gate();
      const completed = gate();
      await monitorAbort(page);
      const hold: Handler = async (route, basePath) => {
        started.resolve();
        await release.promise;
        const stale =
          stage === "ocorrencias" ? snapshot(basePath) : preview(basePath);
        if (stage === "ocorrencias")
          (stale as ReturnType<typeof snapshot>).occurrences[0].customerName =
            "Snapshot atrasado proibido";
        else
          (
            stale as ReturnType<typeof preview>
          ).occurrences[0].original.customerName = "Snapshot atrasado proibido";
        try {
          await respond(route, stale).catch(() => {});
        } finally {
          completed.resolve();
        }
      };
      const audit = await app(page, {
        ...(stage === "ocorrencias"
          ? { occurrences: hold }
          : { preview: hold }),
      });
      if (leave === "empresa") {
        await page
          .getByRole("combobox", { name: "Agenda", exact: true })
          .selectOption(companies[0].id);
        await expect(page.getByRole("article")).toContainText(
          companies[0].nome,
        );
      }
      try {
        await startButton(page).click();
        if (stage === "previa") {
          await choose(page);
          await consultButton(page).click();
        }
        await started.promise;
        if (leave === "navegação") {
          await page
            .getByRole("button", { name: "Próximo", exact: true })
            .click();
          await expect(page.getByText("Sem horários neste dia.")).toBeVisible();
        } else if (leave === "logout") {
          await page.getByRole("button", { name: "Sair", exact: true }).click();
          await expect(
            page.getByRole("button", { name: "Entrar na agenda" }),
          ).toBeVisible();
        } else {
          await page
            .getByRole("combobox", { name: "Agenda", exact: true })
            .selectOption(companies[1].id);
          await expect(page.getByRole("article")).toContainText(
            companies[1].nome,
          );
          await expect(startButton(page)).toBeEnabled();
        }
        const oldBasePath =
          leave === "empresa" ? companyPath(companies[0].id) : personalPath;
        await expect
          .poll(() =>
            page.evaluate(
              () =>
                (window as Window & { seriesAborts: string[] }).seriesAborts,
            ),
          )
          .toContain(`${seriesEndpoint(oldBasePath)}/${stage}`);
      } finally {
        release.resolve();
      }
      await completed.promise;
      await page.evaluate(
        () =>
          new Promise<void>((resolve) =>
            requestAnimationFrame(() => requestAnimationFrame(() => resolve())),
          ),
      );
      await expect(editor(page)).toHaveCount(0);
      await expect(previewPanel(page)).toHaveCount(0);
      await expect(page.getByText("Snapshot atrasado proibido")).toHaveCount(0);
      await expect(createButton(page)).toHaveCount(0);
      expect(audit.writes()).toEqual([]);
    });
  }
}
