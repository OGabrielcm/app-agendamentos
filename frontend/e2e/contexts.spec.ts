import { test, expect } from "@playwright/test";
import fs from "node:fs";
import path from "node:path";

const env = JSON.parse(
  fs.readFileSync(
    process.env.QA_ENV_FILE || path.resolve("../work/ui-qa/environment.json"),
    "utf8",
  ),
);

test("calendário v2 abre sem agenda legada e separa o contexto particular", async ({
  page,
}) => {
  await page.route("**/api/agendamentos?**", (route) =>
    route.fulfill({ status: 403, body: "{}" }),
  );
  await page.goto(`${env.uiUrl}/#/agenda-v2`);
  await page
    .getByLabel("E-mail", { exact: true })
    .fill(env.accounts.staff.email);
  await page
    .getByLabel("Senha", { exact: true })
    .fill(env.accounts.staff.password);
  await page.getByRole("button", { name: "Entrar na agenda" }).click();
  await expect(
    page.getByRole("heading", { name: "Calendário de atendimentos" }),
  ).toBeVisible();
  await expect(
    page.getByRole("combobox", { name: "Agenda", exact: true }),
  ).toHaveValue("mine");

  await page.getByRole("link", { name: "Atuação v2" }).click();
  await expect(page.getByRole("heading", { name: "Atuação v2" })).toBeVisible();
  const customerName = `Cliente particular ${Date.now()}`;
  await page.getByLabel("Nome do cliente").fill(customerName);
  await page.getByLabel("E-mail do cliente").fill("particular@example.test");
  await page.getByLabel("Celular do cliente").fill("85999999999");
  await page.getByRole("button", { name: "Cadastrar cliente" }).click();
  await expect(
    page.getByRole("listitem").filter({ hasText: customerName }),
  ).toBeVisible();
  const serviceName = `Serviço particular ${Date.now()}`;
  await page.getByLabel("Nome do serviço").fill(serviceName);
  await page.getByLabel("Duração em minutos").fill("40");
  await page.getByLabel("Preço em reais").fill("55");
  await page.getByRole("button", { name: "Cadastrar serviço" }).click();
  await expect(
    page.getByRole("listitem").filter({ hasText: serviceName }),
  ).toBeVisible();

  await page.getByRole("link", { name: "Empresas", exact: true }).click();
  const companyName = `Empresa contexto ${Date.now()}`;
  await page.getByLabel("Nova empresa").fill(companyName);
  await page.getByRole("button", { name: "Criar rascunho" }).click();
  await expect(page.getByRole("heading", { name: companyName })).toBeVisible();

  await page.getByRole("link", { name: "Atuação v2" }).click();
  await page
    .getByRole("combobox", { name: "Atuação", exact: true })
    .selectOption({ label: companyName });
  await expect(
    page.getByText("Nenhum cliente cadastrado neste contexto."),
  ).toBeVisible();
  await expect(
    page.getByText("Nenhum serviço cadastrado neste contexto."),
  ).toBeVisible();
  await expect(page.getByText("Esta empresa está em rascunho.")).toBeVisible();
  await expect(
    page.getByRole("button", { name: "Cadastrar cliente" }),
  ).toHaveCount(0);
  await expect(
    page.getByRole("button", { name: "Cadastrar serviço" }),
  ).toHaveCount(0);
  await page
    .getByRole("combobox", { name: "Atuação", exact: true })
    .selectOption("personal");
  await expect(
    page.getByRole("listitem").filter({ hasText: customerName }),
  ).toBeVisible();
  await expect(
    page.getByRole("listitem").filter({ hasText: serviceName }),
  ).toBeVisible();
  const bookingDate = new Date(Date.now() + 7 * 86400000)
    .toISOString()
    .slice(0, 10);
  let submitted = false;
  await page.route("**/api/v2/particular/agendamentos", async (route) => {
    if (route.request().method() !== "POST") {
      await route.continue();
      return;
    }
    const payload = route.request().postDataJSON();
    expect(payload).toMatchObject({ date: bookingDate, startTime: "10:30" });
    submitted = true;
    await route.fulfill({
      status: 201,
      contentType: "application/json",
      body: JSON.stringify({ id: "00000000-0000-0000-0000-000000000001" }),
    });
  });
  await page.getByRole("link", { name: "Calendário v2" }).click();
  await page
    .getByRole("combobox", { name: "Cliente", exact: true })
    .selectOption({
      label: customerName,
    });
  await page
    .getByRole("combobox", { name: "Serviço", exact: true })
    .selectOption({
      label: serviceName,
    });
  await page.getByLabel("Data do atendimento").fill(bookingDate);
  await page.getByLabel("Hora de início").fill("10:30");
  await page.getByRole("button", { name: "Criar atendimento" }).click();
  await expect(
    page.getByText("Atendimento criado na sua agenda particular."),
  ).toBeVisible();
  expect(submitted).toBe(true);
  const pastDate = new Date(Date.now() - 7 * 86400000)
    .toISOString()
    .slice(0, 10);
  const bookingId = "00000000-0000-0000-0000-000000000002";
  let recorded = false;
  await page.route("**/api/v2/minha-agenda?**", (route) =>
    route.fulfill({
      status: 200,
      contentType: "application/json",
      body: JSON.stringify({
        bookings: [
          {
            id: bookingId,
            companyId: null,
            companyName: null,
            customerName,
            serviceName,
            date: pastDate,
            startTime: "08:00:00",
            endTime: "08:40:00",
            status: recorded ? "NaoCompareceu" : "Agendado",
          },
        ],
        contractedBlocks: [],
      }),
    }),
  );
  await page.route(
    `**/api/v2/particular/agendamentos/${bookingId}/nao-compareceu`,
    (route) => {
      recorded = true;
      return route.fulfill({
        status: 200,
        contentType: "application/json",
        body: "{}",
      });
    },
  );
  await page.getByLabel("Data de referência").fill(pastDate);
  await page.getByRole("button", { name: "Cliente não compareceu" }).click();
  await page.getByRole("button", { name: "Confirmar resultado" }).click();
  await expect(page.getByText("Não compareceu")).toBeVisible();
  expect(recorded).toBe(true);
});
