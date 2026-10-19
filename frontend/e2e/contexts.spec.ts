import { test, expect, type Page } from "@playwright/test";
import fs from "node:fs";
import path from "node:path";
import { today } from "../src/shared/time";

const env = JSON.parse(
  fs.readFileSync(
    process.env.QA_ENV_FILE || path.resolve("../work/ui-qa/environment.json"),
    "utf8",
  ),
);

test("cliente consulta e cancela pelo próprio link sem criar conta", async ({
  page,
}) => {
  const token = "A".repeat(64);
  let cancelled = false;
  await page.route("**/api/v2/cliente/atendimento/consultar", async (route) => {
    expect(route.request().postDataJSON()).toEqual({ token });
    await route.fulfill({
      status: 200,
      contentType: "application/json",
      body: JSON.stringify({
        customerName: "Marina",
        serviceName: "Corte",
        professionalName: "João",
        companyName: "Barbearia",
        date: "2030-08-15",
        startTime: "10:00:00",
        endTime: "10:30:00",
        status: cancelled ? "Cancelado" : "Agendado",
        canCancel: !cancelled,
        lateIfCancelledNow: true,
        lateCancellation: cancelled,
      }),
    });
  });
  await page.route("**/api/v2/cliente/atendimento/cancelar", async (route) => {
    expect(route.request().postDataJSON()).toEqual({
      token,
      note: "Não poderei ir",
    });
    cancelled = true;
    await route.fulfill({
      status: 200,
      contentType: "application/json",
      body: "{}",
    });
  });
  await page.goto(`${env.uiUrl}/#/atendimento/${token}`);
  await expect(
    page.getByRole("heading", { name: "Seu atendimento" }),
  ).toBeVisible();
  await expect(page.getByText("Com João · Barbearia")).toBeVisible();
  await page.getByRole("button", { name: "Cancelar atendimento" }).click();
  await expect(
    page.getByText(/cancelamento será registrado como tardio/),
  ).toBeVisible();
  await page
    .getByLabel("Mensagem para o profissional (opcional)")
    .fill("Não poderei ir");
  await page.getByRole("button", { name: "Confirmar cancelamento" }).click();
  await expect(page.getByText("Situação: cancelado.")).toBeVisible();
  await expect(
    page.getByRole("button", { name: "Cancelar atendimento" }),
  ).toHaveCount(0);
});

test("profissional recebe link individual e abre WhatsApp manualmente", async ({
  page,
}) => {
  const date = new Date(Date.now() + 10 * 86400000).toISOString().slice(0, 10);
  const bookingId = "00000000-0000-0000-0000-000000000321";
  const token = "B".repeat(64);
  const zoneId =
    new Date().getUTCHours() < 12 ? "Etc/GMT+12" : "Pacific/Kiritimati";
  await page.route("**/api/auth/session", (route) =>
    route.fulfill({
      status: 200,
      contentType: "application/json",
      body: JSON.stringify({
        accessToken: "teste-de-interface",
        expiresAt: new Date(Date.now() + 3600000).toISOString(),
        usuario: {
          id: "00000000-0000-0000-0000-000000000111",
          nome: "Profissional",
          gerenciaContas: false,
        },
      }),
    }),
  );
  await page.route("**/api/v2/fuso-horario", (route) =>
    route.fulfill({
      status: 200,
      contentType: "application/json",
      body: JSON.stringify({ timeZoneId: zoneId }),
    }),
  );
  await page.route("**/api/v2/empresas", (route) =>
    route.fulfill({ status: 200, contentType: "application/json", body: "[]" }),
  );
  for (const resource of ["clientes", "servicos"]) {
    await page.route(`**/api/v2/particular/${resource}`, (route) =>
      route.fulfill({
        status: 200,
        contentType: "application/json",
        body: "[]",
      }),
    );
  }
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
            customerName: "Marina",
            serviceName: "Corte",
            date,
            startTime: "10:00:00",
            endTime: "10:30:00",
            status: "Agendado",
            cancelledByCustomer: false,
            cancellationNote: null,
          },
        ],
        contractedBlocks: [],
      }),
    }),
  );
  await page.route(
    `**/api/v2/particular/agendamentos/${bookingId}/link-cliente`,
    (route) =>
      route.fulfill({
        status: 200,
        contentType: "application/json",
        body: JSON.stringify({
          token,
          customerName: "Marina",
          mobile: "11999999999",
        }),
      }),
  );
  await Promise.all([
    page.waitForResponse((response) =>
      response.url().includes("/api/v2/fuso-horario"),
    ),
    page.goto(`${env.uiUrl}/#/agenda-v2`),
  ]);
  await expect(page.getByLabel("Data de referência")).toHaveValue(
    today(zoneId),
  );
  await page.getByLabel("Data de referência").fill(date);
  await expect(page.getByRole("heading", { name: "Marina" })).toBeVisible();
  await page.getByRole("button", { name: "Link para o cliente" }).click();
  await expect(page.getByLabel("Link do atendimento")).toHaveValue(
    new RegExp(`#/atendimento/${token}$`),
  );
  await expect(
    page.getByRole("link", { name: "Abrir WhatsApp" }),
  ).toHaveAttribute("href", /wa\.me\/5511999999999\?text=/);
  await expect(
    page.getByText("O envio pelo WhatsApp é manual.", { exact: false }),
  ).toBeVisible();
});

test("agenda abre sem protótipo e separa o contexto particular", async ({
  page,
}) => {
  test.setTimeout(180000);
  let legacyReads = 0;
  await page.route("**/api/agendamentos?**", (route) => {
    legacyReads++;
    return route.fulfill({ status: 403, body: "{}" });
  });
  await page.goto(`${env.uiUrl}/#/agenda`);
  await page
    .getByLabel("E-mail", { exact: true })
    .fill(env.accounts.staff.email);
  await page
    .getByLabel("Senha", { exact: true })
    .fill(env.accounts.staff.password);
  const loginResponse = page.waitForResponse(
    (response) => response.url() === `${env.apiUrl}/api/auth/login`,
  );
  await page.getByRole("button", { name: "Entrar na agenda" }).click();
  const firstLogin = await loginResponse;
  if (firstLogin.status() === 429) {
    // A suíte usa um IP e a API preserva o limite real de login no QA.
    const seconds = Number(firstLogin.headers()["retry-after"] || "60");
    await page.waitForTimeout((Number.isFinite(seconds) ? seconds : 60) * 1000);
    const retry = page.waitForResponse(
      (response) => response.url() === `${env.apiUrl}/api/auth/login`,
    );
    await page.getByRole("button", { name: "Entrar na agenda" }).click();
    expect((await retry).status()).toBe(200);
  } else {
    expect(firstLogin.status()).toBe(200);
  }
  await expect(
    page.getByRole("heading", { name: "Calendário de atendimentos" }),
  ).toBeVisible();
  await expect(
    page.getByRole("combobox", { name: "Agenda", exact: true }),
  ).toHaveValue("mine");

  await page.getByRole("link", { name: "Atuação" }).click();
  await expect(page.getByRole("heading", { name: "Atuação" })).toBeVisible();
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

  await page.getByRole("link", { name: "Atuação" }).click();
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
  await page.getByRole("link", { name: "Agenda", exact: true }).click();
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
  await checkPersonalSeries(page, bookingDate, customerName, serviceName);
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
  await checkCompanyBooking(page);
  expect(legacyReads).toBe(0);
});

async function checkPersonalSeries(
  page: Page,
  firstDate: string,
  customerName: string,
  serviceName: string,
) {
  const plusDays = (days: number) => {
    const date = new Date(firstDate + "T12:00:00Z");
    date.setUTCDate(date.getUTCDate() + days);
    return date.toISOString().slice(0, 10);
  };
  let previews = 0;
  let created = false;
  let createAttempts = 0;
  await page.route(
    "**/api/v2/particular/agendamentos/serie/previa",
    (route) => {
      const payload = route.request().postDataJSON();
      previews++;
      expect(payload.occurrences).toHaveLength(3);
      if (previews === 1)
        expect(
          payload.occurrences.map((item: { date: string }) => item.date),
        ).toEqual([firstDate, plusDays(15), plusDays(30)]);
      else
        expect(
          payload.occurrences.map((item: { date: string }) => item.date),
        ).toEqual([firstDate, plusDays(30), plusDays(37)]);
      return route.fulfill({
        status: 200,
        contentType: "application/json",
        body: JSON.stringify({
          canCreate: previews > 1,
          occurrences: payload.occurrences.map(
            (item: { date: string; startTime: string }, index: number) => ({
              index: index + 1,
              ...item,
              canCreate: previews > 1 || index !== 1,
              issue: previews === 1 && index === 1 ? "Horário ocupado." : null,
            }),
          ),
        }),
      });
    },
  );
  await page.route("**/api/v2/particular/agendamentos/serie", (route) => {
    const payload = route.request().postDataJSON();
    expect(
      payload.occurrences.map((item: { date: string }) => item.date),
    ).toEqual([firstDate, plusDays(30), plusDays(37)]);
    createAttempts++;
    if (createAttempts === 1)
      return route.fulfill({
        status: 409,
        contentType: "application/json",
        body: JSON.stringify({
          codigo: "SERIE_REVISAR",
          mensagem: "A série mudou. Confira todas as datas antes de confirmar.",
        }),
      });
    created = true;
    return route.fulfill({
      status: 201,
      contentType: "application/json",
      body: JSON.stringify({
        seriesId: "00000000-0000-0000-0000-000000000030",
        bookings: [],
      }),
    });
  });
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
  await page.getByLabel("Data do atendimento").fill(firstDate);
  await page.getByLabel("Hora de início").fill("10:30");
  await page
    .getByRole("checkbox", { name: "Repetir este atendimento" })
    .check();
  await page
    .getByRole("combobox", { name: "Frequência" })
    .selectOption("fifteenDays");
  await page.getByLabel("Quantidade de atendimentos").fill("3");
  await page.getByRole("button", { name: "Montar datas" }).click();
  await expect(page.locator(".series-preview-row")).toHaveCount(3);
  await page.getByRole("button", { name: "Conferir todas as datas" }).click();
  await expect(page.getByText("Horário ocupado.")).toBeVisible();
  await expect(
    page.getByRole("button", { name: "Confirmar 3 atendimentos" }),
  ).toBeDisabled();
  await page.getByRole("checkbox", { name: "Incluir ocorrência 2" }).uncheck();
  await page
    .getByRole("button", { name: "Adicionar outra data para completar" })
    .click();
  await page.getByRole("button", { name: "Conferir todas as datas" }).click();
  await expect(
    page.getByText("Todas as datas escolhidas passaram na conferência."),
  ).toBeVisible();
  await page.getByRole("button", { name: "Confirmar 3 atendimentos" }).click();
  await expect(
    page.getByText("A série mudou. Confira todas as datas antes de confirmar."),
  ).toBeVisible();
  await expect(
    page.getByRole("button", { name: "Confirmar 3 atendimentos" }),
  ).toBeDisabled();
  await page.getByRole("button", { name: "Conferir todas as datas" }).click();
  await page.getByRole("button", { name: "Confirmar 3 atendimentos" }).click();
  await expect(
    page.getByText("3 atendimentos criados na sua agenda particular."),
  ).toBeVisible();
  expect(created).toBe(true);

  await page.getByLabel("Data do atendimento").fill("2027-01-31");
  await page
    .getByRole("combobox", { name: "Frequência" })
    .selectOption("monthly");
  await page
    .getByRole("combobox", { name: "Se o dia não existir no mês" })
    .selectOption("skip");
  await page.getByRole("button", { name: "Montar datas" }).click();
  const listedDates = () =>
    page
      .locator(".series-preview-row input[type=date]")
      .evaluateAll((items) =>
        items.map((item) => (item as HTMLInputElement).value),
      );
  expect(await listedDates()).toEqual([
    "2027-01-31",
    "2027-03-31",
    "2027-05-31",
  ]);
  await page
    .getByRole("combobox", { name: "Se o dia não existir no mês" })
    .selectOption("last");
  await page.getByRole("button", { name: "Montar datas" }).click();
  expect(await listedDates()).toEqual([
    "2027-01-31",
    "2027-02-28",
    "2027-03-31",
  ]);
  await page.getByLabel("Data do atendimento").fill("2027-02-01");
  await page
    .getByRole("combobox", { name: "Frequência" })
    .selectOption("twoWeeks");
  await page.getByRole("button", { name: "Montar datas" }).click();
  expect(await listedDates()).toEqual([
    "2027-02-01",
    "2027-02-15",
    "2027-03-01",
  ]);
  await page
    .getByRole("combobox", { name: "Frequência" })
    .selectOption("weekdays");
  await page.getByRole("checkbox", { name: "Seg", exact: true }).check();
  await page.getByRole("checkbox", { name: "Qui", exact: true }).check();
  await page.getByRole("button", { name: "Montar datas" }).click();
  expect(await listedDates()).toEqual([
    "2027-02-01",
    "2027-02-04",
    "2027-02-08",
  ]);
}

async function checkCompanyBooking(page: Page) {
  const companyId = "00000000-0000-0000-0000-000000000101";
  const professionalId = "00000000-0000-0000-0000-000000000102";
  const spaceId = "00000000-0000-0000-0000-000000000103";
  const customerId = "00000000-0000-0000-0000-000000000104";
  const serviceId = "00000000-0000-0000-0000-000000000105";
  const bookingDate = new Date(Date.now() + 10 * 86400000)
    .toISOString()
    .slice(0, 10);
  const pastCompanyDate = new Date(Date.now() - 7 * 86400000)
    .toISOString()
    .slice(0, 10);
  let created = false;
  let showPastCompany = false;
  let canManageCompany = false;
  let companyRecorded = false;
  let attempts = 0;
  await page.route("**/api/v2/empresas", (route) =>
    route.fulfill({
      status: 200,
      contentType: "application/json",
      body: JSON.stringify([
        {
          id: companyId,
          nome: "Barbearia teste",
          acesso: "Proprietario",
          modoCatalogo: "Centralizado",
        },
      ]),
    }),
  );
  await page.route(
    `**/api/v2/empresas/${companyId}/agendamentos/opcoes?**`,
    (route) =>
      route.fulfill({
        status: 200,
        contentType: "application/json",
        body: JSON.stringify({
          canCreate: true,
          subscriptionActive: true,
          professionals: [
            {
              id: professionalId,
              name: "João",
              periods: [
                {
                  spaceId,
                  spaceName: "Cadeira 1",
                  startsAt: "08:00:00",
                  endsAt: "18:00:00",
                },
              ],
            },
          ],
        }),
      }),
  );
  await page.route(`**/api/v2/empresas/${companyId}/clientes`, (route) =>
    route.fulfill({
      status: 200,
      contentType: "application/json",
      body: JSON.stringify([{ id: customerId, name: "Maria", active: true }]),
    }),
  );
  await page.route(`**/api/v2/empresas/${companyId}/servicos`, (route) =>
    route.fulfill({
      status: 200,
      contentType: "application/json",
      body: JSON.stringify([
        {
          id: serviceId,
          name: "Corte",
          active: true,
          durationMinutes: 40,
          price: 50,
          professionalOwnerId: null,
        },
      ]),
    }),
  );
  await page.route(
    `**/api/v2/empresas/${companyId}/agenda/configuracao`,
    (route) =>
      route.fulfill({
        status: 200,
        contentType: "application/json",
        body: JSON.stringify({
          allowCustomerOverlap: true,
          cancellationNoticeHours: 12,
        }),
      }),
  );
  await page.route(`**/api/v2/empresas/${companyId}/agendamentos?**`, (route) =>
    route.fulfill({
      status: 200,
      contentType: "application/json",
      body: JSON.stringify(
        created
          ? [
              {
                id: "00000000-0000-0000-0000-000000000106",
                professionalId,
                professionalName: "João",
                spaceName: "Cadeira 1",
                customerName: "Maria",
                serviceName: "Corte",
                date: showPastCompany ? pastCompanyDate : bookingDate,
                startTime: "10:00:00",
                endTime: "10:40:00",
                status: companyRecorded ? "NaoCompareceu" : "Agendado",
                canManage: canManageCompany,
              },
            ]
          : [],
      ),
    }),
  );
  await page.route(`**/api/v2/empresas/${companyId}/agendamentos`, (route) => {
    if (route.request().method() !== "POST") return route.continue();
    const payload = route.request().postDataJSON();
    expect(payload).toMatchObject({
      customerId,
      serviceId,
      professionalId,
      spaceId,
      date: bookingDate,
      startTime: "10:00",
      confirmSimultaneous: attempts > 0,
    });
    attempts++;
    if (attempts === 1)
      return route.fulfill({
        status: 409,
        contentType: "application/json",
        body: JSON.stringify({
          codigo: "CLIENTE_OCUPADO",
          mensagem: "Cliente já tem atendimento no horário.",
        }),
      });
    created = true;
    return route.fulfill({
      status: 201,
      contentType: "application/json",
      body: JSON.stringify({ id: "00000000-0000-0000-0000-000000000106" }),
    });
  });
  await page.reload();
  await expect(
    page.getByRole("heading", { name: "Calendário de atendimentos" }),
  ).toBeVisible();
  await page
    .getByRole("combobox", { name: "Agenda", exact: true })
    .selectOption(companyId);
  await page.getByLabel("Data do atendimento na empresa").fill(bookingDate);
  await page
    .getByRole("combobox", { name: "Profissional", exact: true })
    .selectOption(professionalId);
  await page
    .getByRole("combobox", { name: "Cadeira ou sala e período acordado" })
    .selectOption("0");
  await page
    .getByRole("combobox", { name: "Cliente da empresa" })
    .selectOption(customerId);
  await page
    .getByRole("combobox", { name: "Serviço da empresa" })
    .selectOption(serviceId);
  await page.getByLabel("Hora de início na empresa").fill("10:00");
  await page
    .getByRole("button", { name: "Criar atendimento na empresa" })
    .click();
  await expect(
    page.getByText("Cliente já tem atendimento no horário."),
  ).toBeVisible();
  await expect(
    page.getByRole("button", { name: "Criar atendimento na empresa" }),
  ).toBeDisabled();
  await page
    .getByRole("checkbox", { name: /Confirmar atendimento simultâneo/ })
    .check();
  await page
    .getByRole("button", { name: "Criar atendimento na empresa" })
    .click();
  await expect(
    page.getByText("Atendimento criado na agenda da empresa."),
  ).toBeVisible();
  await expect(page.locator(".context-calendar-appointment")).toContainText(
    "Maria",
  );
  expect(attempts).toBe(2);

  let seriesAttempts = 0;
  await page.route(
    `**/api/v2/empresas/${companyId}/agendamentos/serie/previa`,
    (route) => {
      const payload = route.request().postDataJSON();
      expect(payload).toMatchObject({
        customerId,
        serviceId,
        professionalId,
        spaceId,
      });
      const rows = payload.occurrences as {
        date: string;
        startTime: string;
        confirmSimultaneous: boolean;
      }[];
      expect(rows).toHaveLength(2);
      return route.fulfill({
        status: 200,
        contentType: "application/json",
        body: JSON.stringify({
          canCreate: rows[0].startTime === "11:00",
          occurrences: rows.map((row, index) => ({
            index: index + 1,
            date: row.date,
            startTime: row.startTime,
            canCreate: index > 0 || row.startTime === "11:00",
            issueCode:
              index === 0 && row.startTime === "10:00"
                ? "HORARIO_INDISPONIVEL"
                : null,
            issue:
              index === 0 && row.startTime === "10:00"
                ? "A cadeira já está ocupada."
                : null,
            customerOverlapApproved: false,
          })),
        }),
      });
    },
  );
  await page.route(
    `**/api/v2/empresas/${companyId}/agendamentos/serie`,
    (route) => {
      const payload = route.request().postDataJSON();
      expect(payload.occurrences).toHaveLength(2);
      expect(payload.occurrences[0].startTime).toBe("11:00");
      seriesAttempts++;
      return route.fulfill({
        status: seriesAttempts === 1 ? 409 : 201,
        contentType: "application/json",
        body:
          seriesAttempts === 1
            ? JSON.stringify({
                codigo: "SERIE_REVISAR",
                mensagem: "Confira as datas novamente.",
              })
            : JSON.stringify({
                seriesId: "00000000-0000-0000-0000-000000000107",
                bookings: [],
              }),
      });
    },
  );
  await page
    .getByRole("combobox", { name: "Profissional", exact: true })
    .selectOption(professionalId);
  await page
    .getByRole("combobox", { name: "Cadeira ou sala e período acordado" })
    .selectOption("0");
  await page.getByLabel("Hora de início na empresa").fill("10:00");
  await page
    .getByRole("combobox", { name: "Cliente da empresa" })
    .selectOption(customerId);
  await page
    .getByRole("combobox", { name: "Serviço da empresa" })
    .selectOption(serviceId);
  await page
    .getByRole("checkbox", { name: "Repetir este atendimento na empresa" })
    .check();
  await page.getByLabel("Quantidade de atendimentos").fill("2");
  await page.getByRole("button", { name: "Montar datas" }).click();
  await expect(page.getByText("2 selecionadas")).toBeVisible();
  await page.getByRole("button", { name: "Conferir todas as datas" }).click();
  await expect(page.getByText("A cadeira já está ocupada.")).toBeVisible();
  await expect(
    page.getByRole("button", { name: "Confirmar 2 atendimentos" }),
  ).toBeDisabled();
  await page.getByLabel("Horário", { exact: true }).first().fill("11:00");
  await page.getByRole("button", { name: "Conferir todas as datas" }).click();
  await expect(
    page.getByText("Todas as datas escolhidas passaram na conferência."),
  ).toBeVisible();
  await page.getByRole("button", { name: "Confirmar 2 atendimentos" }).click();
  await expect(page.getByText("Confira as datas novamente.")).toBeVisible();
  await expect(
    page.getByRole("button", { name: "Confirmar 2 atendimentos" }),
  ).toBeDisabled();
  await page.getByRole("button", { name: "Conferir todas as datas" }).click();
  await page.getByRole("button", { name: "Confirmar 2 atendimentos" }).click();
  await expect(
    page.getByText("2 atendimentos criados na empresa."),
  ).toBeVisible();
  expect(seriesAttempts).toBe(2);

  showPastCompany = true;
  await page.getByLabel("Data de referência").fill(pastCompanyDate);
  await expect(page.locator(".context-calendar-appointment")).toContainText(
    "Maria",
  );
  await expect(
    page.getByRole("button", { name: "Cliente não compareceu" }),
  ).toHaveCount(0);
  canManageCompany = true;
  await page.getByRole("button", { name: "Atualizar", exact: true }).click();
  await page.route(
    `**/api/v2/empresas/${companyId}/agendamentos/00000000-0000-0000-0000-000000000106/nao-compareceu`,
    (route) => {
      companyRecorded = true;
      return route.fulfill({
        status: 200,
        contentType: "application/json",
        body: "{}",
      });
    },
  );
  await page.getByRole("button", { name: "Cliente não compareceu" }).click();
  await page.getByRole("button", { name: "Confirmar resultado" }).click();
  await expect(page.locator(".context-calendar-appointment")).toContainText(
    "Não compareceu",
  );
  expect(companyRecorded).toBe(true);
}
