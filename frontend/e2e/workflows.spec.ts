import { test, expect, type Page } from "@playwright/test";
import AxeBuilder from "@axe-core/playwright";
import fs from "node:fs";
import path from "node:path";
import { execFileSync } from "node:child_process";
const env = JSON.parse(
  fs.readFileSync(
    process.env.QA_ENV_FILE || path.resolve("../work/ui-qa/environment.json"),
    "utf8",
  ),
);
const evidence = path.resolve(
  process.env.QA_EVIDENCE_DIR || "../work/qa/ui-mvp-20260908/evidencias",
);
fs.mkdirSync(evidence, { recursive: true });
const run = Date.now().toString(36);
function sql(query: string) {
  if (!env.container.startsWith("agendamentos-ui-qa-"))
    throw new Error("Banco não pertence ao QA");
  return execFileSync(
    "docker",
    [
      "exec",
      env.container,
      "psql",
      "-U",
      "agendamentos",
      "-d",
      "agendamentos",
      "-Atc",
      query,
    ],
    { encoding: "utf8" },
  ).trim();
}
function status(id: string) {
  if (!/^[a-f0-9-]{36}$/.test(id)) throw new Error("ID inválido");
  return sql(`SELECT "Status" FROM "Agendamentos" WHERE "Id"='${id}'`);
}
async function login(page: Page, role: "staff" | "provider" = "staff") {
  await page.goto("/");
  await page
    .getByLabel("E-mail", { exact: true })
    .fill(env.accounts[role].email);
  await page
    .getByLabel("Senha", { exact: true })
    .fill(env.accounts[role].password);
  const promise = page.waitForResponse(
    (r) =>
      r.url() === env.apiUrl + "/api/auth/login" &&
      r.request().method() === "POST",
  );
  await page
    .getByRole("button", { name: "Entrar na agenda", exact: true })
    .click();
  const response = await promise;
  expect(response.status()).toBe(200);
  await expect(
    page.getByRole("heading", {
      name: role === "staff" ? "Agenda do dia" : "Minha agenda",
      exact: true,
    }),
  ).toBeVisible();
  return (await response.json()).accessToken as string;
}
async function save(
  page: Page,
  route: string,
  method: string,
  action: () => Promise<void>,
  expected = 201,
) {
  const promise = page.waitForResponse(
    (r) => r.url() === env.apiUrl + route && r.request().method() === method,
  );
  await action();
  const res = await promise;
  expect(res.status()).toBe(expected);
  return res.json();
}
async function nav(page: Page, name: string) {
  await page.getByRole("link", { name, exact: true }).click();
  await expect(page.getByRole("heading", { name, exact: true })).toBeVisible();
}
test("UI01 — prestador isolado e escrita recusada", async ({
  page,
  request,
}) => {
  const token = await login(page, "provider");
  await page.getByLabel("Data da agenda", { exact: true }).fill(env.seedDate);
  await expect(
    page
      .getByLabel("Lista de agendamentos", { exact: true })
      .getByRole("heading", { name: "Cliente reservado QA", exact: true }),
  ).toBeVisible();
  await expect(
    page.getByText("Cliente de outro profissional", { exact: true }),
  ).toHaveCount(0);
  await expect(
    page.getByRole("link", { name: "Clientes", exact: true }),
  ).toHaveCount(0);
  await expect(
    page.getByRole("button", { name: "Novo agendamento", exact: true }),
  ).toHaveCount(0);
  const name = "Bloqueado QA " + run;
  expect(sql(`SELECT count(*) FROM "Clientes" WHERE "Nome"='${name}'`)).toBe(
    "0",
  );
  const denied = await request.post(env.apiUrl + "/api/clientes", {
    headers: { Authorization: "Bearer " + token },
    data: { nome: name, telefone: "000000000", ativo: true },
  });
  expect(denied.status()).toBe(403);
  expect((await denied.json()).codigo).toBe("ACESSO_NEGADO");
  expect(sql(`SELECT count(*) FROM "Clientes" WHERE "Nome"='${name}'`)).toBe(
    "0",
  );
  expect(
    Number(
      sql(
        `SELECT count(*) FROM "Clientes" WHERE "Nome"='Cliente reservado QA'`,
      ),
    ),
  ).toBeGreaterThan(0);
  const other = await request.get(
    `${env.apiUrl}/api/agendamentos?data=${env.seedDate}&prestadorId=${env.otherProviderId}`,
    { headers: { Authorization: "Bearer " + token } },
  );
  expect(other.status()).toBe(403);
  await page.screenshot({
    path: path.join(evidence, `tmp-provider-${run}.png`),
    fullPage: true,
    animations: "disabled",
  });
});
test("UI02–UI05 — fluxo completo, conflito e sessão", async ({
  page,
  request,
}) => {
  const errors: string[] = [];
  page.on("pageerror", (e) => errors.push(e.message));
  const token = await login(page);
  const clientName = "Cliente interface " + run;
  const serviceName = "Consulta interface " + run;
  await nav(page, "Clientes");
  await page.getByRole("button", { name: "Novo cliente", exact: true }).click();
  let dialog = page.getByRole("dialog");
  await dialog.getByLabel("Nome", { exact: true }).fill(clientName);
  await dialog.getByLabel("Telefone", { exact: true }).fill("85999990000");
  const customer = await save(page, "/api/clientes", "POST", () =>
    dialog
      .getByRole("button", { name: "Salvar cadastro", exact: true })
      .click(),
  );
  await expect(dialog).toHaveCount(0);
  await expect(
    page.getByRole("heading", { name: clientName, exact: true }),
  ).toBeVisible();
  await nav(page, "Serviços");
  await page.getByRole("button", { name: "Novo serviço", exact: true }).click();
  dialog = page.getByRole("dialog");
  await dialog.getByLabel("Nome", { exact: true }).fill(serviceName);
  await dialog.getByLabel("Duração (minutos)", { exact: true }).fill("30");
  const service = await save(page, "/api/servicos", "POST", () =>
    dialog
      .getByRole("button", { name: "Salvar cadastro", exact: true })
      .click(),
  );
  await expect(dialog).toHaveCount(0);
  await nav(page, "Disponibilidade");
  await page
    .getByRole("combobox", { name: "Serviço", exact: true })
    .selectOption(service.id);
  const day = new Date(env.seedDate + "T12:00:00Z").getUTCDay();
  const days = [
    "Domingo",
    "Segunda",
    "Terca",
    "Quarta",
    "Quinta",
    "Sexta",
    "Sabado",
  ];
  const labels = [
    "Domingo",
    "Segunda-feira",
    "Terça-feira",
    "Quarta-feira",
    "Quinta-feira",
    "Sexta-feira",
    "Sábado",
  ];
  await page.getByLabel("Ativo " + labels[day], { exact: true }).check();
  await page
    .getByLabel("Abertura " + labels[day], { exact: true })
    .fill("08:00");
  await page
    .getByLabel("Fechamento " + labels[day], { exact: true })
    .fill("12:00");
  const windowRoute = `/api/servicos/${service.id}/disponibilidades/${days[day]}`;
  await save(
    page,
    windowRoute,
    "PUT",
    () =>
      page
        .getByRole("button", { name: "Salvar " + labels[day], exact: true })
        .click(),
    200,
  );
  await page.getByRole("link", { name: "Agenda", exact: true }).click();
  await page.getByLabel("Data da agenda", { exact: true }).fill(env.seedDate);
  await page
    .getByRole("button", { name: "Novo agendamento", exact: true })
    .click();
  dialog = page.getByRole("dialog");
  await dialog
    .getByRole("combobox", { name: "Cliente", exact: true })
    .selectOption(customer.id);
  await dialog
    .getByRole("combobox", { name: "Serviço", exact: true })
    .selectOption(service.id);
  await dialog.getByRole("button", { name: "Continuar", exact: true }).click();
  await dialog
    .getByLabel("Data do atendimento", { exact: true })
    .fill(env.seedDate);
  await dialog.getByRole("button", { name: /^08:00/ }).click();
  const blockResponse = await request.post(env.apiUrl + "/api/agendamentos", {
    headers: { Authorization: "Bearer " + token },
    data: {
      clienteId: customer.id,
      servicoId: service.id,
      data: env.seedDate,
      horaInicio: "08:00",
    },
  });
  expect(blockResponse.status()).toBe(201);
  const blocker = await blockResponse.json();
  await dialog.getByRole("button", { name: "Continuar", exact: true }).click();
  const collision = page.waitForResponse(
    (r) =>
      r.url() === env.apiUrl + "/api/agendamentos" &&
      r.request().method() === "POST",
  );
  await dialog
    .getByRole("button", { name: "Confirmar agendamento", exact: true })
    .click();
  expect((await collision).status()).toBe(409);
  await expect(dialog.getByRole("alert")).toContainText("Atualizamos a lista");
  await expect(dialog.getByRole("button", { name: /^08:00/ })).toHaveCount(0);
  await dialog.getByRole("button", { name: /^09:00/ }).click();
  await dialog.getByRole("button", { name: "Continuar", exact: true }).click();
  const booking = await save(page, "/api/agendamentos", "POST", () =>
    dialog
      .getByRole("button", { name: "Confirmar agendamento", exact: true })
      .click(),
  );
  expect(status(booking.id)).toBe("Agendado");
  await expect(dialog).toHaveCount(0);
  await page
    .getByRole("button", {
      name: `Ver detalhes de ${clientName} às 09:00`,
      exact: true,
    })
    .click();
  await page
    .getByRole("dialog")
    .getByRole("button", { name: "Reagendar", exact: true })
    .click();
  dialog = page.getByRole("dialog");
  await dialog.getByRole("button", { name: /^10:00/ }).click();
  await dialog.getByRole("button", { name: "Continuar", exact: true }).click();
  const replacement = await save(
    page,
    `/api/agendamentos/${booking.id}/reagendar`,
    "PUT",
    () =>
      dialog
        .getByRole("button", { name: "Confirmar reagendamento", exact: true })
        .click(),
    200,
  );
  expect(status(booking.id)).toBe("Cancelado");
  expect(status(replacement.novoAgendamento.id)).toBe("Agendado");
  await page
    .getByRole("button", {
      name: `Ver detalhes de ${clientName} às 10:00`,
      exact: true,
    })
    .click();
  dialog = page.getByRole("dialog");
  await expect(
    dialog.getByRole("button", { name: "Concluir atendimento", exact: true }),
  ).toBeDisabled();
  await dialog
    .getByRole("button", { name: "Cancelar agendamento", exact: true })
    .click();
  await save(
    page,
    `/api/agendamentos/${replacement.novoAgendamento.id}/cancelar`,
    "PUT",
    () =>
      dialog
        .getByRole("button", { name: "Confirmar cancelamento", exact: true })
        .click(),
    200,
  );
  expect(status(replacement.novoAgendamento.id)).toBe("Cancelado");
  await page.screenshot({
    path: path.join(evidence, `tmp-agenda-${run}.png`),
    fullPage: true,
    animations: "disabled",
  });
  await nav(page, "Disponibilidade");
  await page
    .getByRole("combobox", { name: "Serviço", exact: true })
    .selectOption(service.id);
  await page.getByLabel("Ativo " + labels[day], { exact: true }).uncheck();
  await page
    .getByRole("button", { name: "Salvar " + labels[day], exact: true })
    .click();
  dialog = page.getByRole("dialog", {
    name: "Alterar a janela de atendimento?",
  });
  await save(
    page,
    windowRoute,
    "PUT",
    () =>
      dialog
        .getByRole("button", { name: "Confirmar alteração", exact: true })
        .click(),
    200,
  );
  await expect(
    page.getByRole("region", { name: "Agendamentos cancelados" }),
  ).toContainText(clientName);
  expect(status(blocker.id)).toBe("Cancelado");
  const download = page.waitForEvent("download");
  await page.getByRole("button", { name: "Baixar lista", exact: true }).click();
  await (await download).saveAs(path.join(evidence, `cancelados-${run}.csv`));
  await page.screenshot({
    path: path.join(evidence, `tmp-cancelamentos-${run}.png`),
    fullPage: true,
    animations: "disabled",
  });
  expect(
    await page.evaluate(() => [localStorage.length, sessionStorage.length]),
  ).toEqual([0, 0]);
  await page.reload();
  await expect(
    page.getByRole("heading", { name: "Disponibilidade", exact: true }),
  ).toBeVisible();
  await expect(
    page.getByRole("button", { name: "Entrar na agenda", exact: true }),
  ).toHaveCount(0);
  expect(await page.evaluate(() => document.cookie)).toBe("");
  await page.getByRole("button", { name: "Sair", exact: true }).click();
  await expect(
    page.getByText("Você saiu com segurança.", { exact: true }),
  ).toBeVisible();
  expect(
    (
      await request.get(env.apiUrl + "/api/clientes", {
        headers: { Authorization: "Bearer " + token },
      })
    ).status(),
  ).toBe(401);
  await page.reload();
  await expect(
    page.getByRole("button", { name: "Entrar na agenda", exact: true }),
  ).toBeVisible();
  expect(errors).toEqual([]);
  fs.writeFileSync(
    path.join(evidence, `dados-ui-${run}.json`),
    JSON.stringify(
      {
        customer: customer.id,
        service: service.id,
        bookings: [blocker.id, booking.id, replacement.novoAgendamento.id],
        observedStatuses: [
          status(blocker.id),
          status(booking.id),
          status(replacement.novoAgendamento.id),
        ],
      },
      null,
      2,
    ),
  );
});
test("UI06 — celular, teclado, acessibilidade e menu em notebook", async ({
  page,
}) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await login(page);
  await page.getByLabel("Data da agenda", { exact: true }).fill(env.seedDate);
  await expect(
    page
      .getByLabel("Lista de agendamentos", { exact: true })
      .getByRole("heading", { name: "Cliente reservado QA", exact: true }),
  ).toBeVisible();
  expect(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= window.innerWidth,
    ),
  ).toBe(true);
  await page.screenshot({
    path: path.join(evidence, `tmp-mobile-${run}.png`),
    fullPage: true,
    animations: "disabled",
  });
  await nav(page, "Clientes");
  await page.getByRole("button", { name: "Novo cliente", exact: true }).click();
  const dialog = page.getByRole("dialog");
  await expect(dialog.getByLabel("Nome", { exact: true })).toBeFocused();
  await page.screenshot({
    path: path.join(evidence, `tmp-modal-mobile-${run}.png`),
    fullPage: true,
    animations: "disabled",
  });
  await page.keyboard.press("Escape");
  await expect(dialog).toHaveCount(0);
  const axe = await new AxeBuilder({ page })
    .withTags(["wcag2a", "wcag2aa", "wcag21aa"])
    .analyze();
  fs.writeFileSync(
    path.join(evidence, `axe-${run}.json`),
    JSON.stringify(
      axe.violations.map((x) => ({
        id: x.id,
        impact: x.impact,
        nodes: x.nodes.map((n) => ({
          target: n.target,
          summary: n.failureSummary,
        })),
      })),
      null,
      2,
    ),
  );
  expect(axe.violations.map((x) => x.id)).toEqual([]);
  await page.setViewportSize({ width: 1280, height: 720 });
  await page.getByRole("link", { name: "Calendário v2", exact: true }).click();
  await expect(page).toHaveURL(/#\/agenda-v2$/);
  await expect(
    page.getByRole("heading", { name: "Calendário de atendimentos" }),
  ).toBeVisible();
  const logout = page.getByRole("button", { name: "Sair", exact: true });
  await logout.scrollIntoViewIfNeeded();
  await expect(logout).toBeInViewport();
  await logout.click();
  await expect(
    page.getByRole("button", { name: "Entrar na agenda" }),
  ).toBeVisible();
});

test("UI07 — prestador obrigatório, restrições de edição e conclusão", async ({
  page,
  request,
}) => {
  const token = await login(page);
  const professionalName = "Profissional interface " + run;
  await nav(page, "Prestadores");
  await page
    .getByRole("button", { name: "Novo prestador", exact: true })
    .click();
  let dialog = page.getByRole("dialog");
  await dialog.getByLabel("Nome", { exact: true }).fill(professionalName);
  const provider = await save(page, "/api/prestadores", "POST", () =>
    dialog
      .getByRole("button", { name: "Salvar cadastro", exact: true })
      .click(),
  );
  const headers = { Authorization: "Bearer " + token };
  const customerResponse = await request.post(env.apiUrl + "/api/clientes", {
    headers,
    data: { nome: "Cliente com prestador " + run, telefone: "000000000" },
  });
  expect(customerResponse.status()).toBe(201);
  const customer = await customerResponse.json();
  const serviceResponse = await request.post(env.apiUrl + "/api/servicos", {
    headers,
    data: {
      nome: "Serviço profissional " + run,
      duracaoMinutos: 30,
      requerPrestador: false,
    },
  });
  expect(serviceResponse.status()).toBe(201);
  const service = await serviceResponse.json();
  await nav(page, "Serviços");
  await page
    .getByRole("button", { name: "Editar " + service.nome, exact: true })
    .click();
  dialog = page.getByRole("dialog");
  await dialog
    .getByLabel("Este serviço exige um prestador", { exact: true })
    .check();
  await save(
    page,
    `/api/servicos/${service.id}`,
    "PUT",
    () =>
      dialog
        .getByRole("button", { name: "Salvar cadastro", exact: true })
        .click(),
    200,
  );
  const day = [
    "Domingo",
    "Segunda",
    "Terca",
    "Quarta",
    "Quinta",
    "Sexta",
    "Sabado",
  ][new Date(env.seedDate + "T12:00:00Z").getUTCDay()];
  expect(
    (
      await request.put(
        `${env.apiUrl}/api/servicos/${service.id}/disponibilidades/${day}`,
        {
          headers,
          data: {
            horarioAbertura: "08:00",
            horarioFechamento: "18:00",
            ativo: true,
          },
        },
      )
    ).status(),
  ).toBe(200);
  await page.getByRole("link", { name: "Agenda", exact: true }).click();
  await page.getByLabel("Data da agenda", { exact: true }).fill(env.seedDate);
  await page
    .getByRole("button", { name: "Novo agendamento", exact: true })
    .click();
  dialog = page.getByRole("dialog");
  await dialog
    .getByRole("combobox", { name: "Cliente", exact: true })
    .selectOption(customer.id);
  await dialog
    .getByRole("combobox", { name: "Serviço", exact: true })
    .selectOption(service.id);
  await expect(
    dialog.getByRole("button", { name: "Continuar", exact: true }),
  ).toBeDisabled();
  await dialog
    .getByRole("combobox", { name: "Prestador", exact: true })
    .selectOption(provider.id);
  await dialog.getByRole("button", { name: "Continuar", exact: true }).click();
  await dialog.getByRole("button", { name: /^11:00/ }).click();
  await dialog.getByRole("button", { name: "Continuar", exact: true }).click();
  const booking = await save(page, "/api/agendamentos", "POST", () =>
    dialog
      .getByRole("button", { name: "Confirmar agendamento", exact: true })
      .click(),
  );
  expect(
    sql(`SELECT "PrestadorId" FROM "Agendamentos" WHERE "Id"='${booking.id}'`),
  ).toBe(provider.id);
  await nav(page, "Prestadores");
  await page
    .getByRole("button", { name: "Editar " + professionalName, exact: true })
    .click();
  dialog = page.getByRole("dialog");
  await dialog.getByLabel("Cadastro ativo", { exact: true }).uncheck();
  await save(
    page,
    `/api/prestadores/${provider.id}`,
    "PUT",
    () =>
      dialog
        .getByRole("button", { name: "Salvar cadastro", exact: true })
        .click(),
    409,
  );
  await expect(dialog.getByRole("alert")).toContainText("agendamentos futuros");
  expect(
    sql(`SELECT "Ativo" FROM "Prestadores" WHERE "Id"='${provider.id}'`),
  ).toBe("t");
  await dialog.getByRole("button", { name: "Fechar", exact: true }).click();
  await nav(page, "Serviços");
  await page
    .getByRole("button", { name: "Editar " + service.nome, exact: true })
    .click();
  dialog = page.getByRole("dialog");
  await dialog.getByLabel("Duração (minutos)", { exact: true }).fill("60");
  await save(
    page,
    `/api/servicos/${service.id}`,
    "PUT",
    () =>
      dialog
        .getByRole("button", { name: "Salvar cadastro", exact: true })
        .click(),
    409,
  );
  await expect(dialog.getByRole("alert")).toContainText("agendamentos futuros");
  await dialog.getByRole("button", { name: "Fechar", exact: true }).click();
  const historical = crypto.randomUUID();
  const previous = new Date(env.seedDate + "T12:00:00Z");
  previous.setUTCDate(previous.getUTCDate() - 2);
  const previousDay = previous.toISOString().slice(0, 10);
  sql(
    `INSERT INTO "Agendamentos" ("Id","ClienteId","ServicoId","PrestadorId","Data","HoraInicio","HoraFim","Status") VALUES ('${historical}','${customer.id}','${service.id}','${provider.id}','${previousDay}','08:00','08:30','Agendado')`,
  );
  await page.getByRole("link", { name: "Agenda", exact: true }).click();
  await page.getByLabel("Data da agenda", { exact: true }).fill(previousDay);
  await page
    .getByRole("button", {
      name: `Ver detalhes de ${customer.nome} às 08:00`,
      exact: true,
    })
    .click();
  dialog = page.getByRole("dialog");
  await dialog
    .getByRole("button", { name: "Concluir atendimento", exact: true })
    .click();
  await save(
    page,
    `/api/agendamentos/${historical}/concluir`,
    "PUT",
    () =>
      dialog
        .getByRole("button", { name: "Confirmar conclusão", exact: true })
        .click(),
    200,
  );
  expect(status(historical)).toBe("Concluido");
  await page
    .getByRole("button", {
      name: `Ver detalhes de ${customer.nome} às 08:00`,
      exact: true,
    })
    .click();
  dialog = page.getByRole("dialog");
  await expect(
    dialog.getByRole("button", { name: "Reagendar", exact: true }),
  ).toHaveCount(0);
  await expect(
    dialog.getByRole("button", { name: "Cancelar agendamento", exact: true }),
  ).toHaveCount(0);
  await page.screenshot({
    path: path.join(evidence, `tmp-concluido-${run}.png`),
    fullPage: true,
    animations: "disabled",
  });
});

test("UI08 — expiração automática encerra a sessão", async ({ page }) => {
  await page.clock.install({ time: new Date() });
  await login(page);
  await page.clock.fastForward(4 * 60 * 60 * 1000 + 60000);
  await expect(
    page.getByRole("button", { name: "Entrar na agenda", exact: true }),
  ).toBeVisible();
  await expect(
    page.getByText("Sua sessão expirou. Entre novamente para continuar.", {
      exact: true,
    }),
  ).toBeVisible();
  await expect(
    page.getByRole("heading", { name: "Agenda do dia", exact: true }),
  ).toHaveCount(0);
});

test("UI09 — resultado desconhecido não gera sucesso nem repetição cega", async ({
  page,
}) => {
  await login(page);
  await nav(page, "Clientes");
  const name = "Resposta interrompida " + run;
  let writes = 0;
  await page.route(env.apiUrl + "/api/clientes", async (route) => {
    if (route.request().method() !== "POST") {
      await route.continue();
      return;
    }
    writes++;
    const response = await route.fetch();
    expect(response.status()).toBe(201);
    await route.fulfill({ response, body: "{resposta interrompida" });
  });
  await page.getByRole("button", { name: "Novo cliente", exact: true }).click();
  const dialog = page.getByRole("dialog");
  await dialog.getByLabel("Nome", { exact: true }).fill(name);
  await dialog.getByLabel("Telefone", { exact: true }).fill("000000000");
  await dialog
    .getByRole("button", { name: "Salvar cadastro", exact: true })
    .click();
  await expect(dialog.getByRole("alert")).toContainText(
    "Não conseguimos confirmar",
  );
  await expect(
    dialog.getByRole("button", { name: "Salvar cadastro", exact: true }),
  ).toBeDisabled();
  expect(writes).toBe(1);
  expect(sql(`SELECT count(*) FROM "Clientes" WHERE "Nome"='${name}'`)).toBe(
    "1",
  );
  await dialog
    .getByRole("button", { name: "Conferir cadastros", exact: true })
    .click();
  await expect(page.getByRole("heading", { name, exact: true })).toBeVisible();
  expect(writes).toBe(1);
});
