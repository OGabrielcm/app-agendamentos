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
const folder = path.resolve(
  process.env.QA_EVIDENCE_DIR ||
    "../work/qa/evolution-20260908-1958/evidencias",
);
async function login(page: Page, role: "staff" | "provider") {
  await page.goto(env.uiUrl);
  await page
    .getByLabel("E-mail", { exact: true })
    .fill(env.accounts[role].email);
  await page
    .getByLabel("Senha", { exact: true })
    .fill(env.accounts[role].password);
  const pending = page.waitForResponse(
    (r) => r.url() === env.apiUrl + "/api/auth/login",
  );
  await page
    .getByRole("button", { name: "Entrar na agenda", exact: true })
    .click();
  const response = await pending;
  expect(response.status()).toBe(200);
  await expect(
    page.getByRole("heading", {
      name: role === "staff" ? "Agenda do dia" : "Minha agenda",
      exact: true,
    }),
  ).toBeVisible();
  return (await response.json()).accessToken as string;
}
function sql(query: string) {
  if (!env.container.startsWith("agendamentos-ui-qa-"))
    throw new Error("Banco fora do QA");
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
test("E3 — semana, filtros, histórico e escopo do prestador", async ({
  page,
  request,
  browser,
}) => {
  fs.mkdirSync(folder, { recursive: true });
  const token = await login(page, "staff");
  const headers = { Authorization: "Bearer " + token };
  await page.getByLabel("Data da agenda", { exact: true }).fill(env.seedDate);
  await expect(
    page.getByLabel("Lista de agendamentos", { exact: true }),
  ).toContainText("Cliente reservado QA");
  const weekPromise = page.waitForResponse((r) =>
    r.url().includes("/api/agendamentos/periodo?"),
  );
  await page.getByRole("button", { name: "Semana", exact: true }).click();
  const response = await weekPromise;
  expect(response.status()).toBe(200);
  const week = await response.json();
  await expect(
    page.getByRole("heading", { name: "Agenda da semana", exact: true }),
  ).toBeVisible();
  const calendar = page.getByLabel("Agenda semanal", { exact: true });
  await expect(calendar.locator(".week-day")).toHaveCount(7);
  await expect(calendar.locator(".week-booking")).toHaveCount(
    week.agendamentos.length,
  );
  await expect(calendar).toContainText("Cliente reservado QA");
  await expect(calendar).toContainText("Cliente de outro profissional");
  const own = week.agendamentos.find(
    (x: { clienteNome: string }) => x.clienteNome === "Cliente reservado QA",
  );
  expect(own).toBeTruthy();
  await page.screenshot({
    path: path.join(folder, "tmp-e3-semana.png"),
    fullPage: true,
    animations: "disabled",
  });
  await page
    .getByRole("combobox", { name: "Filtrar por prestador", exact: true })
    .selectOption(env.providerId);
  await expect(
    calendar.getByText("Cliente de outro profissional", { exact: true }),
  ).toHaveCount(0);
  await expect(calendar).toContainText("Cliente reservado QA");
  await page.setViewportSize({ width: 390, height: 844 });
  expect(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= innerWidth,
    ),
  ).toBe(true);
  const axe = await new AxeBuilder({ page }).analyze();
  expect(axe.violations).toEqual([]);
  await page.screenshot({
    path: path.join(folder, "tmp-e3-semana-movel.png"),
    fullPage: true,
    animations: "disabled",
  });
  await page.setViewportSize({ width: 1440, height: 1000 });
  const historyId = crypto.randomUUID();
  const previous = new Date(env.seedDate + "T12:00:00Z");
  previous.setUTCDate(previous.getUTCDate() - 2);
  for (const id of [own.clienteId, own.servicoId, own.prestadorId, historyId])
    expect(id).toMatch(/^[a-f0-9-]{36}$/);
  sql(
    `INSERT INTO "Agendamentos" ("Id","ClienteId","ServicoId","PrestadorId","Data","HoraInicio","HoraFim","Status") VALUES ('${historyId}','${own.clienteId}','${own.servicoId}','${own.prestadorId}','${previous.toISOString().slice(0, 10)}','08:00','08:30','Cancelado')`,
  );
  await page.getByRole("link", { name: "Clientes", exact: true }).click();
  await page
    .getByRole("button", {
      name: "Atendimentos de Cliente reservado QA",
      exact: true,
    })
    .click();
  const dialog = page.getByRole("dialog");
  await expect(dialog).toContainText("Próximos e em andamento");
  await expect(dialog).toContainText("Agendado");
  const historical = page.waitForResponse((r) =>
    r
      .url()
      .includes(`/api/clientes/${own.clienteId}/agendamentos?proximos=false`),
  );
  await dialog.getByRole("button", { name: "Histórico", exact: true }).click();
  expect((await historical).status()).toBe(200);
  await expect(dialog).toContainText("Cancelado");
  await expect(
    dialog.getByRole("button", { name: "Cancelar agendamento", exact: true }),
  ).toHaveCount(0);
  expect(
    sql(`SELECT "Status" FROM "Agendamentos" WHERE "Id"='${historyId}'`),
  ).toBe("Cancelado");
  expect(
    (await new AxeBuilder({ page }).include("dialog").analyze()).violations,
  ).toEqual([]);
  await dialog.screenshot({
    path: path.join(folder, "tmp-e3-historico.png"),
    animations: "disabled",
  });
  await dialog
    .getByRole("button", { name: "Fechar histórico", exact: true })
    .click();
  const providerContext = await browser.newContext();
  const provider = await providerContext.newPage();
  const providerToken = await login(provider, "provider");
  await provider
    .getByLabel("Data da agenda", { exact: true })
    .fill(env.seedDate);
  await provider.getByRole("button", { name: "Semana", exact: true }).click();
  await expect(
    provider.getByLabel("Agenda semanal", { exact: true }),
  ).toContainText("Cliente reservado QA");
  await expect(
    provider.getByText("Cliente de outro profissional", { exact: true }),
  ).toHaveCount(0);
  await expect(
    provider.getByRole("link", { name: "Clientes", exact: true }),
  ).toHaveCount(0);
  const denied = await request.get(
    `${env.apiUrl}/api/agendamentos/periodo?inicio=${week.inicio}&fim=${week.fim}&prestadorId=${env.otherProviderId}`,
    { headers: { Authorization: "Bearer " + providerToken } },
  );
  expect(denied.status()).toBe(403);
  const positive = await request.get(
    `${env.apiUrl}/api/agendamentos/periodo?inicio=${week.inicio}&fim=${week.fim}&prestadorId=${env.otherProviderId}`,
    { headers },
  );
  expect(positive.status()).toBe(200);
  expect((await positive.json()).agendamentos.length).toBeGreaterThan(0);
  await providerContext.close();
  fs.writeFileSync(
    path.join(folder, `e3-flow-${historyId}.json`),
    JSON.stringify(
      {
        weekStart: week.inicio,
        weekEnd: week.fim,
        initialAppointments: week.agendamentos.length,
        historicalId: historyId,
        historyStatus: "Cancelado",
        providerIsolation: true,
        axeViolations: axe.violations,
        residual: "Registro histórico cancelado de QA preservado.",
      },
      null,
      2,
    ),
  );
});
