import { test, expect, type APIRequestContext } from "@playwright/test";
import fs from "node:fs";
import path from "node:path";

const env = JSON.parse(
  fs.readFileSync(
    process.env.QA_ENV_FILE || path.resolve("../work/ui-qa/environment.json"),
    "utf8",
  ),
);

async function freeHalfHour(
  request: APIRequestContext,
  endpoint: string,
  date: string,
  token: string,
) {
  const response = await request.get(
    `${env.apiUrl}${endpoint}?from=${date}&to=${date}`,
    { headers: { Authorization: `Bearer ${token}` } },
  );
  expect(response.status()).toBe(200);
  const occupied = (await response.json()) as {
    startTime: string;
    endTime: string;
    status: string;
  }[];
  const minute = (time: string) =>
    Number(time.slice(0, 2)) * 60 + Number(time.slice(3, 5));
  for (let start = 12 * 60; start < 17 * 60; start += 30) {
    if (
      occupied.some(
        (item) =>
          item.status !== "Cancelado" &&
          minute(item.startTime) < start + 30 &&
          minute(item.endTime) > start,
      )
    )
      continue;
    const format = (value: number) =>
      `${String(Math.floor(value / 60)).padStart(2, "0")}:${String(value % 60).padStart(2, "0")}`;
    return {
      start: format(start),
      interval: `${format(start)}–${format(start + 30)}`,
    };
  }
  throw new Error(
    "Não sobrou horário de QA nesta data; crie outra sessão isolada.",
  );
}

test("agenda contextual substitui o protótipo nos contextos particular e empresarial", async ({
  page,
  request,
}) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  let releaseZone!: () => void;
  const zoneGate = new Promise<void>((resolve) => {
    releaseZone = resolve;
  });
  await page.route("**/api/v2/fuso-horario", async (route) => {
    await zoneGate;
    await route.continue();
  });
  await page.goto(env.uiUrl);
  await page
    .getByLabel("E-mail", { exact: true })
    .fill(env.accounts.staff.email);
  await page
    .getByLabel("Senha", { exact: true })
    .fill(env.accounts.staff.password);
  const login = page.waitForResponse(
    (response) => response.url() === `${env.apiUrl}/api/auth/login`,
  );
  await page.getByRole("button", { name: "Entrar na agenda" }).click();
  const token = (await (await login).json()).accessToken as string;
  await expect(
    page.getByRole("heading", { name: "Calendário de atendimentos" }),
  ).toBeVisible();
  await expect(page.getByRole("link", { name: "Prestadores" })).toHaveCount(0);
  await page.getByLabel("Data de referência").fill(env.seedDate);
  const zoneResponse = page.waitForResponse(
    (response) => response.url() === `${env.apiUrl}/api/v2/fuso-horario`,
  );
  releaseZone();
  expect((await zoneResponse).status()).toBe(200);
  await expect(
    page.getByLabel("Data do atendimento", { exact: true }),
  ).toHaveValue(env.seedDate);
  await page.getByRole("button", { name: "Dia", exact: true }).click();
  await expect(
    page.locator(".context-calendar-appointment").first(),
  ).toContainText("Cliente particular QA");
  const personalSlot = await freeHalfHour(
    request,
    "/api/v2/particular/agendamentos",
    env.seedDate,
    token,
  );

  await page
    .getByRole("combobox", { name: "Cliente", exact: true })
    .selectOption({
      label: "Cliente particular QA",
    });
  await page
    .getByRole("combobox", { name: "Serviço", exact: true })
    .selectOption({
      label: "Consulta particular QA",
    });
  await page
    .getByLabel("Data do atendimento", { exact: true })
    .fill(env.seedDate);
  await page
    .getByLabel("Hora de início", { exact: true })
    .fill(personalSlot.start);
  const personal = page.waitForResponse(
    (response) =>
      response.url() === `${env.apiUrl}/api/v2/particular/agendamentos` &&
      response.request().method() === "POST",
  );
  await page
    .getByRole("button", { name: "Criar atendimento", exact: true })
    .click();
  expect((await personal).status()).toBe(201);
  await expect(
    page
      .locator(".context-calendar-appointment")
      .filter({ hasText: personalSlot.interval })
      .filter({ hasText: "Agendado" }),
  ).toHaveCount(1);

  await page
    .getByRole("combobox", { name: "Agenda", exact: true })
    .selectOption(env.companyId);
  await expect(
    page.locator(".context-calendar-appointment").first(),
  ).toContainText("Cliente empresa QA");
  await expect(
    page
      .locator(".context-calendar-appointment")
      .filter({ hasText: "Cliente particular QA" }),
  ).toHaveCount(0);
  const companySlot = await freeHalfHour(
    request,
    `/api/v2/empresas/${env.companyId}/agendamentos`,
    env.seedDate,
    token,
  );
  await page
    .getByRole("combobox", { name: "Profissional", exact: true })
    .selectOption(env.professionalId);
  await page
    .getByRole("combobox", { name: "Cadeira ou sala e período acordado" })
    .selectOption("0");
  await page
    .getByRole("combobox", { name: "Cliente da empresa" })
    .selectOption({
      label: "Cliente empresa QA",
    });
  await page
    .getByRole("combobox", { name: "Serviço da empresa" })
    .selectOption({
      label: "Consulta empresa QA",
    });
  await page.getByLabel("Hora de início na empresa").fill(companySlot.start);
  const company = page.waitForResponse(
    (response) =>
      response.url() ===
        `${env.apiUrl}/api/v2/empresas/${env.companyId}/agendamentos` &&
      response.request().method() === "POST",
  );
  await page
    .getByRole("button", { name: "Criar atendimento na empresa", exact: true })
    .click();
  expect((await company).status()).toBe(201);
  await expect(
    page
      .locator(".context-calendar-appointment")
      .filter({ hasText: companySlot.interval })
      .filter({ hasText: "Agendado" }),
  ).toHaveCount(1);

  for (const endpoint of [
    "/api/clientes",
    "/api/servicos",
    "/api/prestadores",
    "/api/agendamentos",
    "/api/assistente/status",
  ]) {
    const old = await request.get(env.apiUrl + endpoint, {
      headers: { Authorization: `Bearer ${token}` },
    });
    expect(old.status(), endpoint).toBe(404);
  }
  const logout = page.getByRole("button", { name: "Sair", exact: true });
  await logout.scrollIntoViewIfNeeded();
  await expect(logout).toBeInViewport();
  await logout.click();
  await expect(
    page.getByRole("button", { name: "Entrar na agenda" }),
  ).toBeVisible();
});
