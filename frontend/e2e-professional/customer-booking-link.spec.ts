import { test, expect, type Page } from "@playwright/test";
import { mockApi, respond } from "./mockApi";

const token = "tok_Abc-123";
const uncertain =
  "Não conseguimos confirmar o resultado. Confira os dados atualizados antes de tentar novamente.";

type Booking = {
  customerName: string;
  serviceName: string;
  professionalName: string;
  companyName: string | null;
  spaceName: string | null;
  date: string;
  startTime: string;
  endTime: string;
  status: string;
  canCancel: boolean;
  lateIfCancelledNow: boolean;
  lateCancellation: boolean | null;
  proposal: {
    date: string;
    startTime: string;
    endTime: string;
    expiresAtUtc: string;
    professionalName: string;
    spaceName: string | null;
  } | null;
};
type Reply = { status: number; body: unknown } | "abort";
type Logged = {
  method: string;
  path: string;
  body: unknown;
  headers: Record<string, string>;
};
type Server = {
  log: Logged[];
  consult: () => Reply;
  cancel?: () => Reply;
  accept?: () => Reply;
  reject?: () => Reply;
};

const booking = (extra: Partial<Booking> = {}): Booking => ({
  customerName: "Marina Costa",
  serviceName: "Design de sobrancelha",
  professionalName: "Lia Prado",
  companyName: null,
  spaceName: null,
  date: "2026-12-15",
  startTime: "10:00:00",
  endTime: "10:45:00",
  status: "Agendado",
  canCancel: true,
  lateIfCancelledNow: false,
  lateCancellation: null,
  proposal: null,
  ...extra,
});

const proposal: NonNullable<Booking["proposal"]> = {
  date: "2026-12-18",
  startTime: "15:00:00",
  endTime: "15:45:00",
  expiresAtUtc: "2026-12-14T12:00:00Z",
  professionalName: "Lia Prado",
  spaceName: "Sala 3",
};

const ok = (body: unknown = {}): Reply => ({ status: 200, body });
const failure = (status: number, codigo: string, mensagem: string): Reply => ({
  status,
  body: { codigo, mensagem },
});

async function open(page: Page, server: Server) {
  await mockApi(page, (route, url) => {
    const path = url.pathname;
    if (path === "/api/auth/session")
      return respond(
        route,
        { codigo: "SESSAO_INVALIDA", mensagem: "Sem sessão" },
        401,
      );
    if (!path.startsWith("/api/v2/cliente/atendimento/")) return undefined;
    const request = route.request();
    server.log.push({
      method: request.method(),
      path,
      body: request.postDataJSON(),
      headers: request.headers(),
    });
    const action = path.slice("/api/v2/cliente/atendimento/".length);
    const choose = {
      consultar: server.consult,
      cancelar: server.cancel,
      "proposta/aceitar": server.accept,
      "proposta/recusar": server.reject,
    }[action as "consultar"];
    const value = choose?.() ?? ok();
    return value === "abort"
      ? route.abort("failed")
      : respond(route, value.body, value.status);
  });
  await page.goto(`/#/atendimento/${token}`);
}

const sent = (server: Server, action: string) =>
  server.log.filter(
    (entry) => entry.path === `/api/v2/cliente/atendimento/${action}`,
  );

const loads = (server: Server) => sent(server, "consultar").length;

const marina = (page: Page) =>
  expect(page.getByText("Marina Costa", { exact: true })).toBeVisible();

const startCancel = async (page: Page) => {
  await page.getByRole("button", { name: "Cancelar atendimento" }).click();
};

const confirmCancel = (page: Page) =>
  page.getByRole("button", { name: "Confirmar cancelamento" });

const checked = (page: Page) =>
  page.getByRole("button", { name: "Já conferi a situação" });

const proposalPanel = (page: Page) =>
  page.getByLabel("Proposta de novo horário");

const cancelledBooking = (extra: Partial<Booking> = {}) =>
  booking({ status: "Cancelado", canCancel: false, ...extra });

test("mostra o atendimento pelo link público sem sessão", async ({ page }) => {
  const server: Server = {
    log: [],
    consult: () =>
      ok(booking({ companyName: "Studio Lia", spaceName: "Sala 2" })),
  };
  await open(page, server);

  await expect(
    page.getByRole("heading", { name: "Seu atendimento" }),
  ).toBeVisible();
  await marina(page);
  await expect(page.getByText("Design de sobrancelha")).toBeVisible();
  await expect(
    page.getByText("15 de dezembro de 2026 às 10:00 – 10:45"),
  ).toBeVisible();
  await expect(
    page.getByText("Com Lia Prado · Studio Lia · Sala 2"),
  ).toBeVisible();
  await expect(page.getByRole("status")).toHaveText("Situação: agendado.");
  await expect(
    page.getByRole("button", { name: "Cancelar atendimento" }),
  ).toBeVisible();
  await expect(proposalPanel(page)).toHaveCount(0);

  const requests = sent(server, "consultar");
  expect(requests.length).toBeGreaterThan(0);
  for (const request of requests) {
    expect(request.method).toBe("POST");
    expect(request.body).toEqual({ token });
    expect(request.headers["x-agenda-request"]).toBe("1");
    expect(request.headers.authorization).toBeUndefined();
  }
});

test("cancela o atendimento com recado e mostra a situação cancelada", async ({
  page,
}) => {
  let cancelled = false;
  const server: Server = {
    log: [],
    consult: () => ok(cancelled ? cancelledBooking() : booking()),
    cancel: () => {
      cancelled = true;
      return ok();
    },
  };
  await open(page, server);
  await marina(page);
  const initial = loads(server);

  await startCancel(page);
  await expect(
    page.getByText("O horário será liberado após a confirmação."),
  ).toBeVisible();
  await page
    .getByLabel("Mensagem para o profissional (opcional)")
    .fill("Surgiu um compromisso, desculpe.");
  await confirmCancel(page).click();

  await expect(page.getByRole("status")).toHaveText("Situação: cancelado.");
  await expect(
    page.getByRole("button", { name: "Cancelar atendimento" }),
  ).toHaveCount(0);
  await expect(confirmCancel(page)).toHaveCount(0);
  const cancels = sent(server, "cancelar");
  expect(cancels).toHaveLength(1);
  expect(cancels[0].method).toBe("POST");
  expect(cancels[0].body).toEqual({
    token,
    note: "Surgiu um compromisso, desculpe.",
  });
  expect(loads(server)).toBe(initial + 1);
});

test("avisa que o cancelamento será tardio e envia o recado vazio", async ({
  page,
}) => {
  let cancelled = false;
  const server: Server = {
    log: [],
    consult: () =>
      ok(
        cancelled
          ? cancelledBooking({ lateCancellation: true })
          : booking({ lateIfCancelledNow: true }),
      ),
    cancel: () => {
      cancelled = true;
      return ok();
    },
  };
  await open(page, server);
  await marina(page);

  await startCancel(page);
  await expect(
    page.getByText(
      "Este cancelamento será registrado como tardio. O horário será liberado.",
    ),
  ).toBeVisible();
  await page.getByRole("button", { name: "Voltar" }).click();
  await expect(
    page.getByRole("button", { name: "Cancelar atendimento" }),
  ).toBeVisible();
  expect(sent(server, "cancelar")).toHaveLength(0);

  await startCancel(page);
  await confirmCancel(page).click();
  await expect(page.getByRole("status")).toHaveText("Situação: cancelado.");
  expect(sent(server, "cancelar")).toHaveLength(1);
  expect(sent(server, "cancelar")[0].body).toEqual({ token, note: "" });
});

test("mostra a recusa do servidor ao cancelar sem travar nova tentativa", async ({
  page,
}) => {
  let attempts = 0;
  const server: Server = {
    log: [],
    consult: () => ok(booking()),
    cancel: () =>
      ++attempts === 1
        ? failure(
            409,
            "CANCELAMENTO_NEGADO",
            "O prazo para cancelar já passou.",
          )
        : ok(),
  };
  await open(page, server);
  await marina(page);
  const initial = loads(server);

  await startCancel(page);
  await confirmCancel(page).click();
  await expect(page.getByRole("alert")).toHaveText(
    "O prazo para cancelar já passou.",
  );
  await expect(confirmCancel(page)).toBeEnabled();
  await expect(checked(page)).toHaveCount(0);
  expect(loads(server)).toBe(initial);

  await confirmCancel(page).click();
  await expect.poll(() => sent(server, "cancelar").length).toBe(2);
  await expect(confirmCancel(page)).toHaveCount(0);
  await expect(page.getByRole("alert")).toHaveCount(0);
  await expect(
    page.getByRole("button", { name: "Cancelar atendimento" }),
  ).toBeVisible();
  await expect.poll(() => loads(server)).toBe(initial + 1);
  expect(sent(server, "cancelar")[1].body).toEqual({ token, note: "" });
});

test("bloqueia o cancelamento após falha de rede e libera depois de conferir", async ({
  page,
}) => {
  const server: Server = {
    log: [],
    consult: () => ok(booking()),
    cancel: () => "abort",
  };
  await open(page, server);
  await marina(page);
  const initial = loads(server);

  await startCancel(page);
  await page
    .getByLabel("Mensagem para o profissional (opcional)")
    .fill("Imprevisto");
  await confirmCancel(page).click();

  await expect(page.getByRole("alert")).toHaveText(uncertain);
  await expect(confirmCancel(page)).toBeDisabled();
  await expect(checked(page)).toBeVisible();
  expect(sent(server, "cancelar")).toHaveLength(1);
  expect(sent(server, "cancelar")[0].body).toEqual({
    token,
    note: "Imprevisto",
  });
  await expect.poll(() => loads(server)).toBe(initial + 1);

  await checked(page).click();
  await expect(page.getByRole("alert")).toHaveCount(0);
  await expect(confirmCancel(page)).toBeEnabled();
  await expect.poll(() => loads(server)).toBe(initial + 2);
});

test("mantém o aviso de incerteza quando o servidor falha mas o cancelamento já valeu", async ({
  page,
}) => {
  let cancelled = false;
  const server: Server = {
    log: [],
    consult: () => ok(cancelled ? cancelledBooking() : booking()),
    cancel: () => {
      cancelled = true;
      return failure(502, "FALHA", "Gateway ruim");
    },
  };
  await open(page, server);
  await marina(page);
  const initial = loads(server);

  await startCancel(page);
  await confirmCancel(page).click();

  await expect(page.getByRole("alert")).toHaveText(uncertain);
  await expect(page.getByText("Situação: cancelado.")).toBeVisible();
  await expect(confirmCancel(page)).toHaveCount(0);
  await expect(checked(page)).toBeVisible();
  expect(sent(server, "cancelar")).toHaveLength(1);
  expect(loads(server)).toBe(initial + 1);
});

test("aceita a proposta de novo horário e encerra o link", async ({ page }) => {
  const server: Server = {
    log: [],
    consult: () => ok(booking({ proposal })),
  };
  await open(page, server);

  const panel = proposalPanel(page);
  await expect(panel).toBeVisible();
  const initial = loads(server);
  await expect(
    panel.getByText("A equipe propôs 18 de dezembro de 2026 às 15:00 – 15:45."),
  ).toBeVisible();
  await expect(panel.getByText("Com Lia Prado · Sala 3.")).toBeVisible();
  await expect(
    panel.getByText(
      "Seu horário atual continua válido até você aceitar a mudança.",
    ),
  ).toBeVisible();
  await expect(
    panel.getByText(/Responda até .* \(horário deste dispositivo\)\./),
  ).toBeVisible();

  await panel.getByRole("button", { name: "Aceitar novo horário" }).click();
  await expect(
    panel.getByText(
      "Confirma a troca para o novo horário? O link atual deixará de funcionar.",
    ),
  ).toBeVisible();
  await panel.getByRole("button", { name: "Voltar" }).click();
  await expect(
    panel.getByRole("button", { name: "Aceitar novo horário" }),
  ).toBeVisible();
  expect(sent(server, "proposta/aceitar")).toHaveLength(0);

  await panel.getByRole("button", { name: "Aceitar novo horário" }).click();
  await panel.getByRole("button", { name: "Confirmar novo horário" }).click();

  await expect(
    page.getByRole("heading", { name: "Novo horário aceito" }),
  ).toBeVisible();
  await expect(
    page.getByText("18 de dezembro de 2026 às 15:00 – 15:45."),
  ).toBeVisible();
  await expect(page.getByText("Com Lia Prado · Sala 3.")).toBeVisible();
  await expect(
    page.getByText(
      "O link anterior foi encerrado. Peça um novo link à equipe para consultar o atendimento depois.",
    ),
  ).toBeVisible();
  await expect(proposalPanel(page)).toHaveCount(0);
  const accepts = sent(server, "proposta/aceitar");
  expect(accepts).toHaveLength(1);
  expect(accepts[0].method).toBe("POST");
  expect(accepts[0].body).toEqual({ token });
  expect(sent(server, "proposta/recusar")).toHaveLength(0);
  expect(loads(server)).toBe(initial);
});

test("recusa a proposta e mantém o horário original", async ({ page }) => {
  let rejected = false;
  const server: Server = {
    log: [],
    consult: () => ok(booking({ proposal: rejected ? null : proposal })),
    reject: () => {
      rejected = true;
      return ok();
    },
  };
  await open(page, server);

  const panel = proposalPanel(page);
  await expect(panel).toBeVisible();
  const initial = loads(server);
  await panel.getByRole("button", { name: "Recusar proposta" }).click();
  await expect(
    panel.getByText(
      "Confirma a recusa? Seu horário original permanecerá agendado.",
    ),
  ).toBeVisible();
  await panel.getByRole("button", { name: "Confirmar recusa" }).click();

  await expect(proposalPanel(page)).toHaveCount(0);
  await expect(
    page.getByText("15 de dezembro de 2026 às 10:00 – 10:45"),
  ).toBeVisible();
  await expect(page.getByRole("status")).toHaveText("Situação: agendado.");
  const rejects = sent(server, "proposta/recusar");
  expect(rejects).toHaveLength(1);
  expect(rejects[0].method).toBe("POST");
  expect(rejects[0].body).toEqual({ token });
  expect(sent(server, "proposta/aceitar")).toHaveLength(0);
  expect(loads(server)).toBe(initial + 1);
});

test("trava a confirmação da proposta quando o resultado do aceite é incerto", async ({
  page,
}) => {
  const server: Server = {
    log: [],
    consult: () => ok(booking({ proposal })),
    accept: () => failure(503, "FALHA", "Indisponível"),
  };
  await open(page, server);

  const panel = proposalPanel(page);
  await expect(panel).toBeVisible();
  const initial = loads(server);
  await panel.getByRole("button", { name: "Aceitar novo horário" }).click();
  await panel.getByRole("button", { name: "Confirmar novo horário" }).click();

  await expect(page.getByRole("alert")).toHaveText(uncertain);
  await expect(
    proposalPanel(page).getByRole("button", { name: "Confirmar novo horário" }),
  ).toBeDisabled();
  await expect(
    page.getByRole("heading", { name: "Novo horário aceito" }),
  ).toHaveCount(0);
  expect(sent(server, "proposta/aceitar")).toHaveLength(1);
  await expect.poll(() => loads(server)).toBe(initial + 1);

  await checked(page).click();
  await expect(page.getByRole("alert")).toHaveCount(0);
  await expect(
    proposalPanel(page).getByRole("button", { name: "Confirmar novo horário" }),
  ).toBeEnabled();
});

test("mostra o erro de link inválido e permite tentar de novo", async ({
  page,
}) => {
  let renewed = false;
  const server: Server = {
    log: [],
    consult: () =>
      renewed
        ? ok(booking())
        : failure(404, "LINK_INVALIDO", "Este link é inválido ou expirou."),
  };
  await open(page, server);

  await expect(
    page.getByRole("heading", { name: "Seu atendimento" }),
  ).toBeVisible();
  await expect(page.getByRole("alert")).toContainText(
    "Este link é inválido ou expirou.",
  );
  await expect(page.getByText("Marina Costa")).toHaveCount(0);
  await expect(
    page.getByRole("button", { name: "Cancelar atendimento" }),
  ).toHaveCount(0);
  const initial = loads(server);
  for (const request of sent(server, "consultar"))
    expect(request.body).toEqual({ token });

  renewed = true;
  await page.getByRole("button", { name: "Tentar novamente" }).click();
  await marina(page);
  await expect(page.getByRole("alert")).toHaveCount(0);
  expect(loads(server)).toBe(initial + 1);
});

test("mostra a falha de conexão ao consultar e recupera na nova tentativa", async ({
  page,
}) => {
  let online = false;
  const server: Server = {
    log: [],
    consult: () => (online ? ok(booking()) : "abort"),
  };
  await open(page, server);

  await expect(page.getByRole("alert")).toContainText(
    "Não foi possível conectar. Confira sua conexão e tente novamente.",
  );
  const initial = loads(server);
  online = true;
  await page.getByRole("button", { name: "Tentar novamente" }).click();
  await marina(page);
  expect(loads(server)).toBe(initial + 1);
});
