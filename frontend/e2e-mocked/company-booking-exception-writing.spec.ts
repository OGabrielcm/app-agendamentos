import { expect, test, type Page, type Route } from "@playwright/test";

const ids = Array.from(
  { length: 14 },
  (_, index) =>
    `00000000-0000-0000-0000-${String(index + 810).padStart(12, "0")}`,
);
const [
  actorId,
  companyId,
  professionalId,
  membershipId,
  invitationId,
  spaceId,
  serviceId,
  customerId,
  proposalId,
  bookingId,
] = ids;
const factsDigest = "B".repeat(64);
const previewDigest = "A".repeat(64);
const date = "2099-10-07";
const company = {
  id: companyId,
  nome: "Empresa sintética M2",
  acesso: "Proprietario",
  modoCatalogo: "PorProfissional",
  podeGerirAgenda: true,
};
const options = {
  contractVersion: "m2-preview-v0.1",
  companyId,
  canPreview: true,
  operationEnabled: true,
  timeZoneId: "America/Fortaleza",
  professionals: [
    {
      id: professionalId,
      name: "Profissional sintético",
      membershipId,
      currentInvitationId: invitationId,
      rootInvitationId: invitationId,
    },
  ],
  spaces: [{ id: spaceId, name: "Espaço sintético" }],
  services: [
    {
      id: serviceId,
      name: "Serviço sintético",
      professionalId,
      durationMinutes: 30,
      price: 75,
    },
  ],
};
type Proposal = Record<string, any>;
type State = {
  proposal?: Proposal;
  onCreate?: (route: Route, body: Record<string, unknown>) => Promise<void>;
  onDecision?: (
    route: Route,
    path: string,
    body: Record<string, unknown>,
  ) => Promise<void>;
  onCommand?: (route: Route, commandId: string) => Promise<void>;
};
function proposal(
  status = "AwaitingBoth",
  allowedActions = [
    "AcceptProfessional",
    "AcceptCompany",
    "Decline",
    "Withdraw",
  ],
  overrides: Record<string, unknown> = {},
): Proposal {
  const professionalAccepted =
    status === "AwaitingOwner" || status === "Effective";
  const companyAccepted =
    status === "AwaitingProfessional" || status === "Effective";
  return {
    contractVersion: "m2-write-v0.4",
    id: proposalId,
    companyId,
    status,
    effectiveStatus: status,
    effectiveReason: null,
    professionalId,
    professionalName: "Profissional sintético",
    membershipId,
    currentInvitationId: invitationId,
    rootInvitationId: invitationId,
    spaceId,
    spaceName: "Espaço sintético",
    serviceId,
    serviceName: "Serviço sintético",
    durationMinutes: 30,
    price: 75,
    confirmSimultaneous: true,
    customerId,
    identityCustomerId: customerId,
    customerName: "Cliente sintético",
    date,
    startTime: "19:00:00",
    endTime: "19:30:00",
    timeZoneId: "America/Fortaleza",
    startsAtUtc: "2099-10-07T22:00:00Z",
    endsAtUtc: "2099-10-07T22:30:00Z",
    expiresAtUtc: "2099-10-07T22:00:00Z",
    financialTermsState: "Unknown",
    factsDigest,
    professional: {
      accepted: professionalAccepted,
      acceptedAtUtc: professionalAccepted ? "2099-10-01T12:00:00Z" : null,
    },
    company: {
      accepted: companyAccepted,
      acceptedAtUtc: companyAccepted ? "2099-10-01T13:00:00Z" : null,
    },
    createdByViewer: true,
    createdAtUtc: "2099-10-01T11:00:00Z",
    terminalAtUtc: status === "Effective" ? "2099-10-01T13:00:00Z" : null,
    bookingId: status === "Effective" ? bookingId : null,
    allowedActions,
    reservationHeld: false,
    ...overrides,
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
  let enter!: () => void;
  let release!: () => void;
  return {
    entered: new Promise<void>((resolve) => (enter = resolve)),
    released: new Promise<void>((resolve) => (release = resolve)),
    enter: () => enter(),
    release: () => release(),
  };
}
const panel = (page: Page) =>
  page.getByRole("region", {
    name: "Prévia de exceção pontual ao acordo",
    exact: true,
  });
const proposalsPanel = (page: Page) =>
  page.getByRole("region", {
    name: "Propostas de exceção pontual",
    exact: true,
  });
const card = (page: Page) =>
  proposalsPanel(page).locator(".exception-proposal-card").first();
async function app(page: Page, state: State = {}) {
  const requests: { method: string; path: string; body: unknown }[] = [];
  await page.route("**/api/**", async (route) => {
    const request = route.request();
    const path = new URL(request.url()).pathname;
    const body = request.postData() ? request.postDataJSON() : null;
    requests.push({ method: request.method(), path, body });
    if (path === "/api/auth/session")
      return respond(route, {
        accessToken: "synthetic-m2-session",
        expiresAt: new Date(Date.now() + 3600000).toISOString(),
        usuario: { id: actorId, nome: "Pessoa sintética M2" },
      });
    if (path === "/api/auth/logout") return route.fulfill({ status: 204 });
    if (path === "/api/v2/empresas") return respond(route, [company]);
    if (path === `/api/v2/empresas/${companyId}/clientes`)
      return respond(route, [
        { id: customerId, name: "Cliente sintético", active: true },
      ]);
    if (path === "/api/v2/fuso-horario")
      return respond(route, { timeZoneId: "America/Fortaleza" });
    if (path === "/api/v2/minha-agenda")
      return respond(route, { bookings: [], contractedBlocks: [] });
    if (path.endsWith("/agendamentos/excecoes/opcoes"))
      return respond(route, { ...options, companyId: path.split("/")[4] });
    if (path.endsWith("/agendamentos/excecoes/previa"))
      return respond(route, {
        contractVersion: "m2-preview-v0.2",
        previewDigest,
        companyId,
        professionalId,
        professionalName: "Profissional sintético",
        spaceId,
        spaceName: "Espaço sintético",
        serviceId,
        serviceName: "Serviço sintético",
        durationMinutes: 30,
        price: 75,
        date: body.date,
        startTime: body.startTime,
        endTime: "19:30:00",
        timeZoneId: "America/Fortaleza",
        previewedAtUtc: "2099-10-01T10:00:00Z",
        agreement: {
          membershipId,
          currentInvitationId: invitationId,
          rootInvitationId: invitationId,
          periods: [],
        },
        withinAgreement: false,
        canPrepareException: true,
        financialTermsState: "Unknown",
        conflicts: [],
        approvals: {
          professional: { required: true, accepted: false },
          company: { required: true, accepted: false },
        },
        reservationCreated: false,
      });
    if (
      path.endsWith("/agendamentos/excecoes/propostas") &&
      request.method() === "GET"
    )
      return respond(route, {
        companyId,
        items: state.proposal ? [state.proposal] : [],
        nextCursor: null,
      });
    if (
      path.endsWith(`/agendamentos/excecoes/propostas/${proposalId}`) &&
      request.method() === "GET"
    )
      return state.proposal
        ? respond(route, state.proposal)
        : respond(route, { codigo: "RECURSO_NAO_ENCONTRADO" }, 404);
    if (
      path.endsWith(`/agendamentos/excecoes/comandos/${ids[10]}`) &&
      request.method() === "GET"
    )
      return respond(route, {
        commandId: ids[10],
        state: "NotFound",
        kind: null,
        proposalId: null,
      });
    if (
      path.includes("/agendamentos/excecoes/comandos/") &&
      request.method() === "GET"
    )
      return state.onCommand
        ? state.onCommand(route, path.split("/").at(-1)!)
        : respond(route, {
            commandId: path.split("/").at(-1),
            state: "Applied",
            kind: "AcceptProfessional",
            proposalId,
          });
    if (
      path.endsWith("/agendamentos/excecoes/propostas") &&
      request.method() === "POST"
    )
      return state.onCreate
        ? state.onCreate(route, body)
        : respond(route, proposal("AwaitingBoth"));
    if (
      path.includes("/agendamentos/excecoes/propostas/") &&
      request.method() === "POST"
    )
      return state.onDecision
        ? state.onDecision(route, path, body)
        : respond(
            route,
            proposal("AwaitingOwner", ["AcceptCompany", "Decline", "Withdraw"]),
          );
    if (path.endsWith("/agendamentos/opcoes"))
      return respond(route, {
        canCreate: false,
        operationEnabled: true,
        professionals: [],
      });
    if (path.endsWith("/agenda/configuracao"))
      return respond(route, { allowCustomerOverlap: false });
    expect(request.method()).toBe("GET");
    return respond(route, []);
  });
  await page.goto("/#/agenda");
  await page
    .getByRole("combobox", { name: "Agenda", exact: true })
    .selectOption(companyId);
  await expect(panel(page)).toBeVisible();
  await panel(page)
    .getByLabel("Data da exceção pontual", { exact: true })
    .fill(date);
  return requests;
}
async function preparePreview(page: Page) {
  await panel(page)
    .getByRole("combobox", { name: "Cliente da exceção", exact: true })
    .selectOption(customerId);
  await panel(page)
    .getByRole("combobox", { name: "Profissional da exceção", exact: true })
    .selectOption(professionalId);
  await panel(page)
    .getByRole("combobox", { name: "Espaço da exceção", exact: true })
    .selectOption(spaceId);
  await panel(page)
    .getByRole("combobox", { name: "Serviço da exceção", exact: true })
    .selectOption(serviceId);
  await panel(page)
    .getByLabel("Hora de início da exceção", { exact: true })
    .fill("19:00");
  await panel(page)
    .getByRole("button", { name: "Consultar prévia da exceção", exact: true })
    .click();
  await expect(
    panel(page).getByRole("region", {
      name: "Resultado da prévia de exceção",
      exact: true,
    }),
  ).toBeVisible();
}

for (const width of [1440, 390]) {
  test(`criação consentida usa o digest exato, sem hold, em ${width}px`, async ({
    page,
  }) => {
    await page.setViewportSize({ width, height: 1000 });
    let createBody: Record<string, unknown> | null = null;
    const state: State = {
      onCreate: async (route, body) => {
        createBody = body;
        state.proposal = proposal("AwaitingBoth");
        return respond(route, state.proposal);
      },
    };
    const requests = await app(page, state);
    await preparePreview(page);
    await proposalsPanel(page)
      .getByLabel(/Aceito incluir na proposta/)
      .check();
    await proposalsPanel(page)
      .getByRole("button", { name: "Propor exceção", exact: true })
      .click();
    const dialog = page.getByRole("dialog");
    await expect(dialog).toContainText(previewDigest);
    await expect(dialog).toContainText(
      "Criar a proposta não é aceite de nenhum dos lados",
    );
    await expect(
      requests.filter(
        (item) => item.method === "POST" && item.path.endsWith("/propostas"),
      ),
    ).toHaveLength(0);
    await dialog
      .getByRole("button", { name: "Criar proposta", exact: true })
      .click();
    await expect(card(page)).toContainText("Aguardando os dois aceites");
    expect(createBody).toEqual({
      commandId: expect.stringMatching(/^[0-9a-f-]{36}$/i),
      customerId,
      professionalId,
      spaceId,
      serviceId,
      date,
      startTime: "19:00",
      previewDigest,
      confirmSimultaneous: true,
    });
    expect(card(page)).toContainText(factsDigest);
    await expect(card(page)).toContainText("não reserva nem segura o horário");
    expect(
      requests.filter(
        (item) => item.method !== "GET" && !item.path.endsWith("/previa"),
      ),
    ).toHaveLength(1);
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    ).toBe(true);
    const privateText = await card(page).innerText();
    expect(privateText).not.toMatch(
      /financialtermsversion|versão financeira [#:]|monetaryterms/i,
    );
  });
}

test("criação incerta só repete manualmente o mesmo comando e payload", async ({
  page,
}) => {
  const sequence: string[] = [];
  const posted: Record<string, unknown>[] = [];
  let current: Proposal | undefined;
  await app(page, {
    get proposal() {
      return current;
    },
    onCreate: async (route, body) => {
      sequence.push("create");
      posted.push(body);
      if (posted.length === 1)
        return respond(
          route,
          { codigo: "FALHA", mensagem: "Falha sintética após envio." },
          500,
        );
      current = proposal("AwaitingBoth");
      return respond(route, current);
    },
    onCommand: async (route, commandId) => {
      sequence.push("command");
      return respond(route, {
        commandId,
        state: "NotFound",
        kind: null,
        proposalId: null,
      });
    },
  });
  await preparePreview(page);
  await proposalsPanel(page)
    .getByRole("button", { name: "Propor exceção", exact: true })
    .click();
  await page
    .getByRole("dialog")
    .getByRole("button", { name: "Criar proposta", exact: true })
    .click();
  const retry = proposalsPanel(page).getByRole("button", {
    name: "Repetir a mesma ação",
    exact: true,
  });
  await expect(retry).toBeVisible();
  expect(sequence).toEqual(["create", "command"]);
  expect(posted).toHaveLength(1);
  const stored = await page.evaluate(
    ({ actor, company }) =>
      sessionStorage.getItem(`m2-exception-command:${actor}:${company}`),
    { actor: actorId, company: companyId },
  );
  expect(stored).not.toBeNull();
  expect(JSON.parse(stored!)).toEqual({
    commandId: posted[0].commandId,
    companyId,
    kind: "Create",
    proposalId: null,
    factsDigest: null,
  });
  await retry.click();
  await expect(card(page)).toContainText("Aguardando os dois aceites");
  expect(sequence).toEqual(["create", "command", "create"]);
  expect(posted[1]).toEqual(posted[0]);
});

test("após recarregar, Create NotFound mantém o contexto bloqueado sem o payload", async ({
  page,
}) => {
  let createCount = 0;
  const commands: string[] = [];
  const requests = await app(page, {
    onCreate: async (route) => {
      createCount += 1;
      return respond(
        route,
        { codigo: "FALHA", mensagem: "Falha sintética após envio." },
        500,
      );
    },
    onCommand: async (route, commandId) => {
      commands.push(commandId);
      return respond(route, {
        commandId,
        state: "NotFound",
        kind: null,
        proposalId: null,
      });
    },
  });
  await preparePreview(page);
  await proposalsPanel(page)
    .getByRole("button", { name: "Propor exceção", exact: true })
    .click();
  await page
    .getByRole("dialog")
    .getByRole("button", { name: "Criar proposta", exact: true })
    .click();
  await expect(
    proposalsPanel(page).getByRole("button", {
      name: "Repetir a mesma ação",
      exact: true,
    }),
  ).toBeVisible();
  await page.reload();
  await page
    .getByRole("combobox", { name: "Agenda", exact: true })
    .selectOption(companyId);
  await expect(proposalsPanel(page)).toContainText(
    "os fatos originais não estão disponíveis após recarregar",
  );
  await expect(
    panel(page).getByLabel("Data da exceção pontual", { exact: true }),
  ).toBeDisabled();
  await expect(
    panel(page).getByRole("button", {
      name: "Consultar prévia da exceção",
      exact: true,
    }),
  ).toBeDisabled();
  expect(createCount).toBe(1);
  expect(
    requests.filter(
      (item) => item.method === "POST" && item.path.endsWith("/propostas"),
    ),
  ).toHaveLength(1);
  expect(commands.length).toBeGreaterThanOrEqual(2);
  expect(new Set(commands).size).toBe(1);
});

test("papéis acumulados exigem duas decisões distintas e só o segundo efetiva", async ({
  page,
}) => {
  let current = proposal();
  const decisions: { path: string; body: Record<string, unknown> }[] = [];
  const requests = await app(page, {
    get proposal() {
      return current;
    },
    onDecision: async (route, path, body) => {
      decisions.push({ path, body });
      if (path.endsWith("/aceitar-profissional")) {
        current = proposal("AwaitingOwner", [
          "AcceptCompany",
          "Decline",
          "Withdraw",
        ]);
      } else {
        current = proposal("Effective", [], { bookingId });
      }
      return respond(route, current);
    },
  });
  await expect(card(page)).toContainText("Aguardando os dois aceites");
  await card(page)
    .getByRole("button", { name: "Aceitar como profissional", exact: true })
    .click();
  let dialog = page.getByRole("dialog");
  await expect(dialog).toContainText(factsDigest);
  await dialog
    .getByRole("button", { name: "Aceitar como profissional", exact: true })
    .click();
  await expect(card(page)).toContainText(
    "Aguardando o aceite do proprietário da empresa",
  );
  await expect(
    card(page).getByRole("button", {
      name: "Aceitar como profissional",
      exact: true,
    }),
  ).toHaveCount(0);
  await expect(
    card(page).getByRole("button", {
      name: "Aceitar pela empresa",
      exact: true,
    }),
  ).toBeVisible();
  await card(page)
    .getByRole("button", { name: "Aceitar pela empresa", exact: true })
    .click();
  dialog = page.getByRole("dialog");
  await dialog
    .getByRole("button", { name: "Aceitar pela empresa", exact: true })
    .click();
  await expect(card(page)).toContainText("Atendimento efetivado");
  expect(decisions.map((item) => item.path.split("/").at(-1))).toEqual([
    "aceitar-profissional",
    "aceitar-empresa",
  ]);
  expect(decisions[0].body.factsDigest).toBe(factsDigest);
  expect(decisions[1].body.factsDigest).toBe(factsDigest);
  expect(decisions[0].body.commandId).not.toBe(decisions[1].body.commandId);
  expect(
    decisions.filter((item) => item.path.endsWith("/aceitar-profissional")),
  ).toHaveLength(1);
  expect(
    requests.filter(
      (item) => item.method === "POST" && item.path.endsWith("/agendamentos"),
    ),
  ).toHaveLength(0);
  expect(current.bookingId).toBe(bookingId);
});

test("erro incerto consulta comando e detalhe antes do reenvio idêntico", async ({
  page,
}) => {
  const firstWrite = gate();
  let current = proposal("AwaitingBoth", [
    "AcceptProfessional",
    "Decline",
    "Withdraw",
  ]);
  const sequence: string[] = [];
  const posted: Record<string, unknown>[] = [];
  let writeCount = 0;
  await app(page, {
    get proposal() {
      return current;
    },
    onDecision: async (route, path, body) => {
      sequence.push("write");
      posted.push(body);
      if (++writeCount === 1) {
        firstWrite.enter();
        await firstWrite.released;
        return respond(
          route,
          { codigo: "FALHA", mensagem: "Falha sintética após envio." },
          500,
        );
      }
      current = proposal("AwaitingOwner", [
        "AcceptCompany",
        "Decline",
        "Withdraw",
      ]);
      return respond(route, current);
    },
    onCommand: async (route, commandId) => {
      sequence.push("command");
      return respond(route, {
        commandId,
        state: "NotFound",
        kind: null,
        proposalId: null,
      });
    },
  });
  await card(page)
    .getByRole("button", { name: "Aceitar como profissional", exact: true })
    .click();
  await page
    .getByRole("dialog")
    .getByRole("button", { name: "Aceitar como profissional", exact: true })
    .click();
  await firstWrite.entered;
  const stored = await page.evaluate(
    ({ actor, company }) =>
      sessionStorage.getItem(`m2-exception-command:${actor}:${company}`),
    { actor: actorId, company: companyId },
  );
  expect(stored).not.toBeNull();
  expect(JSON.parse(stored!)).toEqual({
    commandId: expect.stringMatching(/^[0-9a-f-]{36}$/i),
    companyId,
    kind: "AcceptProfessional",
    proposalId,
    factsDigest,
  });
  expect(stored).not.toMatch(/Cliente sintético|Profissional sintético/);
  expect(Object.values(JSON.parse(stored!))).not.toContain(75);
  firstWrite.release();
  const retry = proposalsPanel(page).getByRole("button", {
    name: "Repetir a mesma ação",
    exact: true,
  });
  await expect(retry).toBeVisible();
  expect(sequence).toEqual(["write", "command"]);
  await retry.click();
  await expect(card(page)).toContainText(
    "Aguardando o aceite do proprietário da empresa",
  );
  expect(sequence).toEqual(["write", "command", "write"]);
  expect(posted[1]).toEqual(posted[0]);
});

for (const state of [
  {
    effectiveStatus: "Expired",
    effectiveReason: "EXPIRADA",
    label: "Expirada",
  },
  {
    effectiveStatus: "Invalidated",
    effectiveReason: "ACORDO_ALTERADO",
    label: "Invalidada",
  },
]) {
  test(`estado terminal ${state.label} não oferece ações nem revela versão financeira`, async ({
    page,
  }) => {
    await app(page, {
      proposal: proposal(state.effectiveStatus, [], state),
    });
    await proposalsPanel(page)
      .getByRole("button", { name: "Encerradas", exact: true })
      .click();
    await expect(card(page)).toContainText(state.label);
    if (state.effectiveStatus === "Expired")
      await expect(card(page)).toContainText(
        "O prazo terminou no início do atendimento",
      );
    if (state.effectiveStatus === "Invalidated")
      await expect(card(page)).toContainText(
        "O acordo de horários foi atualizado",
      );
    await expect(card(page).locator(".exception-proposal-actions")).toHaveCount(
      0,
    );
    await expect(card(page)).toContainText("Desconhecidas");
    await expect(card(page)).not.toContainText(
      "Versão financeira da proposta:",
    );
  });
}
