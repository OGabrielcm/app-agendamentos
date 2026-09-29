import {
  test,
  expect,
  type APIRequestContext,
  type BrowserContext,
} from "@playwright/test";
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
      "QA automatizado de alteração do acordo",
    ],
    { env: variables, stdio: "pipe" },
  );
}

async function post(
  request: APIRequestContext,
  endpoint: string,
  data: unknown,
  token: string,
  expected = 201,
) {
  const response = await request.post(env.apiUrl + endpoint, {
    headers: { Authorization: `Bearer ${token}` },
    data,
  });
  expect(response.status()).toBe(expected);
  return response.json();
}

test("empresa propõe nova escala e profissional só aceita após resolver atendimento", async ({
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
  const staffResponse = await staffLogin;
  expect(staffResponse.status()).toBe(200);
  const staffToken = (await staffResponse.json()).accessToken as string;
  await expect(
    page.getByRole("heading", { name: "Calendário de atendimentos" }),
  ).toBeVisible();

  const suffix = Date.now().toString(36);
  const email = `agreement-${suffix}@example.test`;
  const password = `Qa!9${randomBytes(16).toString("hex")}`;
  const memberName = `Profissional acordo ${suffix}`;
  const account = await post(
    request,
    "/api/contas/convites",
    { nome: memberName, email, gerenciaContas: false },
    staffToken,
    200,
  );
  const defined = await request.post(env.apiUrl + "/api/acesso/definir-senha", {
    data: { token: account.token, senha: password },
  });
  expect(defined.status()).toBe(204);
  const company = await post(
    request,
    "/api/v2/empresas",
    { nome: `Empresa acordo ${suffix}` },
    staffToken,
  );
  pilot(company.id, true);
  let bookingId: string | null = null;
  let memberContext: BrowserContext | undefined;
  try {
    const space = await post(
      request,
      `/api/v2/empresas/${company.id}/espacos`,
      { nome: `Sala acordo ${suffix}` },
      staffToken,
    );
    const date = new Date(Date.now() + 7 * 86400000).toISOString().slice(0, 10);
    const dayOfWeek = new Date(`${date}T12:00:00Z`).getUTCDay();
    memberContext = await browser.newContext();
    const memberPage = await memberContext.newPage();
    await memberPage.goto(env.uiUrl);
    await memberPage.getByLabel("E-mail", { exact: true }).fill(email);
    await memberPage.getByLabel("Senha", { exact: true }).fill(password);
    await memberPage.getByRole("button", { name: "Entrar na agenda" }).click();
    await expect(
      memberPage.getByRole("heading", { name: "Calendário de atendimentos" }),
    ).toBeVisible();
    const invited = await post(
      request,
      `/api/v2/convites-empresa/empresa/${company.id}`,
      {
        email,
        role: "Profissional",
        periods: [
          { spaceId: space.id, dayOfWeek, startsAt: "08:00", endsAt: "16:00" },
        ],
      },
      staffToken,
    );
    await memberPage
      .getByRole("link", { name: "Empresas", exact: true })
      .click();
    const firstCard = memberPage
      .getByRole("article", { name: `Convite ${company.nome}` })
      .filter({ hasText: "Aguardando resposta" });
    await expect(firstCard).toBeVisible();
    await firstCard.getByRole("button", { name: "Aceitar convite" }).click();
    await memberPage
      .getByRole("dialog")
      .getByRole("button", { name: "Confirmar aceite" })
      .click();
    await expect(
      memberPage
        .getByRole("article", { name: `Convite ${company.nome}` })
        .filter({ hasText: "Aceito" }),
    ).toBeVisible();
    expect(invited.id).toBeTruthy();

    const customer = await post(
      request,
      `/api/v2/empresas/${company.id}/clientes`,
      {
        name: `Cliente acordo ${suffix}`,
        email: `cliente-acordo-${suffix}@example.test`,
        mobile: "11999999999",
      },
      staffToken,
    );
    const service = await post(
      request,
      `/api/v2/empresas/${company.id}/servicos`,
      { name: "Consulta acordo", durationMinutes: 30, price: 70 },
      staffToken,
    );
    const booking = await post(
      request,
      `/api/v2/empresas/${company.id}/agendamentos`,
      {
        customerId: customer.id,
        serviceId: service.id,
        professionalId: invited.inviteeId,
        spaceId: space.id,
        date,
        startTime: "11:00",
      },
      staffToken,
    );
    bookingId = booking.id;

    await page.getByRole("link", { name: "Empresas", exact: true }).click();
    await page
      .getByRole("combobox", { name: "Empresa", exact: true })
      .selectOption(company.id, { timeout: 15000 });
    const currentCard = page.getByRole("article", {
      name: `Convite ${memberName}`,
    });
    await expect(currentCard).toContainText("Aceito");
    await currentCard
      .getByRole("button", { name: "Propor alteração de horários" })
      .click();
    await page.getByLabel("Fim do período 1").fill("10:00");
    await page.getByRole("button", { name: "Propor novos horários" }).click();
    await expect(
      page.getByText("Alteração proposta. O acordo atual continua válido", {
        exact: false,
      }),
    ).toBeVisible();
    const pendingCard = page
      .getByRole("article", { name: `Convite ${memberName}` })
      .filter({ hasText: "Alteração de horários do acordo" });
    await expect(pendingCard).toContainText("11:00");

    await memberPage.reload();
    const amendmentCard = memberPage
      .getByRole("article", { name: `Convite ${company.nome}` })
      .filter({ hasText: "Alteração de horários do acordo" });
    await expect(amendmentCard).toContainText("Acordo atual até o aceite");
    await expect(amendmentCard).toContainText("11:00");
    await amendmentCard
      .getByRole("button", { name: "Aceitar convite" })
      .click();
    await memberPage
      .getByRole("dialog")
      .getByRole("button", { name: "Confirmar aceite" })
      .click();
    await expect(amendmentCard).toContainText(
      "Resolva os atendimentos futuros",
    );
    await memberPage
      .getByRole("dialog")
      .getByRole("button", { name: "Voltar" })
      .click();

    const cancelled = await request.put(
      `${env.apiUrl}/api/v2/empresas/${company.id}/agendamentos/${bookingId}/cancelar`,
      { headers: { Authorization: `Bearer ${staffToken}` } },
    );
    expect(cancelled.status()).toBe(200);
    bookingId = null;
    await amendmentCard
      .getByRole("button", { name: "Atualizar atendimentos afetados" })
      .click();
    await expect(amendmentCard).toContainText(
      "Nenhum atendimento futuro precisa de resolução",
    );
    await amendmentCard
      .getByRole("button", { name: "Aceitar convite" })
      .click();
    await memberPage
      .getByRole("dialog")
      .getByRole("button", { name: "Confirmar aceite" })
      .click();
    await expect(amendmentCard).toContainText("Aceito");
    await expect(
      memberPage.getByText("Substituído por novo acordo"),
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
      await memberContext?.close().catch(() => {});
    }
  }
});
