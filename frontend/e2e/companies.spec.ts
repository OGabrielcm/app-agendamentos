import { test, expect } from "@playwright/test";
import fs from "node:fs";
import path from "node:path";

const env = JSON.parse(
  fs.readFileSync(
    process.env.QA_ENV_FILE || path.resolve("../work/ui-qa/environment.json"),
    "utf8",
  ),
);

test("empresa em rascunho configura espaços, políticas e atuação do dono", async ({
  page,
}) => {
  await page.goto(env.uiUrl);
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

  await page.getByRole("link", { name: "Empresas", exact: true }).click();
  await expect(
    page.getByRole("heading", { name: "Empresas", exact: true }),
  ).toBeVisible();
  const name = `Empresa QA ${Date.now()}`;
  await page.getByLabel("Nova empresa").fill(name);
  await page.getByRole("button", { name: "Criar rascunho" }).click();
  await expect(page.getByRole("heading", { name })).toBeVisible();
  await expect(
    page.getByText("Empresa sem operação habilitada", { exact: true }),
  ).toBeVisible();

  await page.getByLabel("Novo espaço").fill("Cadeira 1");
  await page.getByRole("button", { name: "Adicionar espaço" }).click();
  await expect(page.getByLabel("Nome do espaço")).toHaveValue("Cadeira 1");
  await expect(page.getByText("1 de 5 espaços ativos")).toBeVisible();

  await page.getByLabel("Nome do espaço").fill("Cadeira principal");
  await page.getByRole("button", { name: "Salvar nome" }).click();
  await expect(page.getByLabel("Nome do espaço")).toHaveValue(
    "Cadeira principal",
  );
  await page.getByRole("button", { name: "Desativar", exact: true }).click();
  await page
    .getByRole("dialog")
    .getByRole("button", { name: "Confirmar" })
    .click();
  await expect(page.getByText("0 de 5 espaços ativos")).toBeVisible();
  await page.getByRole("button", { name: "Ativar", exact: true }).click();
  await page
    .getByRole("dialog")
    .getByRole("button", { name: "Confirmar" })
    .click();
  await expect(page.getByText("1 de 5 espaços ativos")).toBeVisible();

  await page.getByLabel("Modelo do catálogo").selectOption("PorProfissional");
  await page.getByRole("button", { name: "Salvar catálogo" }).click();
  await expect(page.getByLabel("Modelo do catálogo")).toHaveValue(
    "PorProfissional",
  );
  await page.getByLabel("Prazo mínimo para cancelamento (horas)").fill("24");
  await page.getByRole("button", { name: "Salvar política da agenda" }).click();
  await expect(
    page.getByLabel("Prazo mínimo para cancelamento (horas)"),
  ).toHaveValue("24");

  const receivedResponse = await page.request.get(
    `${env.apiUrl}/api/v2/convites-empresa/meus`,
    { headers: { "X-Agenda-Request": "1" } },
  );
  expect(receivedResponse.status()).toBe(200);
  const previous = (await receivedResponse.json()) as {
    status: string;
    periods: { dayOfWeek: number; startsAt: string; endsAt: string }[];
  }[];
  const occupied = previous
    .filter((item) => item.status === "Accepted" || item.status === "Pending")
    .flatMap((item) => item.periods);
  const now = Date.now();
  const futureBookings: {
    date: string;
    startTime: string;
    endTime: string;
    status: string;
  }[] = [];
  for (let offset = 0; offset <= 365; offset += 31) {
    const from = new Date(now + offset * 86400000).toISOString().slice(0, 10);
    const to = new Date(now + Math.min(offset + 30, 365) * 86400000)
      .toISOString()
      .slice(0, 10);
    const response = await page.request.get(
      `${env.apiUrl}/api/v2/minha-agenda?from=${from}&to=${to}`,
      { headers: { "X-Agenda-Request": "1" } },
    );
    expect(response.status()).toBe(200);
    futureBookings.push(
      ...(
        (await response.json()) as {
          bookings: typeof futureBookings;
        }
      ).bookings,
    );
  }
  const bookedPeriods = futureBookings
    .filter((item) => item.status !== "Cancelado")
    .map((item) => ({
      dayOfWeek: new Date(`${item.date}T12:00:00Z`).getUTCDay(),
      startsAt: item.startTime.slice(0, 5),
      endsAt: item.endTime.slice(0, 5),
    }));
  const candidates = Array.from({ length: 7 }, (_, dayOfWeek) =>
    Array.from({ length: 30 }, (_, index) => {
      const start = 8 * 60 + index * 30;
      const stamp = (minutes: number) =>
        `${String(Math.floor(minutes / 60)).padStart(2, "0")}:${String(minutes % 60).padStart(2, "0")}`;
      return { dayOfWeek, startsAt: stamp(start), endsAt: stamp(start + 30) };
    }),
  ).flat();
  const free = candidates.find(
    (candidate) =>
      ![...occupied, ...bookedPeriods].some(
        (period) =>
          period.dayOfWeek === candidate.dayOfWeek &&
          candidate.startsAt < period.endsAt.slice(0, 5) &&
          period.startsAt.slice(0, 5) < candidate.endsAt,
      ),
  );
  expect(free).toBeDefined();

  await page
    .getByLabel("Quero atender nesta empresa como profissional")
    .check();
  await page
    .getByLabel("Espaço do período 1")
    .selectOption({ label: "Cadeira principal" });
  await page
    .getByLabel("Dia do período 1")
    .selectOption(String(free!.dayOfWeek));
  await page.getByLabel("Início do período 1").fill(free!.startsAt);
  await page.getByLabel("Fim do período 1").fill(free!.endsAt);
  await page.getByRole("button", { name: "Propor minha atuação" }).click();
  const received = page.getByRole("article", { name });
  await expect(received).toContainText("Cadeira principal");
  await received.getByRole("button", { name: "Aceitar convite" }).click();
  await page
    .getByRole("dialog")
    .getByRole("button", { name: "Confirmar aceite" })
    .click();
  await expect(received).toContainText("Aceito");
});
