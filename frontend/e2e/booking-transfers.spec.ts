import {
  test,
  expect,
  type APIRequestContext,
  type Page,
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
      "QA automatizado de transferência",
    ],
    { env: variables, stdio: "pipe" },
  );
}

async function loginPage(page: Page) {
  await page.goto(env.uiUrl);
  await page
    .getByLabel("E-mail", { exact: true })
    .fill(env.accounts.staff.email);
  await page
    .getByLabel("Senha", { exact: true })
    .fill(env.accounts.staff.password);
  let pending = page.waitForResponse(
    (item) => item.url() === `${env.apiUrl}/api/auth/login`,
  );
  await page.getByRole("button", { name: "Entrar na agenda" }).click();
  let response = await pending;
  if (response.status() === 429) {
    await page.waitForTimeout(
      Number(response.headers()["retry-after"] || "60") * 1000,
    );
    pending = page.waitForResponse(
      (item) => item.url() === `${env.apiUrl}/api/auth/login`,
    );
    await page.getByRole("button", { name: "Entrar na agenda" }).click();
    response = await pending;
  }
  expect(response.status()).toBe(200);
  return (await response.json()).accessToken as string;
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

async function createPerson(
  request: APIRequestContext,
  staffToken: string,
  suffix: string,
) {
  const email = `transfer-${suffix}@example.test`;
  const password = `Qa!9${randomBytes(16).toString("hex")}`;
  const invitation = await post(
    request,
    "/api/contas/convites",
    { nome: `Profissional ${suffix}`, email, gerenciaContas: false },
    staffToken,
    200,
  );
  const defined = await request.post(env.apiUrl + "/api/acesso/definir-senha", {
    data: { token: invitation.token, senha: password },
  });
  expect(defined.status()).toBe(204);
  let login = await request.post(env.apiUrl + "/api/auth/login", {
    data: { email, senha: password },
  });
  if (login.status() === 429) {
    await new Promise((resolve) =>
      setTimeout(
        resolve,
        Number(login.headers()["retry-after"] || "60") * 1000,
      ),
    );
    login = await request.post(env.apiUrl + "/api/auth/login", {
      data: { email, senha: password },
    });
  }
  expect(login.status()).toBe(200);
  const result = await login.json();
  return {
    id: result.usuario.id as string,
    token: result.accessToken as string,
    name: `Profissional ${suffix}`,
    email,
  };
}

test("empresa transfere atendimento somente após aceite do cliente", async ({
  page,
  request,
}) => {
  test.setTimeout(180000);
  const staffToken = await loginPage(page);
  const suffix = Date.now().toString(36);
  const first = await createPerson(request, staffToken, `${suffix}-a`);
  const second = await createPerson(request, staffToken, `${suffix}-b`);
  const company = await post(
    request,
    "/api/v2/empresas",
    { nome: `Empresa transferência ${suffix}` },
    staffToken,
  );
  pilot(company.id, true);
  try {
    const firstSpace = await post(
      request,
      `/api/v2/empresas/${company.id}/espacos`,
      { nome: `Sala original ${suffix}` },
      staffToken,
    );
    const secondSpace = await post(
      request,
      `/api/v2/empresas/${company.id}/espacos`,
      { nome: `Sala destino ${suffix}` },
      staffToken,
    );
    const date = new Date(Date.now() + 5 * 86400000).toISOString().slice(0, 10);
    const dayOfWeek = new Date(`${date}T12:00:00Z`).getUTCDay();
    for (const [person, space] of [
      [first, firstSpace],
      [second, secondSpace],
    ] as const) {
      const invite = await post(
        request,
        `/api/v2/convites-empresa/empresa/${company.id}`,
        {
          email: person.email,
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
        staffToken,
      );
      await post(
        request,
        `/api/v2/convites-empresa/${invite.id}/aceitar`,
        undefined,
        person.token,
        200,
      );
    }
    const customer = await post(
      request,
      `/api/v2/empresas/${company.id}/clientes`,
      {
        name: `Cliente transferência ${suffix}`,
        email: `cliente-${suffix}@example.test`,
        mobile: "11999999999",
      },
      staffToken,
    );
    const service = await post(
      request,
      `/api/v2/empresas/${company.id}/servicos`,
      { name: `Consulta central ${suffix}`, durationMinutes: 30, price: 85 },
      staffToken,
    );
    const basePath = `/api/v2/empresas/${company.id}/agendamentos`;
    const booking = await post(
      request,
      basePath,
      {
        customerId: customer.id,
        serviceId: service.id,
        professionalId: first.id,
        spaceId: firstSpace.id,
        date,
        startTime: "10:00",
      },
      staffToken,
    );

    await page.reload();
    await page.getByRole("link", { name: "Agenda", exact: true }).click();
    const agenda = page.getByRole("combobox", { name: "Agenda", exact: true });
    await expect(agenda).toBeVisible();
    await agenda.selectOption(company.id);
    await page.getByLabel("Data de referência").fill(date);
    await page.getByRole("button", { name: "Dia", exact: true }).click();
    const card = page
      .getByRole("article")
      .filter({ hasText: `Cliente transferência ${suffix}` });
    await expect(card).toBeVisible();
    await card.getByRole("button", { name: "Proposta de mudança" }).click();
    await card.getByRole("button", { name: "Propor outro horário" }).click();
    await card
      .getByLabel("Profissional da alternativa")
      .selectOption(second.id);
    await card.getByLabel("Espaço da alternativa").selectOption(secondSpace.id);
    await card.getByRole("button", { name: "Criar proposta" }).click();
    await expect(card.getByText(second.name)).toBeVisible();
    const proposal = await request.get(
      `${env.apiUrl}${basePath}/${booking.id}/propostas`,
      {
        headers: { Authorization: `Bearer ${staffToken}` },
      },
    );
    expect((await proposal.json()).proposal.professionalId).toBe(second.id);
    const link = await post(
      request,
      `${basePath}/${booking.id}/link-cliente`,
      undefined,
      staffToken,
      200,
    );
    await page.goto(`${env.uiUrl}/#/atendimento/${link.token}`);
    await expect(page.getByText(first.name)).toBeVisible();
    await expect(page.getByText(second.name)).toBeVisible();
    await page.getByRole("button", { name: "Aceitar novo horário" }).click();
    await page.getByRole("button", { name: "Confirmar novo horário" }).click();
    await expect(
      page.getByRole("heading", { name: "Novo horário aceito" }),
    ).toBeVisible();
    const updated = await request.get(
      `${env.apiUrl}${basePath}/${booking.id}`,
      {
        headers: { Authorization: `Bearer ${staffToken}` },
      },
    );
    expect(updated.status()).toBe(200);
    const moved = await updated.json();
    expect(moved.professionalId).toBe(second.id);
    expect(moved.spaceId).toBe(secondSpace.id);
    const cancelled = await request.put(
      `${env.apiUrl}${basePath}/${booking.id}/cancelar`,
      {
        headers: { Authorization: `Bearer ${staffToken}` },
      },
    );
    expect(cancelled.status()).toBe(200);
  } finally {
    pilot(company.id, false);
  }
});
