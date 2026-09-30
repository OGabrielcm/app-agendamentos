import { test, expect, type BrowserContext } from "@playwright/test";
import fs from "node:fs";
import path from "node:path";
import { execFileSync } from "node:child_process";
import { randomBytes } from "node:crypto";

const manifest =
  process.env.QA_ENV_FILE || path.resolve("../work/ui-qa/environment.json");
const env = JSON.parse(fs.readFileSync(manifest, "utf8"));

function pilot(companyId: string, enabled: boolean) {
  const values = Object.fromEntries(
    fs
      .readFileSync(path.join(path.dirname(manifest), "postgres.env"), "utf8")
      .trim()
      .split("\n")
      .map((line) => {
        const index = line.indexOf("=");
        return [line.slice(0, index), line.slice(index + 1)];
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
      "QA automatizado de saída do vínculo",
    ],
    { env: variables, stdio: "pipe" },
  );
}

test("profissional pede saída e empresa resolve atendimento antes do encerramento", async ({
  page,
  browser,
  request,
}) => {
  test.setTimeout(180000);
  await page.goto(env.uiUrl);
  await page
    .getByLabel("E-mail", { exact: true })
    .fill(env.accounts.staff.email);
  await page
    .getByLabel("Senha", { exact: true })
    .fill(env.accounts.staff.password);
  const staffLogin = page.waitForResponse(
    (item) => item.url() === `${env.apiUrl}/api/auth/login`,
  );
  await page.getByRole("button", { name: "Entrar na agenda" }).click();
  const response = await staffLogin;
  expect(response.status()).toBe(200);
  const staffToken = (await response.json()).accessToken as string;
  await expect(
    page.getByRole("heading", { name: "Calendário de atendimentos" }),
  ).toBeVisible();
  const suffix = Date.now().toString(36);
  const email = `exit-${suffix}@example.test`;
  const password = `Qa!9${randomBytes(16).toString("hex")}`;
  const name = `Profissional saída ${suffix}`;
  const account = await request.post(`${env.apiUrl}/api/contas/convites`, {
    headers: { Authorization: `Bearer ${staffToken}` },
    data: { nome: name, email, gerenciaContas: false },
  });
  expect(account.status()).toBe(200);
  const defined = await request.post(`${env.apiUrl}/api/acesso/definir-senha`, {
    data: { token: (await account.json()).token, senha: password },
  });
  expect(defined.status()).toBe(204);
  const created = await request.post(`${env.apiUrl}/api/v2/empresas`, {
    headers: { Authorization: `Bearer ${staffToken}` },
    data: { nome: `Empresa saída ${suffix}` },
  });
  expect(created.status()).toBe(201);
  const company = await created.json();
  pilot(company.id, true);
  let bookingId: string | null = null;
  let professionalContext: BrowserContext | undefined;
  try {
    const spaceResponse = await request.post(
      `${env.apiUrl}/api/v2/empresas/${company.id}/espacos`,
      {
        headers: { Authorization: `Bearer ${staffToken}` },
        data: { nome: "Sala saída" },
      },
    );
    expect(spaceResponse.status()).toBe(201);
    const space = await spaceResponse.json();
    const today = new Intl.DateTimeFormat("en-CA", {
      timeZone: "America/Fortaleza",
      year: "numeric",
      month: "2-digit",
      day: "2-digit",
    }).format(new Date());
    expect(today).toMatch(/^\d{4}-\d{2}-\d{2}$/);
    const date = new Date(`${today}T12:00:00Z`);
    date.setUTCDate(date.getUTCDate() + 7);
    const bookingDate = date.toISOString().slice(0, 10);
    const dayOfWeek = date.getUTCDay();
    professionalContext = await browser.newContext();
    const professionalPage = await professionalContext.newPage();
    await professionalPage.goto(env.uiUrl);
    await professionalPage.getByLabel("E-mail", { exact: true }).fill(email);
    await professionalPage.getByLabel("Senha", { exact: true }).fill(password);
    await professionalPage
      .getByRole("button", { name: "Entrar na agenda" })
      .click();
    await expect(
      professionalPage.getByRole("heading", {
        name: "Calendário de atendimentos",
      }),
    ).toBeVisible();
    const invitation = await request.post(
      `${env.apiUrl}/api/v2/convites-empresa/empresa/${company.id}`,
      {
        headers: { Authorization: `Bearer ${staffToken}` },
        data: {
          email,
          role: "Profissional",
          periods: [
            {
              spaceId: space.id,
              dayOfWeek,
              startsAt: "08:00",
              endsAt: "16:00",
            },
          ],
        },
      },
    );
    expect(invitation.status()).toBe(201);
    await professionalPage
      .getByRole("link", { name: "Empresas", exact: true })
      .click();
    const card = professionalPage.getByRole("article", {
      name: `Convite ${company.nome}`,
    });
    await expect(card).toContainText("Aguardando resposta");
    await card.getByRole("button", { name: "Aceitar convite" }).click();
    await professionalPage
      .getByRole("dialog")
      .getByRole("button", { name: "Confirmar aceite" })
      .click();
    await expect(card).toContainText("Aceito");
    const professionalId = (await invitation.json()).inviteeId as string;
    const customerResponse = await request.post(
      `${env.apiUrl}/api/v2/empresas/${company.id}/clientes`,
      {
        headers: { Authorization: `Bearer ${staffToken}` },
        data: {
          name: `Cliente saída ${suffix}`,
          email: `cliente-saida-${suffix}@example.test`,
          mobile: "11999999999",
        },
      },
    );
    expect(customerResponse.status()).toBe(201);
    const serviceResponse = await request.post(
      `${env.apiUrl}/api/v2/empresas/${company.id}/servicos`,
      {
        headers: { Authorization: `Bearer ${staffToken}` },
        data: {
          name: "Consulta saída",
          durationMinutes: 30,
          price: 70,
        },
      },
    );
    expect(serviceResponse.status()).toBe(201);
    const bookingResponse = await request.post(
      `${env.apiUrl}/api/v2/empresas/${company.id}/agendamentos`,
      {
        headers: { Authorization: `Bearer ${staffToken}` },
        data: {
          customerId: (await customerResponse.json()).id,
          serviceId: (await serviceResponse.json()).id,
          professionalId,
          spaceId: space.id,
          date: bookingDate,
          startTime: "10:00",
        },
      },
    );
    expect(bookingResponse.status()).toBe(201);
    bookingId = (await bookingResponse.json()).id;

    await professionalPage
      .getByRole("combobox", { name: "Empresa", exact: true })
      .selectOption(company.id);
    await expect(
      professionalPage.getByRole("heading", { name: "Saída do vínculo" }),
    ).toBeVisible();
    await professionalPage.getByLabel("Data desejada para saída").fill(today);
    await professionalPage
      .getByRole("button", { name: "Solicitar saída" })
      .click();
    await expect(
      professionalPage.getByText("Solicitação registrada.", { exact: false }),
    ).toBeVisible();

    await page.getByRole("link", { name: "Empresas", exact: true }).click();
    await page
      .getByRole("combobox", { name: "Empresa", exact: true })
      .selectOption(company.id);
    const exitCard = page.getByRole("article", { name: `Saída de ${name}` });
    await expect(exitCard).toContainText("Aguardando resposta da empresa");
    await expect(exitCard).toContainText("10:00");
    await exitCard
      .getByRole("button", { name: "Aprovar data de saída" })
      .click();
    await page
      .getByRole("dialog")
      .getByRole("button", { name: "Confirmar" })
      .click();
    await expect(exitCard).toContainText("Saída aprovada");
    const blocked = await request.get(
      `${env.apiUrl}/api/v2/empresas/${company.id}/agendamentos/opcoes?date=${bookingDate}`,
      { headers: { Authorization: `Bearer ${staffToken}` } },
    );
    expect(blocked.status()).toBe(200);
    expect((await blocked.json()).professionals).toHaveLength(0);
    const cancelled = await request.put(
      `${env.apiUrl}/api/v2/empresas/${company.id}/agendamentos/${bookingId}/cancelar`,
      { headers: { Authorization: `Bearer ${staffToken}` } },
    );
    expect(cancelled.status()).toBe(200);
    bookingId = null;
    const exits = `${env.apiUrl}/api/v2/empresas/${company.id}/saidas-vinculo`;
    await expect
      .poll(
        async () => {
          const state = await request.get(exits, {
            headers: { Authorization: `Bearer ${staffToken}` },
          });
          expect(state.status()).toBe(200);
          return (await state.json())[0]?.status;
        },
        { timeout: 90000 },
      )
      .toBe("Completed");
    await page.getByRole("button", { name: "Atualizar solicitações" }).click();
    await expect(exitCard).toContainText("Vínculo encerrado");
    await professionalPage.reload();
    await expect(
      professionalPage
        .getByRole("combobox", { name: "Empresa", exact: true })
        .locator(`option[value="${company.id}"]`),
    ).toHaveCount(0);
    await professionalPage
      .getByRole("link", { name: "Atuação", exact: true })
      .click();
    await expect(
      professionalPage.getByRole("heading", { name: "Atuação", exact: true }),
    ).toBeVisible();
  } finally {
    try {
      if (bookingId) {
        const cleanup = await fetch(
          `${env.apiUrl}/api/v2/empresas/${company.id}/agendamentos/${bookingId}/cancelar`,
          {
            method: "PUT",
            headers: {
              Authorization: `Bearer ${staffToken}`,
              "X-Agenda-Request": "1",
            },
            signal: AbortSignal.timeout(15000),
          },
        );
        expect(cleanup.status).toBe(200);
      }
    } finally {
      pilot(company.id, false);
      await professionalContext?.close().catch(() => {});
    }
  }
});
