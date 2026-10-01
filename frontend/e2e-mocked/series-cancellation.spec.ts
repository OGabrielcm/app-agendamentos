import { test, expect, type Page, type Route } from "@playwright/test";

const id = "00000000-0000-0000-0000-000000000901";
const date = new Date(Date.now() + 7 * 86400000).toISOString().slice(0, 10);
const endpoint = `/api/v2/particular/agendamentos/${id}/serie/cancelamento`;
const booking = {
  id,
  companyId: null,
  companyName: null,
  customerName: "Cliente sintético da série",
  serviceName: "Consulta sintética",
  date,
  startTime: "10:00:00",
  endTime: "10:30:00",
  status: "Agendado",
  cancelledByCustomer: false,
  cancellationNote: null,
  seriesId: "00000000-0000-0000-0000-000000000902",
  seriesIndex: 1,
};
const preview = {
  fingerprint: "A".repeat(64),
  timeZoneId: "Etc/UTC",
  occurrences: [
    {
      ...booking,
      durationMinutes: 30,
      price: 55,
      professionalName: "Profissional sintético",
      spaceName: null,
      pendingProposalCount: 1,
    },
    {
      ...booking,
      id: "00000000-0000-0000-0000-000000000903",
      date: new Date(Date.now() + 14 * 86400000).toISOString().slice(0, 10),
      durationMinutes: 30,
      price: 55,
      professionalName: "Profissional sintético",
      spaceName: null,
      pendingProposalCount: 0,
    },
  ],
};
function respond(route: Route, body: unknown, status = 200) {
  return route.fulfill({
    status,
    contentType: "application/json",
    body: JSON.stringify(body),
  });
}
async function app(
  page: Page,
  cancel: (route: Route) => Promise<void>,
  prior?: (route: Route) => Promise<void>,
) {
  let cancelled = false;
  await page.route("**/api/**", async (route) => {
    const path = new URL(route.request().url()).pathname;
    if (path === "/api/auth/session")
      return respond(route, {
        accessToken: "synthetic-session",
        expiresAt: new Date(Date.now() + 3600000).toISOString(),
        usuario: {
          id: "00000000-0000-0000-0000-000000000904",
          nome: "Conta sintética",
        },
      });
    if (path === "/api/v2/fuso-horario")
      return respond(route, { timeZoneId: "Etc/UTC" });
    if (path === "/api/v2/minha-agenda")
      return respond(route, {
        bookings: [
          { ...booking, status: cancelled ? "Cancelado" : "Agendado" },
        ],
        contractedBlocks: [],
      });
    if (path === endpoint + "/previa")
      return prior ? prior(route) : respond(route, preview);
    if (path === endpoint) {
      await cancel(route);
      cancelled = true;
      return;
    }
    if (path.endsWith("/propostas")) return respond(route, { proposal: null });
    if (path.endsWith("/configuracao"))
      return respond(route, { cancellationNoticeHours: 12 });
    return respond(route, []);
  });
  await page.goto("/#/agenda");
  await expect(
    page.getByRole("heading", { name: "Calendário de atendimentos" }),
  ).toBeVisible();
  await page.getByLabel("Data de referência").fill(date);
  await page.getByRole("button", { name: "Dia", exact: true }).click();
  await expect(
    page.getByRole("button", { name: "Cancelar este e os próximos" }),
  ).toBeVisible();
}

for (const width of [1440, 390]) {
  test(`prévia completa e confirmação explícita em ${width}px`, async ({
    page,
  }) => {
    await page.setViewportSize({ width, height: 1000 });
    let writes = 0;
    await app(page, async (route) => {
      writes++;
      expect(route.request().postDataJSON()).toEqual({
        fingerprint: preview.fingerprint,
      });
      await respond(route, {
        cancelledIds: preview.occurrences.map((x) => x.id),
      });
    });
    await page
      .getByRole("button", { name: "Cancelar este e os próximos" })
      .click();
    const panel = page.getByRole("region", {
      name: "Prévia do cancelamento da série",
    });
    await expect(panel.getByRole("listitem")).toHaveCount(2);
    await expect(panel).toContainText("A proposta pendente será interrompida.");
    expect(writes).toBe(0);
    await panel.getByRole("button", { name: "Voltar", exact: true }).click();
    expect(writes).toBe(0);
    await page
      .getByRole("button", { name: "Cancelar este e os próximos" })
      .click();
    await page
      .getByRole("button", { name: "Confirmar cancelamento da série" })
      .click();
    await expect(
      page.getByRole("button", { name: "Cancelar este e os próximos" }),
    ).toHaveCount(0);
    expect(writes).toBe(1);
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    ).toBe(true);
  });
}

test("409 descarta a prévia e exige uma nova consulta", async ({ page }) => {
  await app(page, (route) =>
    respond(
      route,
      {
        codigo: "SERIE_ALTERADA",
        mensagem: "A série mudou. Atualize a prévia.",
      },
      409,
    ),
  );
  await page
    .getByRole("button", { name: "Cancelar este e os próximos" })
    .click();
  await page
    .getByRole("button", { name: "Confirmar cancelamento da série" })
    .click();
  await expect(page.getByRole("alert")).toContainText("A série mudou.");
  await expect(
    page.getByRole("button", { name: "Confirmar cancelamento da série" }),
  ).toHaveCount(0);
  await expect(
    page.getByRole("button", { name: "Cancelar este e os próximos" }),
  ).toBeEnabled();
});

test("resposta incerta bloqueia nova escrita até conferir o calendário", async ({
  page,
}) => {
  let writes = 0;
  await app(page, async (route) => {
    writes++;
    await route.abort("failed");
  });
  await page
    .getByRole("button", { name: "Cancelar este e os próximos" })
    .click();
  await page
    .getByRole("button", { name: "Confirmar cancelamento da série" })
    .click();
  await expect(page.getByRole("alert")).toContainText(
    "Não conseguimos confirmar o resultado.",
  );
  await expect(
    page.getByRole("button", { name: "Cancelar este e os próximos" }),
  ).toBeDisabled();
  expect(writes).toBe(1);
  await page
    .getByRole("button", { name: "Conferir calendário atualizado" })
    .click();
  await expect(
    page.getByRole("button", { name: "Cancelar este e os próximos" }),
  ).toHaveCount(0);
  expect(writes).toBe(1);
});

test("resposta de prévia antiga não reaparece após navegar", async ({
  page,
}) => {
  let release!: () => void;
  const gate = new Promise<void>((resolve) => {
    release = resolve;
  });
  let reached!: () => void;
  const ready = new Promise<void>((resolve) => {
    reached = resolve;
  });
  let writes = 0;
  await app(
    page,
    async (route) => {
      writes++;
      await respond(route, {});
    },
    async (route) => {
      reached();
      await gate;
      await respond(route, preview).catch(() => {});
    },
  );
  await page
    .getByRole("button", { name: "Cancelar este e os próximos" })
    .click();
  await ready;
  await page.getByRole("button", { name: "Próximo", exact: true }).click();
  release();
  await expect(
    page.getByRole("region", { name: "Prévia do cancelamento da série" }),
  ).toHaveCount(0);
  expect(writes).toBe(0);
});
