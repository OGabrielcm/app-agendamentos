import { readFileSync } from "node:fs";
import { test, expect } from "@playwright/test";
import { mockApi, respond } from "./mockApi";

const userId = "00000000-0000-0000-0000-000000000001";
const exportPath = "/api/v2/minha-conta/exportacao";
const previewPath = "/api/v2/minha-conta/previa-exclusao";
const auditPath = "/api/v2/particular/auditoria";

const exportData = {
  profile: {
    nome: "Conta sintética",
    email: "conta@synthetic.invalid",
    phoneNumber: "5585999991234",
  },
  customers: [
    {
      id: "c1",
      name: "Bia Lima",
      email: "bia@synthetic.invalid",
      mobile: "85999990001",
      active: true,
    },
    {
      id: "c2",
      name: "Caio Souza",
      email: "caio@synthetic.invalid",
      mobile: "85999990002",
      active: false,
    },
  ],
  services: [
    {
      id: "s1",
      name: "Corte",
      durationMinutes: 30,
      price: 50,
      active: true,
    },
    {
      id: "s2",
      name: "Henna",
      durationMinutes: 90,
      price: 120,
      active: false,
    },
  ],
  bookings: [
    {
      id: "b1",
      customerId: "c1",
      serviceName: "Corte",
      price: 50,
      date: "2026-11-10",
      startTime: "09:30:00",
      status: "Concluido",
    },
    {
      id: "b2",
      customerId: "missing",
      serviceName: "Henna",
      price: 120,
      date: "2026-11-11",
      startTime: "14:00:00",
      status: "NaoCompareceu",
    },
  ],
};

const preview = {
  schemaVersion: 1,
  scope: "conta",
  subjectId: userId,
  generatedAtUtc: "2026-11-20T15:30:00Z",
  readonly: true,
  canExecute: false,
  eligibility: "indeterminada",
  counts: [
    {
      category: "clientes_particulares",
      count: 7,
      scheduledCount: null,
      purpose: "Agenda particular",
      action: "pendente_politica",
    },
    {
      category: "reservas_particulares",
      count: 12,
      scheduledCount: 3,
      purpose: "Atendimentos",
      action: "resolver_antes",
    },
  ],
  blockers: [
    {
      code: "ATENDIMENTOS_AGENDADOS",
      message: "Há atendimentos ainda agendados.",
      count: 3,
    },
  ],
  dependencies: [
    {
      code: "RETENCAO",
      status: "nao_definida",
      message: "A política de retenção não foi definida.",
    },
    {
      code: "PAGAMENTOS",
      status: "nao_integrada",
      message: "Pagamentos ainda não integrados.",
    },
  ],
  references: [
    {
      kind: "vinculo",
      id: "abcdef12-0000-0000-0000-000000000000",
      status: "Ativo",
    },
  ],
};

function auditItem(index: number, action: string) {
  return {
    id: `a${index}`,
    autorId: userId,
    autor: "Conta sintética",
    acao: action,
    recursoTipo: "Cliente",
    recursoId: `rec${index}-0000-0000-0000-000000000000`,
    ocorridoEm: "2026-11-10T13:30:00Z",
  };
}

function auditPage(overrides: Record<string, unknown>) {
  return {
    scope: "personal-operational",
    timeZoneId: "America/Sao_Paulo",
    queriedAtUtc: "2026-11-20T15:30:00Z",
    items: [],
    nextCursor: null,
    ...overrides,
  };
}

test("ver meus dados lista perfil, clientes, serviços e atendimentos", async ({
  page,
}) => {
  const requests: string[] = [];
  await mockApi(page, (route, url) => {
    if (url.pathname === exportPath) {
      requests.push(route.request().method());
      return respond(route, exportData);
    }
    return undefined;
  });
  await page.goto("/#/conta?aba=seguranca");
  await expect(
    page.getByRole("heading", { name: "Privacidade e dados" }),
  ).toBeVisible();
  expect(requests).toHaveLength(0);
  await page.getByRole("button", { name: "Ver meus dados" }).click();

  await expect(
    page.getByRole("heading", { name: "Meus dados", exact: true }),
  ).toBeVisible();
  await expect(page.getByText("conta@synthetic.invalid").last()).toBeVisible();
  await expect(page.getByText("5585999991234")).toBeVisible();
  await expect(
    page.getByRole("heading", { name: "Clientes (2)" }),
  ).toBeVisible();
  await expect(
    page.getByText(/85999990001 · bia@synthetic.invalid$/),
  ).toBeVisible();
  await expect(
    page.getByText(/85999990002 · caio@synthetic.invalid · Inativo/),
  ).toBeVisible();
  await expect(
    page.getByRole("heading", { name: "Serviços (2)" }),
  ).toBeVisible();
  await expect(page.getByText(/30 min · R\$\s50,00$/)).toBeVisible();
  await expect(
    page.getByText(/90 min · R\$\s120,00 · Indisponível/),
  ).toBeVisible();
  await expect(
    page.getByRole("heading", { name: "Atendimentos (2)" }),
  ).toBeVisible();
  await expect(page.getByText(/09:30 · Bia Lima/)).toBeVisible();
  await expect(page.getByText(/Corte · R\$\s50,00 · Finalizado/)).toBeVisible();
  await expect(page.getByText(/14:00 · Cliente$/)).toBeVisible();
  await expect(
    page.getByText(/Henna · R\$\s120,00 · Não compareceu/),
  ).toBeVisible();
  await expect(
    page.getByRole("button", { name: "Imprimir ou salvar em PDF" }),
  ).toBeVisible();
  expect(requests).toEqual(["GET"]);
});

test("ver meus dados mostra o erro da API e permite tentar de novo", async ({
  page,
}) => {
  let calls = 0;
  await mockApi(page, (route, url) => {
    if (url.pathname !== exportPath) return undefined;
    calls += 1;
    return calls === 1
      ? respond(
          route,
          { codigo: "FALHA", mensagem: "Exportação indisponível agora." },
          422,
        )
      : respond(route, exportData);
  });
  await page.goto("/#/conta?aba=seguranca");
  await page.getByRole("button", { name: "Ver meus dados" }).click();
  await expect(page.getByRole("alert")).toHaveText(
    "Exportação indisponível agora.",
  );
  await expect(
    page.getByRole("heading", { name: "Meus dados", exact: true }),
  ).toHaveCount(0);

  await page.getByRole("button", { name: "Ver meus dados" }).click();
  await expect(
    page.getByRole("heading", { name: "Meus dados", exact: true }),
  ).toBeVisible();
  expect(calls).toBe(2);
});

test("baixar arquivo JSON entrega a exportação completa", async ({ page }) => {
  const requests: string[] = [];
  await mockApi(page, (route, url) => {
    if (url.pathname === exportPath) {
      requests.push(route.request().method());
      return respond(route, exportData);
    }
    return undefined;
  });
  await page.goto("/#/conta?aba=seguranca");
  const downloading = page.waitForEvent("download");
  await page.getByRole("button", { name: "Baixar arquivo (JSON)" }).click();
  const download = await downloading;
  expect(download.suggestedFilename()).toBe("dados-pessoais-agenda.json");
  const path = await download.path();
  expect(JSON.parse(readFileSync(path, "utf8"))).toEqual(exportData);
  expect(requests).toEqual(["GET"]);
  await expect(
    page.getByRole("button", { name: "Baixar arquivo (JSON)" }),
  ).toBeEnabled();
  await expect(page.getByRole("alert")).toHaveCount(0);
});

test("baixar arquivo JSON recusa resposta que não é um objeto", async ({
  page,
}) => {
  let downloads = 0;
  page.on("download", () => (downloads += 1));
  await mockApi(page, (route, url) =>
    url.pathname === exportPath ? respond(route, [1, 2]) : undefined,
  );
  await page.goto("/#/conta?aba=seguranca");
  await page.getByRole("button", { name: "Baixar arquivo (JSON)" }).click();
  await expect(page.getByRole("alert")).toHaveText(
    "Não foi possível preparar o arquivo. Tente novamente.",
  );
  expect(downloads).toBe(0);
});

test("prévia de exclusão consulta, mostra o inventário e atualiza", async ({
  page,
}) => {
  const requests: string[] = [];
  await mockApi(page, (route, url) => {
    if (url.pathname === previewPath) {
      requests.push(`${route.request().method()} ${url.pathname}`);
      return respond(route, preview);
    }
    return undefined;
  });
  await page.goto("/#/conta?aba=seguranca");
  await page
    .getByText("Avançado: prévia de exclusão e histórico de alterações")
    .click();
  const panel = page.getByRole("region", {
    name: "Prévia de exclusão da conta",
  });
  expect(requests).toHaveLength(0);
  await panel
    .getByRole("button", { name: "Consultar prévia de exclusão" })
    .click();

  const inventory = page.getByRole("region", {
    name: "Inventário de privacidade consultado",
  });
  await expect(inventory).toBeVisible();
  await expect(inventory).toContainText("Consulta em 20/11/2026");
  await expect(inventory).toContainText("15:30:00");
  await expect(inventory).toContainText(
    "Elegibilidade indeterminada. Execução indisponível.",
  );
  await expect(inventory).toContainText(
    "Há atendimentos ainda agendados. Quantidade: 3.",
  );
  await expect(inventory).toContainText(
    "Definição pendente: A política de retenção não foi definida.",
  );
  await expect(inventory).toContainText(
    "Integração pendente: Pagamentos ainda não integrados.",
  );
  const groups = inventory.getByRole("group", {
    name: "Categorias do inventário",
  });
  await expect(
    groups.getByRole("heading", { name: "Clientes particulares" }),
  ).toBeVisible();
  await expect(groups).toContainText("Registros: 7.");
  await expect(groups).toContainText(
    "Destino e prazo dependem da política de retenção.",
  );
  await expect(
    groups.getByRole("heading", { name: "Atendimentos particulares" }),
  ).toBeVisible();
  await expect(groups).toContainText(
    "Registros: 12. Pendências no estado atual: 3.",
  );
  await expect(groups).toContainText(
    "Pendências precisam ser resolvidas antes da execução.",
  );
  await expect(inventory).toContainText(
    "Seu vínculo profissional · abcdef12 · Ativo",
  );

  await panel.getByRole("button", { name: "Atualizar prévia" }).click();
  await expect.poll(() => requests.length).toBe(2);
  expect(requests).toEqual([`GET ${previewPath}`, `GET ${previewPath}`]);
});

test("prévia de exclusão de outra conta é recusada com opção de tentar de novo", async ({
  page,
}) => {
  let calls = 0;
  await mockApi(page, (route, url) => {
    if (url.pathname !== previewPath) return undefined;
    calls += 1;
    return respond(
      route,
      calls === 1 ? { ...preview, subjectId: "outra-conta" } : preview,
    );
  });
  await page.goto("/#/conta?aba=seguranca");
  await page
    .getByText("Avançado: prévia de exclusão e histórico de alterações")
    .click();
  await page
    .getByRole("button", { name: "Consultar prévia de exclusão" })
    .click();
  const alert = page.getByRole("alert");
  await expect(alert).toContainText(
    "Não foi possível confirmar esta prévia. Atualize a consulta.",
  );
  await expect(
    page.getByRole("region", { name: "Inventário de privacidade consultado" }),
  ).toHaveCount(0);

  await alert.getByRole("button", { name: "Tentar novamente" }).click();
  await expect(
    page.getByRole("region", { name: "Inventário de privacidade consultado" }),
  ).toBeVisible();
  expect(calls).toBe(2);
});

test("auditoria particular pagina com Mostrar mais pelo cursor", async ({
  page,
}) => {
  const requests: { method: string; query: Record<string, string> }[] = [];
  await mockApi(page, (route, url) => {
    if (url.pathname !== auditPath) return undefined;
    requests.push({
      method: route.request().method(),
      query: Object.fromEntries(url.searchParams),
    });
    return respond(
      route,
      url.searchParams.get("cursor") === "cursor-2"
        ? auditPage({
            items: [auditItem(3, "ServicoContextual.Atualizado")],
            nextCursor: null,
          })
        : auditPage({
            items: [
              auditItem(1, "ClienteContextual.Criado"),
              auditItem(2, "SenhaAlterada"),
            ],
            nextCursor: "cursor-2",
          }),
    );
  });
  await page.goto("/#/conta?aba=seguranca");
  await page
    .getByText("Avançado: prévia de exclusão e histórico de alterações")
    .click();
  const panel = page.getByRole("region", { name: "Auditoria particular" });
  expect(requests).toHaveLength(0);
  await panel.getByRole("button", { name: "Consultar auditoria" }).click();

  const records = panel.getByRole("group", { name: "Registros particulares" });
  await expect(records.getByRole("heading")).toHaveText([
    "Cliente criado",
    "Senha alterada",
  ]);
  await expect(panel).toContainText("Fuso: America/Sao_Paulo");
  const first = records.locator("article").first();
  await expect(first.getByRole("heading")).toHaveText("Cliente criado");
  await expect(first).toContainText("Conta sintética");
  await expect(first).toContainText(/10\/11\/2026.*10:30/);
  await expect(first).toContainText("Referência rec1-000");
  await expect(
    panel.getByRole("button", { name: "Atualizar auditoria" }),
  ).toBeVisible();
  await panel.getByRole("button", { name: "Mostrar mais" }).click();

  await expect(records.getByRole("heading")).toHaveText([
    "Cliente criado",
    "Senha alterada",
    "Serviço atualizado",
  ]);
  await expect(panel.getByRole("button", { name: "Mostrar mais" })).toHaveCount(
    0,
  );
  await expect(panel).toContainText(
    "Todos os registros disponíveis foram consultados.",
  );
  expect(requests).toEqual([
    { method: "GET", query: { limit: "50" } },
    { method: "GET", query: { limit: "50", cursor: "cursor-2" } },
  ]);
});

test("auditoria particular sem registros e com contexto errado", async ({
  page,
}) => {
  let wrongScope = false;
  await mockApi(page, (route, url) => {
    if (url.pathname !== auditPath) return undefined;
    return respond(
      route,
      wrongScope ? { ...auditPage({}), scope: "company" } : auditPage({}),
    );
  });
  await page.goto("/#/conta?aba=seguranca");
  await page
    .getByText("Avançado: prévia de exclusão e histórico de alterações")
    .click();
  const panel = page.getByRole("region", { name: "Auditoria particular" });
  await panel.getByRole("button", { name: "Consultar auditoria" }).click();
  await expect(panel).toContainText("Nenhuma operação particular registrada.");
  await expect(panel).toContainText(
    "Todos os registros disponíveis foram consultados.",
  );

  wrongScope = true;
  await panel.getByRole("button", { name: "Atualizar auditoria" }).click();
  await expect(panel.getByRole("alert")).toContainText(
    "Não foi possível confirmar o contexto particular. Tente novamente.",
  );
  await expect(
    panel.getByText("Nenhuma operação particular registrada."),
  ).toHaveCount(0);
});
