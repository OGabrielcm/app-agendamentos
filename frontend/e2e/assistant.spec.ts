import { test, expect } from "@playwright/test";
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
function sql(query: string) {
  if (!env.container.startsWith("agendamentos-ui-qa-"))
    throw new Error("Banco não é QA");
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

test("IA02–IA05 — assistente real, confirmação, falha recuperável e perfil", async ({
  page,
  request,
  browser,
}) => {
  test.skip(
    process.env.QA_REAL_AI !== "1",
    "Exige modelo Ollama local real; executar separadamente do CI sem modelo.",
  );
  test.setTimeout(240000);
  fs.mkdirSync(folder, { recursive: true });
  const credentials = env.accounts.staff;
  const login = await request.post(env.apiUrl + "/api/auth/login", {
    data: { email: credentials.email, senha: credentials.password },
  });
  expect(login.status()).toBe(200);
  const token = (await login.json()).accessToken;
  const headers = { Authorization: "Bearer " + token };
  const status = await request.get(env.apiUrl + "/api/assistente/status", {
    headers,
  });
  expect(status.status()).toBe(200);
  expect(await status.json()).toEqual({ disponivel: true, modo: "local" });
  async function catalog(route: string, nome: string, extra = {}) {
    const listed = await request.get(env.apiUrl + route, { headers });
    expect(listed.status()).toBe(200);
    const matches = (await listed.json()).filter(
      (x: { nome: string }) => x.nome === nome,
    );
    expect(matches.length).toBeLessThanOrEqual(1);
    if (matches.length) return matches[0];
    const saved = await request.post(env.apiUrl + route, {
      headers,
      data: { nome, ...extra },
    });
    expect(saved.status()).toBe(201);
    return saved.json();
  }
  const customer = await catalog("/api/clientes", "Maria Assistente", {
    telefone: "000000000",
  });
  const provider = await catalog("/api/prestadores", "João Assistente");
  const service = await catalog("/api/servicos", "Corte Assistente", {
    duracaoMinutos: 30,
    requerPrestador: true,
  });
  const date = env.seedDate;
  const weekday = [
    "Domingo",
    "Segunda",
    "Terca",
    "Quarta",
    "Quinta",
    "Sexta",
    "Sabado",
  ][new Date(date + "T12:00:00Z").getUTCDay()];
  const window = await request.put(
    `${env.apiUrl}/api/servicos/${service.id}/disponibilidades/${weekday}`,
    {
      headers,
      data: {
        horarioAbertura: "14:00",
        horarioFechamento: "18:00",
        ativo: true,
      },
    },
  );
  expect(window.status()).toBe(200);
  const initialCount = sql('SELECT count(*) FROM "Agendamentos"');
  const errors: string[] = [];
  page.on("pageerror", (e) => errors.push(e.message));
  await page.goto("/");
  await page.getByLabel("E-mail", { exact: true }).fill(credentials.email);
  await page.getByLabel("Senha", { exact: true }).fill(credentials.password);
  await page
    .getByRole("button", { name: "Entrar na agenda", exact: true })
    .click();
  await expect(
    page.getByRole("heading", { name: "Agenda do dia", exact: true }),
  ).toBeVisible();
  await page
    .getByRole("button", { name: "Novo agendamento", exact: true })
    .click();
  await page.getByText("Agendar com ajuda da IA", { exact: true }).click();
  await page
    .getByLabel("O que você quer agendar?", { exact: true })
    .fill(
      `Quero Corte Assistente em ${date} à tarde com João Assistente para Maria Assistente.`,
    );
  const inference = page.waitForResponse(
    (r) => r.url() === env.apiUrl + "/api/assistente/interpretar",
    { timeout: 120000 },
  );
  await page
    .getByRole("button", { name: "Buscar sugestões", exact: true })
    .click();
  const response = await inference;
  expect(response.status()).toBe(200);
  const suggestion = await response.json();
  expect(suggestion.rascunho).toMatchObject({
    clienteId: customer.id,
    servicoId: service.id,
    prestadorId: provider.id,
    data: date,
  });
  expect(suggestion.horarios.length).toBeGreaterThan(0);
  expect(sql('SELECT count(*) FROM "Agendamentos"')).toBe(initialCount);
  await expect(page.getByText(/Nada foi agendado/)).toBeVisible();
  await page.getByRole("dialog").screenshot({
    path: path.join(folder, "tmp-ia-sugestao.png"),
    animations: "disabled",
  });
  await page
    .getByRole("button", {
      name: "Preencher formulário para revisão",
      exact: true,
    })
    .click();
  await expect(
    page.getByRole("combobox", { name: "Cliente", exact: true }),
  ).toHaveValue(customer.id);
  await expect(
    page.getByRole("combobox", { name: "Serviço", exact: true }),
  ).toHaveValue(service.id);
  await expect(
    page.getByRole("combobox", { name: "Prestador", exact: true }),
  ).toHaveValue(provider.id);
  await page.getByRole("button", { name: "Continuar", exact: true }).click();
  await expect(
    page.getByLabel("Data do atendimento", { exact: true }),
  ).toHaveValue(date);
  const slot = suggestion.horarios[0].horaInicio;
  await page.getByRole("button", { name: new RegExp("^" + slot) }).click();
  await page.getByRole("button", { name: "Continuar", exact: true }).click();
  expect(sql('SELECT count(*) FROM "Agendamentos"')).toBe(initialCount);
  const saved = page.waitForResponse(
    (r) =>
      r.url() === env.apiUrl + "/api/agendamentos" &&
      r.request().method() === "POST",
  );
  await page
    .getByRole("button", { name: "Confirmar agendamento", exact: true })
    .click();
  const savedResponse = await saved;
  expect(savedResponse.status()).toBe(201);
  const booking = await savedResponse.json();
  expect(booking.id).toMatch(/^[a-f0-9-]{36}$/);
  expect(
    sql(`SELECT "Status" FROM "Agendamentos" WHERE "Id"='${booking.id}'`),
  ).toBe("Agendado");
  expect(
    (
      await request.post(env.apiUrl + "/api/agendamentos", {
        headers,
        data: {
          clienteId: customer.id,
          servicoId: service.id,
          prestadorId: provider.id,
          data: date,
          horaInicio: slot,
        },
      })
    ).status(),
  ).toBe(409);
  await page
    .getByRole("button", { name: "Novo agendamento", exact: true })
    .click();
  await page.getByText("Agendar com ajuda da IA", { exact: true }).click();
  // Falha controlada de transporte, separada da inferência real acima.
  await page.route("**/api/assistente/interpretar", (route) =>
    route.fulfill({
      status: 503,
      contentType: "application/json",
      body: JSON.stringify({
        codigo: "IA_INDISPONIVEL",
        mensagem:
          "O assistente local não está disponível agora. Continue pelo formulário de agendamento.",
      }),
    }),
  );
  await page
    .getByLabel("O que você quer agendar?", { exact: true })
    .fill("Corte amanhã");
  await page
    .getByRole("button", { name: "Buscar sugestões", exact: true })
    .click();
  await expect(page.getByRole("alert")).toContainText(
    "Continue pelo formulário",
  );
  await expect(
    page.getByRole("combobox", { name: "Cliente", exact: true }),
  ).toBeEnabled();
  await page.setViewportSize({ width: 390, height: 844 });
  await page.getByLabel("O que você quer agendar?", { exact: true }).focus();
  await expect(
    page.getByLabel("O que você quer agendar?", { exact: true }),
  ).toBeFocused();
  expect(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= innerWidth,
    ),
  ).toBe(true);
  const axe = await new AxeBuilder({ page }).include("dialog").analyze();
  expect(axe.violations).toEqual([]);
  await page.getByRole("dialog").screenshot({
    path: path.join(folder, "tmp-ia-movel.png"),
    animations: "disabled",
  });
  await page.keyboard.press("Escape");
  await expect(page.getByRole("dialog")).toHaveCount(0);
  const providerContext = await browser.newContext();
  const providerPage = await providerContext.newPage();
  await providerPage.goto(env.uiUrl);
  await providerPage
    .getByLabel("E-mail", { exact: true })
    .fill(env.accounts.provider.email);
  await providerPage
    .getByLabel("Senha", { exact: true })
    .fill(env.accounts.provider.password);
  const providerLogin = providerPage.waitForResponse(
    (r) => r.url() === env.apiUrl + "/api/auth/login",
  );
  await providerPage
    .getByRole("button", { name: "Entrar na agenda", exact: true })
    .click();
  const providerToken = (await (await providerLogin).json()).accessToken;
  await expect(
    providerPage.getByRole("heading", { name: "Minha agenda", exact: true }),
  ).toBeVisible();
  await expect(
    providerPage.getByText("Agendar com ajuda da IA", { exact: true }),
  ).toHaveCount(0);
  expect(
    (
      await request.post(env.apiUrl + "/api/assistente/interpretar", {
        headers: { Authorization: "Bearer " + providerToken },
        data: { pedido: "Corte amanhã" },
      })
    ).status(),
  ).toBe(403);
  await providerContext.close();
  // Cancelamento explícito de dado próprio libera o slot para a próxima passagem, preservando histórico.
  expect(
    (
      await request.put(
        `${env.apiUrl}/api/agendamentos/${booking.id}/cancelar`,
        { headers },
      )
    ).status(),
  ).toBe(200);
  expect(
    sql(`SELECT "Status" FROM "Agendamentos" WHERE "Id"='${booking.id}'`),
  ).toBe("Cancelado");
  expect(errors).toEqual([]);
  fs.writeFileSync(
    path.join(folder, "ia-fluxo.json"),
    JSON.stringify(
      {
        mode: "Ollama local real",
        suggestion,
        bookingId: booking.id,
        finalStatus: "Cancelado",
        failureSimulation: "503 na camada de rede do navegador",
        pageErrors: errors,
        axeViolations: axe.violations,
      },
      null,
      2,
    ),
  );
});
