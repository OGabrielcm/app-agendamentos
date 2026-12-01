import { test, expect } from "@playwright/test";
import type { Page } from "@playwright/test";
import { mockApi, respond } from "./mockApi";

type Customer = {
  id: string;
  name: string;
  email: string;
  mobile: string;
  active: boolean;
};
type Service = {
  id: string;
  name: string;
  durationMinutes: number;
  price: number;
  active: boolean;
};
type Sent = { method: string; path: string; body: unknown };

const customersPath = "/api/v2/particular/clientes";
const servicesPath = "/api/v2/particular/servicos";

function seedCustomers(): Customer[] {
  return [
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
      mobile: "11988887777",
      active: true,
    },
    {
      id: "c3",
      name: "Dora Matos",
      email: "dora@synthetic.invalid",
      mobile: "2133334444",
      active: false,
    },
  ];
}

function seedServices(): Service[] {
  return [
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
  ];
}

async function openCatalog(
  page: Page,
  hash: string,
  options: {
    customers?: Customer[];
    services?: Service[];
    failWrites?: { status: number; mensagem: string };
  } = {},
) {
  const customers = options.customers ?? seedCustomers();
  const services = options.services ?? seedServices();
  const sent: Sent[] = [];
  await mockApi(page, (route, url) => {
    const request = route.request();
    const method = request.method();
    const isCustomers = url.pathname.startsWith(customersPath);
    const isServices = url.pathname.startsWith(servicesPath);
    if (!isCustomers && !isServices) return undefined;
    const list = isCustomers ? customers : services;
    if (method === "GET") return respond(route, list);
    const body = request.postDataJSON();
    sent.push({ method, path: url.pathname, body });
    if (options.failWrites)
      return respond(
        route,
        { codigo: "FALHA", mensagem: options.failWrites.mensagem },
        options.failWrites.status,
      );
    const id = url.pathname.split("/").at(-1)!;
    if (method === "POST") {
      const created = { id: isCustomers ? "c9" : "s9", active: true, ...body };
      (list as { id: string }[]).push(created);
      return respond(route, created, 201);
    }
    const index = list.findIndex((item) => item.id === id);
    list[index] = { ...list[index], ...body };
    return respond(route, list[index]);
  });
  await page.goto(hash);
  return sent;
}

test("busca de clientes filtra por nome e por telefone", async ({ page }) => {
  await openCatalog(page, "/#/atuacao");
  await expect(
    page.getByText("Quem você atende · 3 cadastrados."),
  ).toBeVisible();
  const search = page.getByRole("searchbox", { name: "Buscar cliente" });
  const rows = page.locator(".pro-crow:not(.pro-headrow)");
  await expect(rows).toHaveCount(3);

  await search.fill("  SOUZA ");
  await expect(rows).toHaveCount(1);
  await expect(rows.first()).toContainText("Caio Souza");
  await expect(page.getByText("1 de 3 clientes")).toBeVisible();

  await search.fill("(85) 99999");
  await expect(rows).toHaveCount(1);
  await expect(rows.first()).toContainText("Bia Lima");
  await expect(
    rows
      .first()
      .getByRole("link", { name: /Abrir conversa no WhatsApp com Bia Lima/ }),
  ).toHaveAttribute("href", "https://wa.me/5585999990001");

  await search.fill("zzz");
  await expect(rows).toHaveCount(0);
  await expect(
    page.getByText("Nenhum cliente encontrado para “zzz”."),
  ).toBeVisible();

  await search.fill("");
  await expect(rows).toHaveCount(3);
  await expect(page.getByText(/de 3 clientes/)).toHaveCount(0);
});

test("edita um cliente e envia os dados normalizados com PUT", async ({
  page,
}) => {
  const sent = await openCatalog(page, "/#/atuacao");
  await page.getByRole("button", { name: "Editar Bia Lima" }).click();
  const dialog = page.getByRole("dialog", { name: "Editar cliente" });
  await expect(dialog.getByLabel("Nome")).toHaveValue("Bia Lima");
  await expect(dialog.getByLabel("WhatsApp")).toHaveValue("(85) 99999-0001");
  await expect(dialog.getByLabel("E-mail")).toHaveValue(
    "bia@synthetic.invalid",
  );
  await expect(dialog.getByLabel("Cliente ativo")).toBeChecked();

  await dialog.getByLabel("Nome").fill("  Beatriz Lima  ");
  await dialog.getByLabel("WhatsApp").fill("85 98888-7766");
  await dialog.getByLabel("E-mail").fill(" beatriz@synthetic.invalid ");
  await dialog.getByRole("button", { name: "Salvar cliente" }).click();

  await expect(page.getByText("Cliente atualizado.")).toBeVisible();
  await expect(dialog).toHaveCount(0);
  await expect(
    page.getByRole("button", { name: "Editar Beatriz Lima" }),
  ).toBeVisible();
  await expect(page.getByText("beatriz@synthetic.invalid")).toBeVisible();
  expect(sent).toEqual([
    {
      method: "PUT",
      path: `${customersPath}/c1`,
      body: {
        name: "Beatriz Lima",
        email: "beatriz@synthetic.invalid",
        mobile: "85988887766",
        active: true,
      },
    },
  ]);
});

test("edição de cliente valida os campos antes de enviar", async ({ page }) => {
  const sent = await openCatalog(page, "/#/atuacao");
  await page.getByRole("button", { name: "Editar Bia Lima" }).click();
  const dialog = page.getByRole("dialog", { name: "Editar cliente" });
  await dialog.getByLabel("Nome").fill("   ");
  await dialog.getByLabel("WhatsApp").fill("8599");
  await dialog.getByLabel("E-mail").fill("sem-arroba");
  await dialog.getByRole("button", { name: "Salvar cliente" }).click();

  await expect(dialog.getByText("Informe o nome do cliente.")).toBeVisible();
  await expect(
    dialog.getByText("Informe um número de WhatsApp válido"),
  ).toBeVisible();
  await expect(dialog.getByText("Informe um e-mail válido.")).toBeVisible();
  expect(sent).toHaveLength(0);

  await dialog.getByRole("button", { name: "Cancelar" }).click();
  await expect(dialog).toHaveCount(0);
  expect(sent).toHaveLength(0);
});

test("falha ao editar cliente mantém o formulário com a mensagem da API", async ({
  page,
}) => {
  const sent = await openCatalog(page, "/#/atuacao", {
    failWrites: { status: 409, mensagem: "Já existe cliente com este e-mail." },
  });
  await page.getByRole("button", { name: "Editar Bia Lima" }).click();
  const dialog = page.getByRole("dialog", { name: "Editar cliente" });
  await dialog.getByLabel("E-mail").fill("caio@synthetic.invalid");
  await dialog.getByRole("button", { name: "Salvar cliente" }).click();

  await expect(dialog.getByRole("alert")).toHaveText(
    "Já existe cliente com este e-mail.",
  );
  await expect(page.getByText("Cliente atualizado.")).toHaveCount(0);
  await expect(
    dialog.getByRole("button", { name: "Salvar cliente" }),
  ).toBeEnabled();
  expect(sent).toHaveLength(1);
});

test("inativa e reativa um cliente pelo formulário de edição", async ({
  page,
}) => {
  const sent = await openCatalog(page, "/#/atuacao");
  const bia = page.locator(".pro-crow").filter({ hasText: "Bia Lima" });
  await expect(
    page.getByRole("link", { name: "Agendar Bia Lima" }),
  ).toBeVisible();
  await expect(bia).not.toContainText("Inativo");

  await page.getByRole("button", { name: "Editar Bia Lima" }).click();
  let dialog = page.getByRole("dialog", { name: "Editar cliente" });
  await dialog.getByLabel("Cliente ativo").uncheck();
  await dialog.getByRole("button", { name: "Salvar cliente" }).click();
  await expect(page.getByText("Cliente atualizado.")).toBeVisible();
  await expect(bia).toContainText("bia@synthetic.invalid · Inativo");
  await expect(
    page.getByRole("link", { name: "Agendar Bia Lima" }),
  ).toHaveCount(0);

  await page.getByRole("button", { name: "Editar Bia Lima" }).click();
  dialog = page.getByRole("dialog", { name: "Editar cliente" });
  await expect(dialog.getByLabel("Cliente ativo")).not.toBeChecked();
  await dialog.getByLabel("Cliente ativo").check();
  await dialog.getByRole("button", { name: "Salvar cliente" }).click();
  await expect(bia).not.toContainText("Inativo");
  await expect(
    page.getByRole("link", { name: "Agendar Bia Lima" }),
  ).toHaveAttribute("href", "#/agenda?cliente=c1");

  const baseBody = {
    name: "Bia Lima",
    email: "bia@synthetic.invalid",
    mobile: "85999990001",
  };
  expect(sent).toEqual([
    {
      method: "PUT",
      path: `${customersPath}/c1`,
      body: { ...baseBody, active: false },
    },
    {
      method: "PUT",
      path: `${customersPath}/c1`,
      body: { ...baseBody, active: true },
    },
  ]);
});

test("cria um serviço convertendo o preço digitado para reais", async ({
  page,
}) => {
  const sent = await openCatalog(page, "/#/servicos");
  await page.getByRole("button", { name: "Novo serviço" }).click();
  const dialog = page.getByRole("dialog", { name: "Novo serviço" });
  await expect(dialog.getByRole("button", { name: "45 min" })).toHaveAttribute(
    "aria-pressed",
    "true",
  );

  await dialog.getByRole("button", { name: "Salvar serviço" }).click();
  await expect(dialog.getByText("Informe o nome do serviço.")).toBeVisible();
  expect(sent).toHaveLength(0);

  await dialog.getByLabel("Nome do serviço").fill("  Escova progressiva  ");
  await dialog.getByRole("button", { name: "1h", exact: true }).click();
  await expect(
    dialog.getByRole("button", { name: "1h", exact: true }),
  ).toHaveAttribute("aria-pressed", "true");
  await expect(dialog.getByLabel("Ou digite em minutos")).toHaveValue("60");
  await dialog.getByLabel("Preço").fill("4590");
  await expect(dialog.getByLabel("Preço")).toHaveValue("45,90");
  await dialog.getByRole("button", { name: "Salvar serviço" }).click();

  await expect(page.getByText("Serviço cadastrado.")).toBeVisible();
  await expect(dialog).toHaveCount(0);
  const row = page
    .locator(".pro-srow")
    .filter({ hasText: "Escova progressiva" });
  await expect(row).toContainText("1h");
  await expect(row).toContainText(/R\$\s45,90/);
  await expect(
    page.getByText("O que você oferece · 3 cadastrados."),
  ).toBeVisible();
  expect(sent).toEqual([
    {
      method: "POST",
      path: servicesPath,
      body: { name: "Escova progressiva", durationMinutes: 60, price: 45.9 },
    },
  ]);
});

test("duração em minutos livres entra no serviço novo", async ({ page }) => {
  const sent = await openCatalog(page, "/#/servicos");
  await page.getByRole("button", { name: "Novo serviço" }).click();
  const dialog = page.getByRole("dialog", { name: "Novo serviço" });
  await dialog.getByLabel("Nome do serviço").fill("Consulta longa");
  await dialog.getByLabel("Ou digite em minutos").fill("75");
  await expect(
    dialog.getByRole("button", { name: "1h 15min" }),
  ).toHaveAttribute("aria-pressed", "true");
  await dialog.getByRole("button", { name: "Salvar serviço" }).click();
  await expect(page.getByText("Serviço cadastrado.")).toBeVisible();
  expect(sent).toEqual([
    {
      method: "POST",
      path: servicesPath,
      body: { name: "Consulta longa", durationMinutes: 75, price: 0 },
    },
  ]);
});

test("edita um serviço e envia nome, duração, preço e disponibilidade", async ({
  page,
}) => {
  const sent = await openCatalog(page, "/#/servicos");
  await page
    .locator(".pro-srow")
    .filter({ hasText: "Corte" })
    .getByRole("button", { name: "Editar" })
    .click();
  const dialog = page.getByRole("dialog", { name: "Editar serviço" });
  await expect(dialog.getByLabel("Nome do serviço")).toHaveValue("Corte");
  await expect(dialog.getByRole("button", { name: "30 min" })).toHaveAttribute(
    "aria-pressed",
    "true",
  );
  await expect(dialog.getByLabel("Preço")).toHaveValue("50,00");
  await expect(dialog.getByLabel("Disponível para agendar")).toBeChecked();

  await dialog.getByLabel("Nome do serviço").fill("Corte masculino");
  await dialog.getByRole("button", { name: "45 min" }).click();
  await dialog.getByLabel("Preço").fill("5575");
  await dialog.getByRole("button", { name: "Salvar serviço" }).click();

  await expect(page.getByText("Serviço atualizado.")).toBeVisible();
  const row = page.locator(".pro-srow").filter({ hasText: "Corte masculino" });
  await expect(row).toContainText("45 min");
  await expect(row).toContainText(/R\$\s55,75/);
  expect(sent).toEqual([
    {
      method: "PUT",
      path: `${servicesPath}/s1`,
      body: {
        name: "Corte masculino",
        durationMinutes: 45,
        price: 55.75,
        active: true,
      },
    },
  ]);
});

test("desativa e reativa um serviço pelo interruptor da lista", async ({
  page,
}) => {
  const sent = await openCatalog(page, "/#/servicos");
  const corte = page.locator(".pro-srow").filter({ hasText: "Corte" });
  const henna = page.locator(".pro-srow").filter({ hasText: "Henna" });
  await expect(corte.getByRole("switch")).toHaveAttribute(
    "aria-checked",
    "true",
  );
  await expect(corte.getByRole("switch")).toHaveText("Disponível para agendar");
  await expect(henna.getByRole("switch")).toHaveAttribute(
    "aria-checked",
    "false",
  );
  await expect(henna.getByRole("switch")).toHaveText("Indisponível");

  await corte.getByRole("switch").click();
  await expect(
    page.getByText("Corte não aparece mais para agendar."),
  ).toBeVisible();
  await expect(corte.getByRole("switch")).toHaveAttribute(
    "aria-checked",
    "false",
  );
  await expect(corte.getByRole("switch")).toHaveText("Indisponível");

  await henna.getByRole("switch").click();
  await expect(
    page.getByText("Henna voltou a aparecer para agendar."),
  ).toBeVisible();
  await expect(henna.getByRole("switch")).toHaveAttribute(
    "aria-checked",
    "true",
  );
  await expect(henna.getByRole("switch")).toHaveText("Disponível para agendar");

  expect(sent).toEqual([
    {
      method: "PUT",
      path: `${servicesPath}/s1`,
      body: { name: "Corte", durationMinutes: 30, price: 50, active: false },
    },
    {
      method: "PUT",
      path: `${servicesPath}/s2`,
      body: { name: "Henna", durationMinutes: 90, price: 120, active: true },
    },
  ]);
});

test("falha ao alternar a disponibilidade mostra o erro e mantém o estado", async ({
  page,
}) => {
  const sent = await openCatalog(page, "/#/servicos", {
    failWrites: { status: 422, mensagem: "Serviço com atendimentos futuros." },
  });
  const corte = page.locator(".pro-srow").filter({ hasText: "Corte" });
  await corte.getByRole("switch").click();
  await expect(page.getByRole("alert")).toHaveText(
    "Serviço com atendimentos futuros.",
  );
  await expect(corte.getByRole("switch")).toHaveAttribute(
    "aria-checked",
    "true",
  );
  await expect(
    page.getByText("Corte não aparece mais para agendar."),
  ).toHaveCount(0);
  expect(sent).toHaveLength(1);
});

test("clientes e serviços vazios mostram o convite para cadastrar", async ({
  page,
}) => {
  await openCatalog(page, "/#/atuacao", { customers: [], services: [] });
  await expect(
    page.getByText(
      "Nenhum cliente ainda. Cadastre o primeiro para começar a agendar.",
    ),
  ).toBeVisible();
  await page.goto("/#/servicos");
  await expect(
    page.getByText(
      "Nenhum serviço ainda. Cadastre o primeiro para poder marcar atendimentos.",
    ),
  ).toBeVisible();
});
