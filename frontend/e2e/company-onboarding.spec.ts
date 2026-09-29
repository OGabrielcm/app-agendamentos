import { test, expect, type Page } from "@playwright/test";
import fs from "node:fs";
import path from "node:path";
import { randomBytes } from "node:crypto";

const env = JSON.parse(
  fs.readFileSync(
    process.env.QA_ENV_FILE || path.resolve("../work/ui-qa/environment.json"),
    "utf8",
  ),
);

async function login(page: Page, email: string, password: string) {
  await page.goto(env.uiUrl);
  await page.getByLabel("E-mail", { exact: true }).fill(email);
  await page.getByLabel("Senha", { exact: true }).fill(password);
  await page.getByRole("button", { name: "Entrar na agenda" }).click();
  await expect(
    page.getByRole("heading", { name: "Calendário de atendimentos" }),
  ).toBeVisible();
}

test("pessoa sem conta revisa convite, cria senha e aceita vínculo", async ({
  page,
  browser,
}) => {
  const suffix = Date.now().toString(36);
  const companyName = `Convite empresarial QA ${suffix}`;
  const personName = `Profissional convite QA ${suffix}`;
  const email = `convite-empresa-${suffix}@example.test`;
  const password = "Qa!9" + randomBytes(16).toString("hex");
  await login(page, env.accounts.staff.email, env.accounts.staff.password);
  await page.getByRole("link", { name: "Empresas", exact: true }).click();
  await page.getByLabel("Nova empresa").fill(companyName);
  await page.getByRole("button", { name: "Criar rascunho" }).click();
  await expect(page.getByRole("heading", { name: companyName })).toBeVisible();
  await page.getByLabel("Novo espaço").fill("Sala do convite");
  await page.getByRole("button", { name: "Adicionar espaço" }).click();
  await expect(page.getByLabel("Nome do espaço")).toHaveValue(
    "Sala do convite",
  );
  await page.getByLabel("A pessoa ainda não tem conta").check();
  await page.getByLabel("Nome da pessoa convidada").fill(personName);
  await page.getByLabel("E-mail da pessoa").fill(email);
  await page
    .getByLabel("Espaço do período 1")
    .selectOption({ label: "Sala do convite" });
  await page.getByRole("button", { name: "Criar convite e link" }).click();
  const originalLink = await page
    .getByLabel("Link de cadastro empresarial")
    .inputValue();
  expect(originalLink).toMatch(
    /^https?:\/\/[^/]+\/#\/convite-empresa\?token=[a-f0-9]{64}$/i,
  );
  await expect(
    page.getByText("Conta e convite pendentes criados.", { exact: false }),
  ).toBeVisible();

  const ownerInvitation = page.getByRole("article", {
    name: `Convite ${personName}`,
  });
  await ownerInvitation
    .getByRole("button", { name: "Gerar novo link de cadastro" })
    .click();
  const renewed = page.waitForResponse(
    (response) =>
      response.url().includes("/renovar-link") &&
      response.request().method() === "POST",
  );
  await page
    .getByRole("dialog")
    .getByRole("button", { name: "Confirmar novo link" })
    .click();
  expect((await renewed).status()).toBe(200);
  const linkInput = page.getByLabel("Link de cadastro empresarial");
  await expect(linkInput).not.toHaveValue(originalLink);
  const link = await linkInput.inputValue();
  const oldToken = new URLSearchParams(originalLink.split("?")[1]).get("token");
  expect(
    (
      await page.request.post(
        `${env.apiUrl}/api/v2/convites-empresa/entrada/consultar`,
        { data: { token: oldToken }, headers: { "X-Agenda-Request": "1" } },
      )
    ).status(),
  ).toBe(400);

  const guestContext = await browser.newContext({
    viewport: { width: 390, height: 844 },
    locale: "pt-BR",
  });
  try {
    const guest = await guestContext.newPage();
    await guest.goto(link);
    await expect(
      guest.getByRole("heading", { name: "Convite para a empresa" }),
    ).toBeVisible();
    await expect(guest.getByText(companyName)).toBeVisible();
    await expect(
      guest.getByText("Sala do convite", { exact: false }),
    ).toBeVisible();
    await expect(
      guest.getByText(/não aceita o vínculo automaticamente/),
    ).toBeVisible();
    await guest
      .getByRole("button", { name: "Conferi o convite · definir senha" })
      .click();
    await guest.getByLabel("Nova senha").fill(password);
    await guest.getByLabel("Repita a senha").fill(password);
    await guest
      .getByRole("button", { name: "Definir senha", exact: true })
      .click();
    await expect(
      guest.getByRole("heading", { name: "Sua senha está pronta" }),
    ).toBeVisible();
    await expect(
      guest.getByText(/Convites recebidos para aceitar ou recusar/),
    ).toBeVisible();
    await guest.getByRole("button", { name: "Ir para o login" }).click();
    await guest.getByLabel("E-mail", { exact: true }).fill(email);
    await guest.getByLabel("Senha", { exact: true }).fill(password);
    await guest.getByRole("button", { name: "Entrar na agenda" }).click();
    await guest.getByRole("link", { name: "Empresas", exact: true }).click();
    const invitation = guest.getByRole("article", {
      name: `Convite ${companyName}`,
    });
    await expect(invitation).toContainText("Aguardando resposta");
    await invitation.getByRole("button", { name: "Aceitar convite" }).click();
    await guest
      .getByRole("dialog")
      .getByRole("button", { name: "Confirmar aceite" })
      .click();
    await expect(invitation).toContainText("Aceito");
    await page.getByRole("button", { name: "Atualizar equipe" }).click();
    await expect(
      page.getByRole("group", { name: `${personName} · Profissional · Ativo` }),
    ).toBeVisible();
  } finally {
    await guestContext.close();
  }
});
