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
  await expect(
    page.getByRole("heading", { name: "Calendário de atendimentos" }),
  ).toBeVisible();
  return (await result.json()).accessToken as string;
}

async function post(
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

test("caixa local captura confirmação e interrompe lembretes ao cancelar", async ({
  page,
  request,
}) => {
  test.setTimeout(180000);
  const token = await login(page);
  const suffix = Date.now().toString(36);
  const customerName = `Cliente comunicação ${suffix}`;
  const customer = await post(request, token, "/api/v2/particular/clientes", {
    name: customerName,
    email: `comunicacao-${suffix}@example.test`,
    mobile: "11999999999",
  });
  const service = await post(request, token, "/api/v2/particular/servicos", {
    name: `Consulta comunicação ${suffix}`,
    durationMinutes: 30,
    price: 40,
  });
  const date = new Date(Date.now() + 3 * 86400000).toISOString().slice(0, 10);
  const headers = { Authorization: `Bearer ${token}` };
  const occupiedResponse = await request.get(
    `${env.apiUrl}/api/v2/particular/agendamentos?from=${date}&to=${date}`,
    { headers },
  );
  expect(occupiedResponse.status()).toBe(200);
  const occupied = (await occupiedResponse.json()) as {
    startTime: string;
    endTime: string;
    status: string;
  }[];
  const minute = (value: string) =>
    Number(value.slice(0, 2)) * 60 + Number(value.slice(3, 5));
  const start = Array.from(
    { length: 10 },
    (_, index) => 12 * 60 + index * 30,
  ).find(
    (candidate) =>
      !occupied.some(
        (item) =>
          item.status !== "Cancelado" &&
          minute(item.startTime) < candidate + 30 &&
          minute(item.endTime) > candidate,
      ),
  );
  expect(start).toBeDefined();
  const startTime = `${String(Math.floor(start! / 60)).padStart(2, "0")}:${String(start! % 60).padStart(2, "0")}`;
  const booking = await post(
    request,
    token,
    "/api/v2/particular/agendamentos",
    {
      customerId: customer.id,
      serviceId: service.id,
      date,
      startTime,
    },
  );
  await expect
    .poll(
      async () => {
        const response = await request.get(
          `${env.apiUrl}/api/v2/particular/comunicacao?status=Captured`,
          { headers },
        );
        const data = (await response.json()) as {
          items: { bookingId: string; kind: string }[];
        };
        return data.items.some(
          (item) =>
            item.bookingId === booking.id && item.kind === "Confirmation",
        );
      },
      { timeout: 60000, intervals: [1000, 3000, 5000] },
    )
    .toBe(true);

  await page.getByRole("link", { name: "Comunicação", exact: true }).click();
  await expect(
    page.getByText("Estas mensagens não foram enviadas por e-mail ao cliente."),
  ).toBeVisible();
  await page.getByLabel("Estado").selectOption("Captured");
  await expect(
    page.getByRole("article", { name: `Confirmação para ${customerName}` }),
  ).toContainText("Capturado na caixa de testes");

  const cancelled = await request.put(
    `${env.apiUrl}/api/v2/particular/agendamentos/${booking.id}/cancelar`,
    { headers },
  );
  expect(cancelled.status()).toBe(200);
  await expect
    .poll(
      async () => {
        const response = await request.get(
          `${env.apiUrl}/api/v2/particular/comunicacao?status=Captured`,
          { headers },
        );
        const data = (await response.json()) as {
          items: { bookingId: string; kind: string }[];
        };
        return data.items.some(
          (item) => item.bookingId === booking.id && item.kind === "Cancelled",
        );
      },
      { timeout: 60000, intervals: [1000, 3000, 5000] },
    )
    .toBe(true);
  await page.getByRole("button", { name: "Atualizar comunicação" }).click();
  await expect(
    page.getByRole("article", { name: `Cancelamento para ${customerName}` }),
  ).toBeVisible();
  await page.getByLabel("Estado").selectOption("Cancelled");
  await expect(
    page.getByRole("article", {
      name: `Lembrete 24 horas para ${customerName}`,
    }),
  ).toBeVisible();
  await expect(
    page.getByRole("article", { name: `Lembrete 1 hora para ${customerName}` }),
  ).toBeVisible();
});
