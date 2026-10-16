import { test, expect, type Page } from "@playwright/test";
import fs from "node:fs";
import path from "node:path";
import { execFileSync } from "node:child_process";
import { randomBytes } from "node:crypto";
const manifest =
  process.env.QA_ENV_FILE || path.resolve("../work/ui-qa/environment.json");
const env = JSON.parse(fs.readFileSync(manifest, "utf8"));
const headers = { "X-Agenda-Request": "1" };
function pilot(companyId: string, enabled: boolean) {
  const values = Object.fromEntries(
    fs
      .readFileSync(path.join(path.dirname(manifest), "postgres.env"), "utf8")
      .trim()
      .split("\n")
      .map((line) => {
        const i = line.indexOf("=");
        return [line.slice(0, i), line.slice(i + 1)];
      }),
  );
  const variables: NodeJS.ProcessEnv = {
    ...process.env,
    ConnectionStrings__Default: `Host=127.0.0.1;Port=${env.pgPort};Database=agendamentos;Username=agendamentos;Password=${values.POSTGRES_PASSWORD}`,
    Agenda__TimeZoneId: "America/Fortaleza",
  };
  delete variables.PORT;
  execFileSync(
    "dotnet",
    [
      path.resolve(
        "../backend/Agendamentos.Api/bin/Release/net10.0/Agendamentos.Api.dll",
      ),
      "set-company-pilot",
      "--company-id",
      companyId,
      "--enabled",
      String(enabled),
      "--reason",
      "QA automatizado do piloto",
    ],
    { env: variables, stdio: "pipe" },
  );
}
async function login(page: Page, email: string, password: string) {
  await page.goto(env.uiUrl);
  await page.getByLabel("E-mail", { exact: true }).fill(email);
  await page.getByLabel("Senha", { exact: true }).fill(password);
  const response = page.waitForResponse((r) =>
    r.url().endsWith("/api/auth/login"),
  );
  await page.getByRole("button", { name: "Entrar na agenda" }).click();
  const result = await response;
  expect(result.status()).toBe(200);
  await expect(
    page.getByRole("heading", { name: "Calendário de atendimentos" }),
  ).toBeVisible();
  return (await result.json()).usuario;
}
async function created(page: Page, endpoint: string, button: string) {
  const pending = page.waitForResponse(
    (r) =>
      new URL(r.url()).pathname === endpoint && r.request().method() === "POST",
  );
  await page.getByRole("button", { name: button, exact: true }).click();
  const response = await pending;
  expect(response.status()).toBe(201);
  return response.json();
}
test("piloto: convite, aceite, permissões, reserva e desativação preservam histórico", async ({
  page,
  browser,
}) => {
  const suffix = Date.now().toString(36),
    email = `pilot-${suffix}@example.test`,
    password = "Qa!9" + randomBytes(16).toString("hex");
  const companyName = `Piloto UI ${suffix}`,
    personName = `Profissional piloto ${suffix}`;
  await login(page, env.accounts.staff.email, env.accounts.staff.password);
  const account = await page.request.post(env.apiUrl + "/api/contas/convites", {
    headers,
    data: { nome: personName, email, gerenciaContas: false },
  });
  expect(account.status()).toBe(200);
  expect(
    (
      await page.request.post(env.apiUrl + "/api/acesso/definir-senha", {
        headers,
        data: { token: (await account.json()).token, senha: password },
      })
    ).status(),
  ).toBe(204);
  await page.getByRole("link", { name: "Empresas", exact: true }).click();
  await page.getByLabel("Nova empresa").fill(companyName);
  const company = await created(page, "/api/v2/empresas", "Criar rascunho");
  pilot(company.id, true);
  pilot(company.id, true);
  await page.reload();
  await page
    .getByRole("combobox", { name: "Empresa", exact: true })
    .selectOption(company.id);
  await expect(page.getByText(/Piloto interno ·/)).toBeVisible();
  const state = await (
    await page.request.get(`${env.apiUrl}/api/v2/empresas/${company.id}`)
  ).json();
  expect(state.assinaturaAtiva).toBe(false);
  expect(state.pilotoAtivo).toBe(true);
  await page.getByLabel("Novo espaço").fill("Sala do piloto");
  await created(
    page,
    `/api/v2/empresas/${company.id}/espacos`,
    "Adicionar espaço",
  );
  await page.getByLabel("E-mail da pessoa").fill(email);
  await page
    .getByLabel("Espaço do período 1")
    .selectOption({ label: "Sala do piloto" });
  await page
    .getByLabel("Dia do período 1")
    .selectOption(String(new Date(env.seedDate + "T12:00:00Z").getUTCDay()));
  await created(
    page,
    `/api/v2/convites-empresa/empresa/${company.id}`,
    "Criar convite da empresa",
  );
  const guestContext = await browser.newContext({
    viewport: { width: 390, height: 844 },
    locale: "pt-BR",
  });
  try {
    const guest = await guestContext.newPage();
    const person = await login(guest, email, password);
    await guest.getByRole("link", { name: "Empresas", exact: true }).click();
    const received = guest.getByRole("article", {
      name: `Convite ${companyName}`,
      exact: true,
    });
    await expect(received).toContainText("Sala do piloto");
    await received.getByRole("button", { name: "Aceitar convite" }).click();
    await guest
      .getByRole("dialog")
      .getByRole("button", { name: "Confirmar aceite" })
      .click();
    await expect(received).toContainText("Aceito");
    await page.getByRole("button", { name: "Atualizar equipe" }).click();
    const member = page.getByRole("group", {
      name: `${personName} · Profissional · Ativo`,
      exact: true,
    });
    await expect(member).toBeVisible();
    const granted = page.waitForResponse(
      (r) =>
        r.url().includes("/funcoes/EspacosGerir") &&
        r.request().method() === "PUT",
    );
    await member.getByLabel("Gerenciar espaços", { exact: true }).check();
    expect((await granted).status()).toBe(200);
    await expect(
      member.getByLabel("Gerenciar espaços", { exact: true }),
    ).toBeChecked();
    await guest.reload();
    await guest
      .getByRole("combobox", { name: "Empresa", exact: true })
      .selectOption(company.id);
    await guest.getByLabel("Novo espaço").fill("Espaço delegado QA");
    await created(
      guest,
      `/api/v2/empresas/${company.id}/espacos`,
      "Adicionar espaço",
    );
    const revoked = page.waitForResponse(
      (r) =>
        r.url().includes("/funcoes/EspacosGerir") &&
        r.request().method() === "PUT",
    );
    await member.getByLabel("Gerenciar espaços", { exact: true }).uncheck();
    expect((await revoked).status()).toBe(200);
    expect(
      (
        await guest.request.post(
          `${env.apiUrl}/api/v2/empresas/${company.id}/espacos`,
          { headers, data: { nome: "Espaço negado QA" } },
        )
      ).status(),
    ).toBe(404);
    await guest.reload();
    await guest
      .getByRole("combobox", { name: "Empresa", exact: true })
      .selectOption(company.id);
    await expect(guest.getByLabel("Novo espaço")).toHaveCount(0);
    const financial = member
      .getByRole("group", { name: "Financeiro", exact: true })
      .getByLabel("Consultar resultados financeiros da empresa", {
        exact: true,
      });
    const memberFunctions = async () => {
      const response = await page.request.get(
        `${env.apiUrl}/api/v2/empresas/${company.id}/vinculos`,
      );
      expect(response.status()).toBe(200);
      const listed = (
        (await response.json()) as { usuarioId: string; funcoes: string[] }[]
      ).find((item) => item.usuarioId === person.id);
      expect(listed).toBeDefined();
      return listed!.funcoes;
    };
    for (const enabled of [true, false]) {
      const changed = page.waitForResponse(
        (r) =>
          r.url().includes("/funcoes/FinanceiroDashboardLer") &&
          r.request().method() === "PUT",
      );
      await financial.setChecked(enabled);
      expect((await changed).status()).toBe(200);
      await expect(financial).toBeChecked({ checked: enabled });
      expect((await memberFunctions()).includes("FinanceiroDashboardLer")).toBe(
        enabled,
      );
      const reloaded = page.waitForResponse(
        (r) =>
          new URL(r.url()).pathname ===
            `/api/v2/empresas/${company.id}/vinculos` &&
          r.request().method() === "GET",
      );
      await page.getByRole("button", { name: "Atualizar equipe" }).click();
      expect((await reloaded).status()).toBe(200);
      await expect(financial).toBeChecked({ checked: enabled });
    }
    await page.getByRole("link", { name: "Atuação", exact: true }).click();
    await page
      .getByRole("combobox", { name: "Atuação", exact: true })
      .selectOption(company.id);
    await page.getByLabel("Nome do cliente").fill("Cliente piloto UI");
    await page
      .getByLabel("E-mail do cliente")
      .fill("cliente-piloto@example.test");
    await page.getByLabel("Celular do cliente").fill("00000000000");
    await created(
      page,
      `/api/v2/empresas/${company.id}/clientes`,
      "Cadastrar cliente",
    );
    await page.getByLabel("Nome do serviço").fill("Consulta piloto UI");
    await page.getByLabel("Duração em minutos").fill("30");
    await page.getByLabel("Preço em reais").fill("50");
    await created(
      page,
      `/api/v2/empresas/${company.id}/servicos`,
      "Cadastrar serviço",
    );
    await page.getByRole("link", { name: "Agenda", exact: true }).click();
    await page.getByLabel("Data de referência").fill(env.seedDate);
    await page
      .getByRole("combobox", { name: "Agenda", exact: true })
      .selectOption(company.id);
    await expect(page.getByLabel("Data de referência")).toHaveValue(
      env.seedDate,
    );
    await expect(page.getByLabel("Data do atendimento na empresa")).toHaveValue(
      env.seedDate,
    );
    await page
      .getByRole("combobox", { name: "Profissional", exact: true })
      .selectOption(person.id);
    await page
      .getByRole("combobox", { name: "Cadeira ou sala e período acordado" })
      .selectOption("0");
    await page
      .getByRole("combobox", { name: "Cliente da empresa" })
      .selectOption({ label: "Cliente piloto UI" });
    await page
      .getByRole("combobox", { name: "Serviço da empresa" })
      .selectOption({ label: "Consulta piloto UI" });
    await page.getByLabel("Hora de início na empresa").fill("10:00");
    const booking = await created(
      page,
      `/api/v2/empresas/${company.id}/agendamentos`,
      "Criar atendimento na empresa",
    );
    await expect(
      page
        .locator(".context-calendar-appointment")
        .filter({ hasText: "Cliente piloto UI" }),
    ).toHaveCount(1);
    pilot(company.id, false);
    await page.reload();
    await page
      .getByRole("combobox", { name: "Agenda", exact: true })
      .selectOption(company.id);
    await page.getByLabel("Data de referência").fill(env.seedDate);
    await expect(
      page.getByText(
        "A empresa precisa de assinatura ou piloto interno ativo para novas marcações.",
      ),
    ).toBeVisible();
    await expect(
      page
        .locator(".context-calendar-appointment")
        .filter({ hasText: "Cliente piloto UI" }),
    ).toHaveCount(1);
    expect(
      (
        await page.request.put(
          `${env.apiUrl}/api/v2/empresas/${company.id}/agendamentos/${booking.id}/cancelar`,
          { headers },
        )
      ).status(),
    ).toBe(200);
  } finally {
    await guestContext.close();
  }
});
