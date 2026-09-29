import {
  test,
  expect,
  type Page,
  type APIRequestContext,
} from "@playwright/test";
import fs from "node:fs";
import path from "node:path";

const env = JSON.parse(
  fs.readFileSync(
    process.env.QA_ENV_FILE || path.resolve("../work/ui-qa/environment.json"),
    "utf8",
  ),
);

async function login(page: Page) {
  await page.goto(env.uiUrl);
  await page
    .getByLabel("E-mail", { exact: true })
    .fill(env.accounts.staff.email);
  await page
    .getByLabel("Senha", { exact: true })
    .fill(env.accounts.staff.password);
  let response = page.waitForResponse(
    (item) => item.url() === `${env.apiUrl}/api/auth/login`,
  );
  await page.getByRole("button", { name: "Entrar na agenda" }).click();
  let result = await response;
  if (result.status() === 429) {
    await page.waitForTimeout(
      Number(result.headers()["retry-after"] || "60") * 1000,
    );
    response = page.waitForResponse(
      (item) => item.url() === `${env.apiUrl}/api/auth/login`,
    );
    await page.getByRole("button", { name: "Entrar na agenda" }).click();
    result = await response;
  }
  expect(result.status()).toBe(200);
  return (await result.json()).accessToken as string;
}

async function create(
  request: APIRequestContext,
  token: string,
  endpoint: string,
  data: unknown,
) {
  const response = await request.post(env.apiUrl + endpoint, {
    headers: { Authorization: `Bearer ${token}` },
    data,
  });
  expect(response.status()).toBe(201);
  return response.json();
}

test("equipe propõe horário e cliente aceita pelo link individual", async ({
  page,
  request,
}) => {
  test.setTimeout(180000);
  const token = await login(page);
  const suffix = Date.now().toString(36);
  const customerName = `Cliente proposta ${suffix}`;
  const customer = await create(request, token, "/api/v2/particular/clientes", {
    name: customerName,
    email: `proposta-${suffix}@example.test`,
    mobile: "11999999999",
  });
  const service = await create(request, token, "/api/v2/particular/servicos", {
    name: `Serviço proposta ${suffix}`,
    durationMinutes: 30,
    price: 40,
  });
  const dates = Array.from({ length: 15 }, (_, index) =>
    new Date(Date.now() + (index + 5) * 86400000).toISOString().slice(0, 10),
  );
  const headers = { Authorization: `Bearer ${token}` };
  const calendarResponse = await request.get(
    `${env.apiUrl}/api/v2/minha-agenda?from=${dates[0]}&to=${dates.at(-1)}`,
    { headers },
  );
  expect(calendarResponse.status()).toBe(200);
  const calendar = (await calendarResponse.json()) as {
    bookings: {
      date: string;
      startTime: string;
      endTime: string;
      status: string;
    }[];
    contractedBlocks: { date: string; startTime: string; endTime: string }[];
  };
  const occupied = [
    ...calendar.bookings.filter((item) => item.status !== "Cancelado"),
    ...calendar.contractedBlocks,
  ];
  const minute = (value: string) =>
    Number(value.slice(0, 2)) * 60 + Number(value.slice(3, 5));
  const free = dates.flatMap((date) =>
    Array.from({ length: 10 }, (_, index) => 12 * 60 + index * 30)
      .filter(
        (candidate) =>
          !occupied.some(
            (item) =>
              item.date === date &&
              minute(item.startTime) < candidate + 30 &&
              minute(item.endTime) > candidate,
          ),
      )
      .map((value) => ({ date, minute: value })),
  );
  expect(free.length).toBeGreaterThanOrEqual(2);
  const originalDate = free[0].date;
  const proposedDate = free[1].date;
  const time = (value: number) =>
    `${String(Math.floor(value / 60)).padStart(2, "0")}:${String(value % 60).padStart(2, "0")}`;
  const proposalTime = time(free[1].minute);
  const booking = await create(
    request,
    token,
    "/api/v2/particular/agendamentos",
    {
      customerId: customer.id,
      serviceId: service.id,
      date: originalDate,
      startTime: time(free[0].minute),
    },
  );

  await page.getByLabel("Data de referência").fill(originalDate);
  await page.getByRole("button", { name: "Dia", exact: true }).click();
  const card = page.getByRole("article").filter({ hasText: customerName });
  await expect(card).toBeVisible();
  await card.getByRole("button", { name: "Proposta de mudança" }).click();
  await card.getByRole("button", { name: "Propor outro horário" }).click();
  await card.getByLabel("Nova data").fill(proposedDate);
  await card.getByLabel("Novo início").fill(proposalTime);
  await card.getByRole("button", { name: "Criar proposta" }).click();
  await expect(card.getByText("Aguardando resposta do cliente")).toBeVisible();

  const linkResponse = await request.post(
    `${env.apiUrl}/api/v2/particular/agendamentos/${booking.id}/link-cliente`,
    { headers },
  );
  expect(linkResponse.status()).toBe(200);
  const link = await linkResponse.json();
  await page.goto(`${env.uiUrl}/#/atendimento/${link.token}`);
  await expect(
    page.getByRole("heading", { name: "Proposta de novo horário" }),
  ).toBeVisible();
  await page.getByRole("button", { name: "Aceitar novo horário" }).click();
  await page.getByRole("button", { name: "Confirmar novo horário" }).click();
  await expect(
    page.getByRole("heading", { name: "Novo horário aceito" }),
  ).toBeVisible();
  const updated = await request.get(
    `${env.apiUrl}/api/v2/particular/agendamentos/${booking.id}`,
    { headers },
  );
  expect(updated.status()).toBe(200);
  expect((await updated.json()).date).toBe(proposedDate);
  const oldLink = await request.post(
    `${env.apiUrl}/api/v2/cliente/atendimento/consultar`,
    { data: { token: link.token } },
  );
  expect(oldLink.status()).toBe(404);
  const cancelled = await request.put(
    `${env.apiUrl}/api/v2/particular/agendamentos/${booking.id}/cancelar`,
    { headers },
  );
  expect(cancelled.status()).toBe(200);
});
