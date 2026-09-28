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
test("E4 — operação protegida e autoria de alterações", async ({
  page,
  request,
}) => {
  fs.mkdirSync(folder, { recursive: true });
  await page.goto(env.uiUrl);
  await page
    .getByLabel("E-mail", { exact: true })
    .fill(env.accounts.staff.email);
  await page
    .getByLabel("Senha", { exact: true })
    .fill(env.accounts.staff.password);
  const login = page.waitForResponse(
    (r) => r.url() === env.apiUrl + "/api/auth/login",
  );
  await page
    .getByRole("button", { name: "Entrar na agenda", exact: true })
    .click();
  const auth = await (await login).json();
  await expect(
    page.getByRole("heading", {
      name: "Calendário de atendimentos",
      exact: true,
    }),
  ).toBeVisible();
  const headers = { Authorization: "Bearer " + auth.accessToken };
  const name = "Cliente auditoria " + Date.now().toString(36);
  const created = await request.post(
    env.apiUrl + "/api/v2/particular/clientes",
    {
      headers,
      data: {
        name,
        email: `audit-${Date.now()}@example.test`,
        mobile: "00000000000",
      },
    },
  );
  expect(created.status()).toBe(201);
  const customer = await created.json();
  expect(customer.id).toMatch(/^[a-f0-9-]{36}$/);
  const response = page.waitForResponse(
    (r) => r.url() === env.apiUrl + "/api/operacao",
  );
  await page.getByRole("link", { name: "Operação", exact: true }).click();
  expect((await response).status()).toBe(200);
  await expect(
    page.getByRole("heading", { name: "Operação", exact: true }),
  ).toBeVisible();
  await expect(
    page.getByRole("heading", { name: "Backup diário", exact: true }),
  ).toBeVisible();
  await expect(
    page.getByText("Cliente criado", { exact: true }).first(),
  ).toBeVisible();
  await expect(
    page.getByText("Referência " + customer.id.slice(0, 8), { exact: true }),
  ).toBeVisible();
  if (!env.container.startsWith("agendamentos-ui-qa-"))
    throw new Error("Banco não pertence ao QA");
  const actor = execFileSync(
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
      `SELECT "ActorId" FROM "AuditEvents" WHERE "ResourceId"='${customer.id}' AND "Action"='ClienteContextual.Criado'`,
    ],
    { encoding: "utf8" },
  ).trim();
  expect(actor).toBe(auth.usuario.id);
  await page.screenshot({
    path: path.join(folder, "tmp-e4-operacao.png"),
    fullPage: true,
    animations: "disabled",
  });
  await page.setViewportSize({ width: 390, height: 844 });
  expect(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= innerWidth,
    ),
  ).toBe(true);
  expect((await new AxeBuilder({ page }).analyze()).violations).toEqual([]);
  await page.screenshot({
    path: path.join(folder, "tmp-e4-movel.png"),
    fullPage: true,
    animations: "disabled",
  });
  fs.writeFileSync(
    path.join(folder, `e4-ui-${customer.id}.json`),
    JSON.stringify(
      {
        customerId: customer.id,
        auditActorId: actor,
        auditAction: "ClienteContextual.Criado",
        persisted: true,
        residual: "Cliente sintético e auditoria preservados.",
      },
      null,
      2,
    ),
  );
});
