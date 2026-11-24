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
async function login(
  page: Page,
  email: string,
  password: string,
  heading: string,
) {
  await page.goto(env.uiUrl);
  await page.getByLabel("E-mail", { exact: true }).fill(email);
  await page.getByLabel("Senha", { exact: true }).fill(password);
  const pending = page.waitForResponse(
    (r) => r.url() === env.apiUrl + "/api/auth/login",
  );
  await page
    .getByRole("button", { name: "Entrar na agenda", exact: true })
    .click();
  const response = await pending;
  expect(response.status()).toBe(200);
  await expect(
    page.getByRole("heading", { name: heading, exact: true }),
  ).toBeVisible();
  return response.json();
}

test("E2 — convite, sessão, bloqueio, recuperação e troca de senha", async ({
  page,
  browser,
  request,
}) => {
  test.setTimeout(180000);
  fs.mkdirSync(folder, { recursive: true });
  const admin = await login(
    page,
    env.accounts.staff.email,
    env.accounts.staff.password,
    "Calendário de atendimentos",
  );
  expect(admin.usuario.gerenciaContas).toBe(true);
  const headers = { Authorization: "Bearer " + admin.accessToken };
  const run = Date.now().toString(36);
  const email = `prestador-e2-${run}@example.test`;
  const name = `Profissional evolução ${run}`;
  const password = `Qa!9-primeira-${run}`;
  const recoveredPassword = `Qa!9-recuperada-${run}`;
  const finalPassword = `Qa!9-propria-${run}`;
  await page
    .getByRole("link", { name: "Contas do Atendaly", exact: true })
    .click();
  await expect(
    page.getByRole("heading", { name: "Contas do Atendaly", exact: true }),
  ).toBeVisible();
  await page
    .getByRole("button", { name: "Convidar pessoa", exact: true })
    .click();
  await page.getByRole("dialog").getByLabel("Nome", { exact: true }).fill(name);
  await page
    .getByRole("dialog")
    .getByLabel("E-mail", { exact: true })
    .fill(email);
  const invited = page.waitForResponse(
    (r) => r.url() === env.apiUrl + "/api/contas/convites",
  );
  await page
    .getByRole("button", { name: "Criar convite", exact: true })
    .click();
  const invitationResponse = await invited;
  expect(invitationResponse.status()).toBe(200);
  const invitation = await invitationResponse.json();
  const link = await page
    .getByRole("textbox", { name: "Link de acesso", exact: true })
    .inputValue();
  const id = sql(`SELECT "Id" FROM "AspNetUsers" WHERE "Email"='${email}'`);
  expect(id).toMatch(/^[a-f0-9-]{36}$/);
  expect(
    sql(`SELECT "PendingInvitation" FROM "AspNetUsers" WHERE "Id"='${id}'`),
  ).toBe("t");
  await page
    .getByRole("dialog")
    .getByRole("button", { name: "Fechar", exact: true })
    .last()
    .click();
  const memberContext = await browser.newContext();
  const member = await memberContext.newPage();
  await member.goto(link);
  await expect(
    member.getByRole("heading", { name: "Defina sua senha", exact: true }),
  ).toBeVisible();
  await member.getByLabel("Nova senha", { exact: true }).fill(password);
  await member.getByLabel("Repita a senha", { exact: true }).fill(password);
  const accepted = member.waitForResponse(
    (r) => r.url() === env.apiUrl + "/api/acesso/definir-senha",
  );
  await member
    .getByRole("button", { name: "Definir senha", exact: true })
    .click();
  expect((await accepted).status()).toBe(204);
  await expect(
    member.getByRole("heading", { name: "Sua senha está pronta", exact: true }),
  ).toBeVisible();
  expect(member.url()).not.toContain(invitation.token);
  expect(
    sql(`SELECT "PendingInvitation" FROM "AspNetUsers" WHERE "Id"='${id}'`),
  ).toBe("f");
  expect(
    (
      await request.post(env.apiUrl + "/api/acesso/definir-senha", {
        data: { token: invitation.token, senha: password },
      })
    ).status(),
  ).toBe(400);
  await member
    .getByRole("button", { name: "Ir para o login", exact: true })
    .click();
  await expect(member.getByLabel("E-mail", { exact: true })).toBeVisible();
  const memberLogin = await login(
    member,
    email,
    password,
    "Calendário de atendimentos",
  );
  expect(memberLogin.usuario.gerenciaContas).toBe(false);
  await expect(
    member.getByRole("link", { name: "Contas do Atendaly", exact: true }),
  ).toHaveCount(0);
  const denied = await request.get(env.apiUrl + "/api/contas", {
    headers: { Authorization: "Bearer " + memberLogin.accessToken },
  });
  expect(denied.status()).toBe(403);
  expect((await denied.json()).codigo).toBe("ACESSO_NEGADO");
  await member.reload();
  await expect(
    member.getByRole("heading", {
      name: "Calendário de atendimentos",
      exact: true,
    }),
  ).toBeVisible();
  expect(
    await member.evaluate(() => ({
      local: localStorage.length,
      session: sessionStorage.length,
      cookies: document.cookie,
    })),
  ).toEqual({ local: 0, session: 0, cookies: "" });
  await page
    .getByRole("button", { name: `Editar acesso de ${name}`, exact: true })
    .click();
  await page
    .getByRole("checkbox", { name: "Conta habilitada", exact: true })
    .uncheck();
  const blocked = page.waitForResponse(
    (r) =>
      r.url() === `${env.apiUrl}/api/contas/${id}` &&
      r.request().method() === "PUT",
  );
  await page
    .getByRole("button", { name: "Salvar acesso", exact: true })
    .click();
  expect((await blocked).status()).toBe(200);
  expect(
    sql(`SELECT "AccessEnabled" FROM "AspNetUsers" WHERE "Id"='${id}'`),
  ).toBe("f");
  await member.reload();
  await expect(member.getByLabel("E-mail", { exact: true })).toBeVisible();
  expect(
    (
      await request.get(env.apiUrl + "/api/v2/particular/clientes", {
        headers: { Authorization: "Bearer " + memberLogin.accessToken },
      })
    ).status(),
  ).toBe(401);
  await page
    .getByRole("button", { name: `Editar acesso de ${name}`, exact: true })
    .click();
  await page
    .getByRole("checkbox", { name: "Conta habilitada", exact: true })
    .check();
  const unblocked = page.waitForResponse(
    (r) =>
      r.url() === `${env.apiUrl}/api/contas/${id}` &&
      r.request().method() === "PUT",
  );
  await page
    .getByRole("button", { name: "Salvar acesso", exact: true })
    .click();
  expect((await unblocked).status()).toBe(200);
  const recovery = page.waitForResponse(
    (r) => r.url() === `${env.apiUrl}/api/contas/${id}/link`,
  );
  await page
    .getByRole("button", { name: `Gerar link para ${name}`, exact: true })
    .click();
  expect((await recovery).status()).toBe(200);
  const recoveryUrl = await page
    .getByRole("textbox", { name: "Link de acesso", exact: true })
    .inputValue();
  await page
    .getByRole("dialog")
    .getByRole("button", { name: "Fechar", exact: true })
    .last()
    .click();
  await member.goto(recoveryUrl);
  await member
    .getByLabel("Nova senha", { exact: true })
    .fill(recoveredPassword);
  await member
    .getByLabel("Repita a senha", { exact: true })
    .fill(recoveredPassword);
  await member
    .getByRole("button", { name: "Definir senha", exact: true })
    .click();
  await expect(
    member.getByRole("heading", { name: "Sua senha está pronta", exact: true }),
  ).toBeVisible();
  await member
    .getByRole("button", { name: "Ir para o login", exact: true })
    .click();
  await expect(member.getByLabel("E-mail", { exact: true })).toBeVisible();
  await login(member, email, recoveredPassword, "Calendário de atendimentos");
  await member.getByRole("link", { name: "Minha conta", exact: true }).click();
  await expect(
    member.getByRole("heading", { name: "Minha conta", exact: true }),
  ).toBeVisible();
  await member
    .getByRole("button", { name: "Alterar senha", exact: true })
    .click();
  await member
    .getByLabel("Senha atual", { exact: true })
    .fill(recoveredPassword);
  await member.getByLabel("Nova senha", { exact: true }).fill(finalPassword);
  await member
    .getByLabel("Repita a nova senha", { exact: true })
    .fill(finalPassword);
  await member
    .getByRole("button", {
      name: "Salvar nova senha",
      exact: true,
    })
    .click();
  await expect(member.getByLabel("E-mail", { exact: true })).toBeVisible();
  await login(member, email, finalPassword, "Calendário de atendimentos");
  let releaseCompany!: () => void;
  let companyRequested!: () => void;
  const companyGate = new Promise<void>((resolve) => {
    releaseCompany = resolve;
  });
  const companySeen = new Promise<void>((resolve) => {
    companyRequested = resolve;
  });
  await member.route("**/api/v2/empresas", async (route) => {
    companyRequested();
    await companyGate;
    await route.fulfill({
      status: 401,
      contentType: "application/json",
      body: JSON.stringify({
        codigo: "NAO_AUTENTICADO",
        mensagem: "Autenticação necessária.",
      }),
    });
  });
  await member.getByRole("link", { name: "Empresas", exact: true }).click();
  await companySeen;
  let releaseLogout!: () => void;
  const logoutGate = new Promise<void>((resolve) => {
    releaseLogout = resolve;
  });
  await member.route("**/api/auth/logout", async (route) => {
    await logoutGate;
    await route.continue();
  });
  const staleResponse = member.waitForResponse(
    (response) =>
      new URL(response.url()).pathname === "/api/v2/empresas" &&
      response.status() === 401,
  );
  const logoutResponse = member.waitForResponse(
    (response) => new URL(response.url()).pathname === "/api/auth/logout",
  );
  await member.getByRole("button", { name: "Sair", exact: true }).click();
  releaseCompany();
  await staleResponse;
  await expect(
    member.getByRole("button", { name: "Sair", exact: true }),
  ).toBeVisible();
  releaseLogout();
  expect((await logoutResponse).status()).toBe(204);
  await expect(
    member.getByText("Você saiu com segurança.", { exact: true }),
  ).toBeVisible();
  await member.reload();
  await expect(member.getByLabel("E-mail", { exact: true })).toBeVisible();
  await memberContext.close();
  await page
    .getByRole("button", {
      name: `Editar acesso de ${env.accounts.staff.name}`,
      exact: true,
    })
    .click();
  await page
    .getByRole("checkbox", { name: "Conta habilitada", exact: true })
    .uncheck();
  await page
    .getByRole("button", { name: "Salvar acesso", exact: true })
    .click();
  await expect(page.getByRole("alert")).toContainText(
    "Mantenha pelo menos um gestor",
  );
  await page
    .getByRole("dialog")
    .getByRole("button", { name: "Voltar", exact: true })
    .click();
  await expect(
    page.getByRole("heading", { name: env.accounts.staff.name, exact: true }),
  ).toBeVisible();
  await page.screenshot({
    path: path.join(folder, "tmp-e2-contas.png"),
    animations: "disabled",
    fullPage: true,
  });
  await page.setViewportSize({ width: 390, height: 844 });
  expect(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= innerWidth,
    ),
  ).toBe(true);
  const axe = await new AxeBuilder({ page }).analyze();
  expect(axe.violations).toEqual([]);
  await page.screenshot({
    path: path.join(folder, "tmp-e2-movel.png"),
    animations: "disabled",
    fullPage: true,
  });
  expect(
    sql(`SELECT count(*) FROM "AuditEvents" WHERE "ResourceId"='${id}'`),
  ).not.toBe("0");
  fs.writeFileSync(
    path.join(folder, `e2-flow-${run}.json`),
    JSON.stringify(
      {
        accountId: id,
        context: "conta com atuação particular",
        invitationConsumed: true,
        replayRejected: true,
        reloadRestored: true,
        blockedSessionRejected: true,
        passwordRecovery: true,
        selfPasswordChange: true,
        logoutConfirmed: true,
        lastManagerProtected: true,
        axeViolations: axe.violations,
        residual:
          "Conta sintética habilitada e eventos preservados; senhas e links não exportados.",
      },
      null,
      2,
    ),
  );
});
