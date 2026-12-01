import { test, expect, type Page, type Route } from "@playwright/test";
import { mockApi, respond } from "./mockApi";

const now = new Date();
const noon = new Date(
  Date.UTC(now.getUTCFullYear(), now.getUTCMonth(), now.getUTCDate(), 12),
);
const day = new Date(
  Date.UTC(now.getUTCFullYear(), now.getUTCMonth(), now.getUTCDate() + 1),
)
  .toISOString()
  .slice(0, 10);
const nextDay = new Date(
  Date.UTC(now.getUTCFullYear(), now.getUTCMonth(), now.getUTCDate() + 2),
)
  .toISOString()
  .slice(0, 10);

const base = "/api/v2/particular/agendamentos/b1";

const booking = {
  id: "b1",
  customerId: "c1",
  customerName: "Ana Souza",
  serviceId: "s1",
  serviceName: "Corte",
  durationMinutes: 30,
  price: 50,
  date: day,
  startTime: "10:00:00",
  endTime: "10:30:00",
  status: "Agendado",
  note: null,
  confirmedAtUtc: null,
  arrivedAtUtc: null,
};

type Proposal = {
  id: string;
  originalDate: string;
  originalStartTime: string;
  proposedDate: string;
  proposedStartTime: string;
  proposedEndTime: string;
  expiresAtUtc: string;
  status: string;
  professionalId: string;
  spaceId: null;
  professionalName: string;
  spaceName: null;
};

const pendingProposal = (): Proposal => ({
  id: "p1",
  originalDate: day,
  originalStartTime: "10:00:00",
  proposedDate: nextDay,
  proposedStartTime: "15:30:00",
  proposedEndTime: "16:00:00",
  expiresAtUtc: new Date(noon.getTime() + 86400000).toISOString(),
  status: "Pending",
  professionalId: "pr1",
  spaceId: null,
  professionalName: "Conta sintética",
  spaceName: null,
});

type Sent = { method: string; path: string; body: unknown };

async function agenda(
  page: Page,
  options: {
    proposal?: Proposal | null;
    mobile?: string;
    onCreate?: (
      route: Route,
      setProposal: (value: Proposal | null) => void,
    ) => Promise<unknown>;
    onRevoke?: (
      route: Route,
      setProposal: (value: Proposal | null) => void,
    ) => Promise<unknown>;
    onLink?: (route: Route) => Promise<unknown>;
  } = {},
) {
  const sent: Sent[] = [];
  let proposal: Proposal | null = options.proposal ?? null;
  const setProposal = (value: Proposal | null) => {
    proposal = value;
  };
  await page.clock.setFixedTime(noon);
  await mockApi(page, (route, url) => {
    const method = route.request().method();
    const path = url.pathname;
    if (path === "/api/auth/session")
      return respond(route, {
        accessToken: "synthetic-interface-session",
        expiresAt: new Date(noon.getTime() + 86400000).toISOString(),
        usuario: {
          id: "00000000-0000-0000-0000-000000000001",
          nome: "Conta sintética",
        },
      });
    const record = () =>
      sent.push({
        method,
        path,
        body: route.request().postData()
          ? route.request().postDataJSON()
          : null,
      });
    if (path === "/api/v2/particular/horario-atendimento")
      return respond(route, {
        configured: true,
        days: [0, 1, 2, 3, 4, 5, 6].map((dayOfWeek) => ({
          dayOfWeek,
          intervals: [{ startTime: "08:00:00", endTime: "18:00:00" }],
        })),
      });
    if (path === "/api/v2/particular/clientes")
      return respond(route, [
        {
          id: "c1",
          name: "Ana Souza",
          mobile: options.mobile ?? "(11) 98888-7777",
          active: true,
        },
      ]);
    if (path === "/api/v2/particular/servicos")
      return respond(route, [
        {
          id: "s1",
          name: "Corte",
          durationMinutes: 30,
          price: 50,
          active: true,
        },
      ]);
    if (path === "/api/v2/particular/agendamentos" && method === "GET") {
      const from = url.searchParams.get("from") ?? "";
      const to = url.searchParams.get("to") ?? "";
      return respond(
        route,
        booking.date >= from && booking.date <= to ? [booking] : [],
      );
    }
    if (path === `${base}/propostas` && method === "GET")
      return respond(route, { proposal });
    if (path === `${base}/propostas` && method === "POST") {
      record();
      return options.onCreate?.(route, setProposal);
    }
    if (path === `${base}/propostas/revogar` && method === "POST") {
      record();
      return options.onRevoke?.(route, setProposal);
    }
    if (path === `${base}/link-cliente` && method === "POST") {
      record();
      return options.onLink?.(route);
    }
    return undefined;
  });
  await page.goto("/#/agenda");
  await expect(page.getByRole("heading", { name: "Agenda" })).toBeVisible();
  await page.getByRole("button", { name: "Próximo" }).first().click();
  await page
    .getByRole("button", { name: /10:00, Ana Souza, Corte/ })
    .first()
    .click();
  const dialog = page.getByRole("dialog", { name: "Ana Souza" });
  await dialog.getByRole("button", { name: "Remarcar" }).click();
  await dialog.getByRole("button", { name: /Enviar como proposta/ }).click();
  return { sent, dialog };
}

test("cria uma proposta de novo horário e mostra o aguardo do cliente", async ({
  page,
}) => {
  const state = await agenda(page, {
    onCreate: async (route, setProposal) => {
      setProposal(pendingProposal());
      return respond(route, pendingProposal(), 201);
    },
  });
  const { dialog } = state;
  await expect(
    dialog.getByText(
      "Pela proposta, o horário só muda na agenda quando o cliente aceitar pelo link do atendimento.",
    ),
  ).toBeVisible();

  await dialog.getByRole("button", { name: "Proposta de mudança" }).click();
  await dialog.getByRole("button", { name: "Propor outro horário" }).click();
  await expect(dialog.getByLabel("Nova data")).toHaveValue(day);
  await expect(dialog.getByLabel("Novo início")).toHaveValue("10:00");

  await dialog.getByLabel("Nova data").fill(nextDay);
  await dialog.getByLabel("Novo início").fill("15:30");
  await dialog.getByRole("button", { name: "Criar proposta" }).click();

  await expect(
    dialog.getByText(
      /^Proposta: Aguardando resposta do cliente · .* às 15:30\.$/,
    ),
  ).toBeVisible();
  expect(state.sent).toEqual([
    {
      method: "POST",
      path: `${base}/propostas`,
      body: { date: nextDay, startTime: "15:30" },
    },
  ]);
  await expect(
    dialog.getByText(/O horário original segue confirmado até o aceite/),
  ).toBeVisible();
  await expect(
    dialog.getByRole("button", { name: "Revogar proposta" }),
  ).toBeVisible();
  await expect(
    dialog.getByRole("button", { name: "Criar proposta" }),
  ).toHaveCount(0);
  await expect(
    dialog.getByRole("button", { name: "Propor outro horário" }),
  ).toHaveCount(0);
});

test("mostra a recusa do servidor ao propor e mantém o formulário", async ({
  page,
}) => {
  const state = await agenda(page, {
    onCreate: (route) =>
      respond(
        route,
        {
          codigo: "HORARIO_INDISPONIVEL",
          mensagem: "Esse horário alternativo não está livre.",
        },
        409,
      ),
  });
  const { dialog } = state;

  await dialog.getByRole("button", { name: "Proposta de mudança" }).click();
  await dialog.getByRole("button", { name: "Propor outro horário" }).click();
  await dialog.getByLabel("Novo início").fill("11:00");
  await dialog.getByRole("button", { name: "Criar proposta" }).click();

  await expect(
    dialog
      .getByRole("alert")
      .getByText("Esse horário alternativo não está livre."),
  ).toBeVisible();
  expect(state.sent).toEqual([
    {
      method: "POST",
      path: `${base}/propostas`,
      body: { date: day, startTime: "11:00" },
    },
  ]);
  await expect(dialog.getByLabel("Novo início")).toHaveValue("11:00");
  await expect(
    dialog.getByRole("button", { name: "Criar proposta" }),
  ).toBeEnabled();
  await expect(dialog.getByText(/^Proposta:/)).toHaveCount(0);
});

test("revoga a proposta pendente só depois da confirmação", async ({
  page,
}) => {
  const state = await agenda(page, {
    proposal: pendingProposal(),
    onRevoke: async (route, setProposal) => {
      setProposal(null);
      return respond(route, {});
    },
  });
  const { dialog } = state;

  await dialog.getByRole("button", { name: "Proposta de mudança" }).click();
  await expect(
    dialog.getByText(
      /^Proposta: Aguardando resposta do cliente · .* às 15:30\.$/,
    ),
  ).toBeVisible();
  await dialog.getByRole("button", { name: "Revogar proposta" }).click();
  await expect(
    dialog.getByText(
      "Revogar libera o horário alternativo e mantém o atendimento original.",
    ),
  ).toBeVisible();
  expect(state.sent).toHaveLength(0);

  await dialog.getByRole("button", { name: "Confirmar revogação" }).click();
  await expect(
    dialog.getByRole("button", { name: "Propor outro horário" }),
  ).toBeVisible();
  expect(state.sent).toEqual([
    { method: "POST", path: `${base}/propostas/revogar`, body: null },
  ]);
  await expect(dialog.getByText(/^Proposta:/)).toHaveCount(0);
  await expect(
    dialog.getByRole("button", { name: "Revogar proposta" }),
  ).toHaveCount(0);
});

test("volta atrás na revogação sem chamar o servidor e mostra a recusa quando ela falha", async ({
  page,
}) => {
  const state = await agenda(page, {
    proposal: pendingProposal(),
    onRevoke: (route) =>
      respond(
        route,
        {
          codigo: "PROPOSTA_ENCERRADA",
          mensagem: "Essa proposta já foi respondida pelo cliente.",
        },
        409,
      ),
  });
  const { dialog } = state;

  await dialog.getByRole("button", { name: "Proposta de mudança" }).click();
  await dialog.getByRole("button", { name: "Revogar proposta" }).click();
  await dialog.getByRole("button", { name: "Voltar" }).click();
  await expect(
    dialog.getByRole("button", { name: "Revogar proposta" }),
  ).toBeVisible();
  expect(state.sent).toHaveLength(0);

  await dialog.getByRole("button", { name: "Revogar proposta" }).click();
  await dialog.getByRole("button", { name: "Confirmar revogação" }).click();
  await expect(
    dialog
      .getByRole("alert")
      .getByText("Essa proposta já foi respondida pelo cliente."),
  ).toBeVisible();
  expect(state.sent).toEqual([
    { method: "POST", path: `${base}/propostas/revogar`, body: null },
  ]);
  await expect(
    dialog.getByRole("button", { name: "Confirmar revogação" }),
  ).toBeEnabled();
});

test("gera o link do cliente e oferece copiar e abrir o WhatsApp", async ({
  page,
  context,
}) => {
  await context.grantPermissions(["clipboard-read", "clipboard-write"]);
  const state = await agenda(page, {
    onLink: (route) =>
      respond(
        route,
        {
          token: "tok-abc123",
          customerName: "Ana Souza",
          mobile: "(11) 98888-7777",
        },
        201,
      ),
  });
  const { dialog } = state;
  await expect(
    dialog.getByRole("button", { name: "Gerar outro link" }),
  ).toHaveCount(0);

  await dialog.getByRole("button", { name: "Link para o cliente" }).click();

  const link = `${new URL(page.url()).origin}/#/atendimento/tok-abc123`;
  await expect(dialog.getByLabel("Link do atendimento")).toHaveValue(link);
  expect(state.sent).toEqual([
    { method: "POST", path: `${base}/link-cliente`, body: null },
  ]);
  await expect(
    dialog.getByText("Compartilhe com Ana Souza. Outro link invalida este."),
  ).toBeVisible();
  await expect(
    dialog.getByRole("button", { name: "Gerar outro link" }),
  ).toBeVisible();

  const whatsapp = dialog.getByRole("link", { name: "Abrir WhatsApp" });
  const href = (await whatsapp.getAttribute("href")) ?? "";
  expect(href.startsWith("https://wa.me/5511988887777?text=")).toBe(true);
  expect(decodeURIComponent(href)).toContain(
    `Olá, Ana Souza! Aqui está o link do seu atendimento para consultar os dados ou cancelar, se precisar: ${link}`,
  );
  await expect(whatsapp).toHaveAttribute("target", "_blank");

  await dialog.getByRole("button", { name: "Copiar link" }).click();
  await expect(dialog.getByText("Link copiado.")).toBeVisible();
  expect(await page.evaluate(() => navigator.clipboard.readText())).toBe(link);
});

test("não oferece o WhatsApp quando o cliente não tem número e troca o link ao gerar outro", async ({
  page,
}) => {
  let issued = 0;
  const state = await agenda(page, {
    mobile: "",
    onLink: (route) => {
      issued += 1;
      return respond(
        route,
        { token: `tok-${issued}`, customerName: "Ana Souza", mobile: "" },
        201,
      );
    },
  });
  const { dialog } = state;

  await dialog.getByRole("button", { name: "Link para o cliente" }).click();
  await expect(dialog.getByLabel("Link do atendimento")).toHaveValue(
    /#\/atendimento\/tok-1$/,
  );
  await expect(
    dialog.getByRole("link", { name: "Abrir WhatsApp" }),
  ).toHaveCount(0);
  await expect(
    dialog.getByRole("button", { name: "Copiar link" }),
  ).toBeVisible();

  await dialog.getByRole("button", { name: "Gerar outro link" }).click();
  await expect(dialog.getByLabel("Link do atendimento")).toHaveValue(
    /#\/atendimento\/tok-2$/,
  );
  expect(state.sent).toEqual([
    { method: "POST", path: `${base}/link-cliente`, body: null },
    { method: "POST", path: `${base}/link-cliente`, body: null },
  ]);
});

test("mostra a falha ao gerar o link do cliente", async ({ page }) => {
  const state = await agenda(page, {
    onLink: (route) =>
      respond(
        route,
        {
          codigo: "AGENDAMENTO_ENCERRADO",
          mensagem: "Não é possível gerar link para este atendimento.",
        },
        409,
      ),
  });
  const { dialog } = state;

  await dialog.getByRole("button", { name: "Link para o cliente" }).click();
  await expect(
    dialog
      .getByRole("alert")
      .getByText("Não é possível gerar link para este atendimento."),
  ).toBeVisible();
  await expect(dialog.getByLabel("Link do atendimento")).toHaveCount(0);
  await expect(
    dialog.getByRole("button", { name: "Link para o cliente" }),
  ).toBeEnabled();
  expect(state.sent).toHaveLength(1);
});
