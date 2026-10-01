import { test, expect, type Page, type Route } from "@playwright/test";

function respond(route: Route, body: unknown, status = 200) {
  return route.fulfill({
    status,
    contentType: "application/json",
    body: JSON.stringify(body),
  });
}

async function app(page: Page, query: (route: Route) => Promise<void>) {
  await page.route("**/api/**", async (route) => {
    const path = new URL(route.request().url()).pathname;
    if (path === "/api/auth/session") {
      await respond(route, {
        accessToken: "synthetic-interface-session",
        expiresAt: new Date(Date.now() + 3600000).toISOString(),
        usuario: {
          id: "00000000-0000-0000-0000-000000000001",
          nome: "Conta sintética",
        },
      });
    } else if (path === "/api/v2/fuso-horario") {
      await respond(route, { timeZoneId: "Etc/UTC" });
    } else if (path === "/api/v2/minha-agenda") {
      await respond(route, { bookings: [], contractedBlocks: [] });
    } else if (path === "/api/v2/assistente/minha-agenda") {
      await query(route);
    } else if (path === "/api/v2/empresas") {
      await respond(route, [
        {
          id: "00000000-0000-0000-0000-000000000002",
          nome: "Empresa sintética",
        },
      ]);
    } else if (path.endsWith("/configuracao")) {
      await respond(route, { cancellationNoticeHours: 12 });
    } else if (path.endsWith("/agendamentos/opcoes")) {
      await respond(route, {
        canCreate: false,
        subscriptionActive: false,
        pilotActive: false,
        operationEnabled: false,
        professionals: [],
      });
    } else {
      await respond(route, []);
    }
  });
  await page.goto("/#/agenda");
  await expect(
    page.getByRole("heading", { name: "Calendário de atendimentos" }),
  ).toBeVisible();
}

for (const width of [1440, 390]) {
  test(`IA indisponível preserva agenda manual em ${width}px`, async ({
    page,
  }) => {
    await page.setViewportSize({ width, height: 1000 });
    await app(page, async (route) => {
      const input = route.request().postDataJSON();
      expect(Object.keys(input).sort()).toEqual(["from", "intent", "to"]);
      expect(input.intent).toBe("ResumoAgenda");
      await respond(
        route,
        {
          codigo: "IA_INDISPONIVEL",
          mensagem:
            "A IA local está indisponível. Continue consultando a agenda.",
        },
        503,
      );
    });
    await page
      .getByRole("button", { name: "Consultar IA local", exact: true })
      .click();
    await expect(
      page.getByText(
        "A IA local está indisponível. Continue consultando a agenda.",
      ),
    ).toBeVisible();
    await expect(
      page.getByRole("button", { name: "Atualizar", exact: true }),
    ).toBeEnabled();
    await expect(
      page.getByRole("button", { name: "Consultar IA local", exact: true }),
    ).toBeEnabled();
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= window.innerWidth,
      ),
    ).toBe(true);
  });
}

test("lacunas exigem janela e resultado desaparece ao mudar consulta ou contexto", async ({
  page,
}) => {
  let requests = 0;
  await app(page, async (route) => {
    requests++;
    const input = route.request().postDataJSON();
    expect(input).toMatchObject({
      intent: "PeriodosLivres",
      windowStart: "09:00",
      windowEnd: "17:00",
      minimumMinutes: 30,
    });
    expect(input).not.toHaveProperty("actor");
    await respond(route, {
      timeZoneId: "Etc/UTC",
      queriedAt: "2030-10-01T08:00:00Z",
      lines: [
        {
          reference: "f1",
          text: "Lacuna sintética validada das 09:00 às 10:00.",
        },
      ],
    });
  });
  await page.getByLabel("Consulta da IA").selectOption("PeriodosLivres");
  await page
    .getByRole("button", { name: "Consultar IA local", exact: true })
    .click();
  expect(requests).toBe(0);
  await page.getByLabel("Início da janela diária").fill("09:00");
  await page.getByLabel("Fim da janela diária").fill("17:00");
  await page
    .getByRole("button", { name: "Consultar IA local", exact: true })
    .click();
  await expect(
    page.getByText("Lacuna sintética validada das 09:00 às 10:00."),
  ).toBeVisible();
  await expect(
    page.getByText(/Etc\/UTC.*Atualize se a agenda mudar/),
  ).toBeVisible();
  await page.getByRole("button", { name: "Próximo", exact: true }).click();
  await expect(
    page.getByText("Lacuna sintética validada das 09:00 às 10:00."),
  ).toHaveCount(0);
  await page
    .getByRole("combobox", { name: "Agenda", exact: true })
    .selectOption("00000000-0000-0000-0000-000000000002");
  await expect(
    page.getByRole("heading", { name: "Assistente local da agenda" }),
  ).toHaveCount(0);
  await expect(
    page.getByRole("heading", { name: "Calendário de atendimentos" }),
  ).toBeVisible();
});

test("resposta antiga durante navegação não reaparece", async ({ page }) => {
  let complete!: () => void;
  const waiting = new Promise<void>((resolve) => {
    complete = resolve;
  });
  await app(page, async (route) => {
    await waiting;
    await respond(route, {
      timeZoneId: "Etc/UTC",
      queriedAt: "2030-10-01T08:00:00Z",
      lines: [{ reference: "f1", text: "Resposta da consulta anterior." }],
    }).catch(() => {});
  });
  await page
    .getByRole("button", { name: "Consultar IA local", exact: true })
    .click();
  await expect(
    page.getByRole("button", { name: "Consultando IA local…" }),
  ).toBeDisabled();
  await page.getByRole("button", { name: "Próximo", exact: true }).click();
  complete();
  await expect(
    page.getByRole("button", { name: "Consultar IA local", exact: true }),
  ).toBeEnabled();
  await expect(page.getByText("Resposta da consulta anterior.")).toHaveCount(0);
});
